using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.RegularExpressions;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TftDesk;

// Read only the visible level label. Never infer a level from a round, elapsed time or board size.
sealed class LevelReader
{
    [StructLayout(LayoutKind.Sequential)] struct ScreenPoint { public int X, Y; }
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr window, ref ScreenPoint point);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Header info, uint usage, out IntPtr bits, IntPtr handle, uint offset);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dest,int x,int y,int w,int h,IntPtr src,int left,int top,uint mode);
    [DllImport("gdi32.dll")] static extern bool GdiFlush();
    [StructLayout(LayoutKind.Sequential)]
    struct Header
    {
        public int Size,Width,Height;
        public short Planes,Depth;
        public int Compression,ImageSize,Xppm,Yppm,Used,Important;
    }
    static byte[]? Capture(IntPtr window,int x,int y,int width,int height)
    {
        var source=GetDC(window);
        if (source==IntPtr.Zero) return null;
        IntPtr dc=IntPtr.Zero, bitmap=IntPtr.Zero, old=IntPtr.Zero;
        try
        {
            dc=CreateCompatibleDC(source);
            if (dc==IntPtr.Zero) return null;
            var header=new Header { Size=Marshal.SizeOf<Header>(), Width=width, Height=-height, Planes=1, Depth=32 };
            bitmap=CreateDIBSection(dc,ref header,0,out var bytes,IntPtr.Zero,0);
            if (bitmap==IntPtr.Zero || bytes==IntPtr.Zero) return null;
            old=SelectObject(dc,bitmap);
            if (old==IntPtr.Zero || !BitBlt(dc,0,0,width,height,source,x,y,0x00CC0020) || !GdiFlush()) return null;
            var pixels=new byte[width*height*4];
            Marshal.Copy(bytes,pixels,0,pixels.Length);
            return pixels;
        }
        finally
        {
            if (old!=IntPtr.Zero) SelectObject(dc,old);
            if (bitmap!=IntPtr.Zero) DeleteObject(bitmap);
            if (dc!=IntPtr.Zero) DeleteDC(dc);
            ReleaseDC(window,source);
        }
    }

    static readonly Regex label = new(@"(?<![a-z0-9])(?:cap(?:\s*do)?|level|lv(?:l)?)\s*[.:]?\s*(1[01]|[1-9])(?!\d|\s*[/\\])",RegexOptions.CultureInvariant);
    internal static int Parse(IEnumerable<string> lines, bool digit)
    {
        int result=0;
        foreach (string text in lines)
        {
            var line=string.Concat(text.ToLowerInvariant().Replace('đ','d').Normalize(System.Text.NormalizationForm.FormD)
                .Where(c=>System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.NonSpacingMark)).Trim();
            if (digit)
            {
                if (!Regex.IsMatch(line,@"^(?:[1-9]|1[01])$") || result!=0) return 0;
                result=int.Parse(line);
                continue;
            }
            foreach (Match match in label.Matches(line))
            {
                if (Regex.IsMatch(line[..match.Index], @"\b(?:mua|len|nang|buy|up|roll)\s*$")) continue;
                var n=int.Parse(match.Groups[1].Value);
                if (result!=0 && result!=n) return 0;
                result=n;
            }
        }
        return result;
    }

    OcrEngine? engine;
    public bool Unavailable { get; private set; }
    OcrEngine? Engine()
    {
        engine ??= OcrEngine.TryCreateFromUserProfileLanguages() ??
            OcrEngine.AvailableRecognizerLanguages.Select(OcrEngine.TryCreateFromLanguage).FirstOrDefault();
        if (engine == null) Unavailable = true;
        return engine;
    }
    public async Task<int> ReadPixels(byte[] pixels,int width,int height,bool digit,int scale)
    {
        var ocr = Engine();
        if (ocr == null) return 0;
        const int pad=12;
        int w=width*scale+2*pad, h=height*scale+2*pad;
        var mono=new byte[w*h];
        Array.Fill(mono,(byte)255);
        for(int y=0; y<height; y++)
        {
            int target=(pad+y*scale)*w+pad;
            for(int x=0; x<width; x++)
            {
                int i=(y*width+x)*4;
                int brightness=(pixels[i]+pixels[i+1]*2+pixels[i+2])/4;
                byte value=(byte)Math.Clamp(510-3*brightness,0,255);
                mono.AsSpan(target+x*scale,scale).Fill(value);
            }
            for(int dy=1; dy<scale; dy++) Array.Copy(mono,target,mono,target+dy*w,width*scale);
        }
        if (digit)
        {
            // Windows OCR often ignores isolated glyphs. Supply a synthetic context word
            // and crop off neighboring HUD text before recognition.
            int left=w,right=-1,top=h,bottom=-1;
            for (int y=pad;y<h-pad;y++) for(int x=pad;x<w-pad;x++)
            {
                if (mono[y*w+x]>124) continue;
                left=Math.Min(left,x); right=Math.Max(right,x);
                top=Math.Min(top,y); bottom=Math.Max(bottom,y);
            }
            int ah=bottom-top+1, aw=right-left+1;
            if (ah<height*scale*.25 || ah>height*scale*.98 || aw<ah*.15 || aw>ah*1.9) return 0;
            var glyph=BitmapSource.Create(aw,ah,96,96,PixelFormats.Gray8,null,mono[(top*w+left)..],w);
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White,null,new Rect(0,0,320,100));
                var word=new FormattedText("Level",System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),54,Brushes.Black,1);
                dc.DrawText(word,new Point(18,50-word.Height/2));
                dc.DrawImage(glyph,new Rect(40+word.Width,30,aw*40.0/ah,40));
            }
            w=320; h=100;
            var frame=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            frame.Render(visual);
            mono=new byte[w*h];
            new FormatConvertedBitmap(frame,PixelFormats.Gray8,null,0).CopyPixels(mono,w,0);
        }
        using var bitmap=SoftwareBitmap.CreateCopyFromBuffer(mono.AsBuffer(),BitmapPixelFormat.Gray8,w,h,BitmapAlphaMode.Ignore);
        var result=await ocr.RecognizeAsync(bitmap);
        return Parse(result.Lines.Select(l=>l.Text),false);
    }

    // Read the composed display while TFT is foreground. Some graphics backends
    // leave the window DC blank even though its HUD is visible on the screen.
    static byte[]? CaptureVisible(IntPtr window, int x, int y, int width, int height)
    {
        if (GetForegroundWindow() != window) return null;
        var origin = new ScreenPoint { X = x, Y = y };
        return (ClientToScreen(window, ref origin) ? Capture(IntPtr.Zero, origin.X, origin.Y, width, height) : null)
            ?? Capture(window, x, y, width, height);
    }

    public async Task<int> Read(IntPtr window,int width,int height,double ax,double ay)
    {
        if (ax>0 && ay>0)
        {
            int w = Math.Clamp(height / 42, 18, 96), h = Math.Clamp(height / 42, 17, 92);
            int x = Math.Clamp((int)(ax * width) - w / 2, 0, width - w);
            int y = Math.Clamp((int)(ay * height) - h / 2, 0, height - h);
            var pixels = CaptureVisible(window, x, y, w, h);
            if (pixels != null)
            {
                var digit = await ReadPixels(pixels, w, h, true, Math.Clamp(115 / h, 2, 6));
                if (digit > 0) return digit;
            }
        }
        // The level text moves vertically with HUD scale. Keep the search on the
        // lower-left HUD and accept only an explicit level label.
        int hudWidth = Math.Min(width * 36 / 100, 1500), hudTop = height * 65 / 100;
        var hud = CaptureVisible(window, 0, hudTop, hudWidth, height - hudTop);
        return hud == null ? 0 : await ReadPixels(hud, hudWidth, height - hudTop, false, Math.Clamp(2440 / height, 1, 3));
    }

    internal record HudWord(string Text, Rect Bounds);
    public async Task<HudWord[][]> ReadRegion(IntPtr window, int x, int y, int w, int h, int scale = 1)
    {
        var pixels = CaptureVisible(window, x, y, w, h);
        return pixels == null ? [] : await ReadRegionPixels(pixels, x, y, w, h, scale);
    }

    internal async Task<HudWord[][]> ReadRegionPixels(byte[] pixels, int x, int y, int w, int h, int scale)
    {
        var ocr = Engine();
        if (ocr == null) return [];
        double ratio = Math.Min(scale, (double)OcrEngine.MaxImageDimension / Math.Max(w, h));
        int width = (int)(w * ratio), height = (int)(h * ratio);
        double sx = (double)w / width, sy = (double)h / height;
        var mono = new byte[width * height];
        for (int row = 0; row < height; row++)
        {
            int srcRow = (int)(row * sy) * w, dest = row * width;
            for (int col = 0; col < width; col++)
            {
                int p = (srcRow + (int)(col * sx)) * 4;
                int luma = (pixels[p] + pixels[p + 1] * 2 + pixels[p + 2]) / 4;
                mono[dest + col] = (byte)Math.Clamp(485 - luma * 3, 0, 255);
            }
        }
        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(mono.AsBuffer(), BitmapPixelFormat.Gray8, width, height, BitmapAlphaMode.Ignore);
        var result = await ocr.RecognizeAsync(bitmap);
        return result.Lines.Select(line => line.Words.Select(word =>
        {
            var r = word.BoundingRect;
            return new HudWord(word.Text, new Rect(x + r.X * sx, y + r.Y * sy, r.Width * sx, r.Height * sy));
        }).ToArray()).ToArray();
    }
}

sealed class LevelFilter
{
    public int Level { get; private set; }
    int candidate, streak;
    public void Reset() { Level=candidate=streak=0; }
    public bool Observe(int n)
    {
        if (n is <1 or >11 || n<=Level) { candidate=streak=0; return false; }
        if (candidate!=n) { candidate=n; streak=0; }
        if (++streak < (Level>0 && n>Level+1 ? 3 : 2)) return false;
        Level=n;
        candidate=streak=0;
        return true;
    }
}
