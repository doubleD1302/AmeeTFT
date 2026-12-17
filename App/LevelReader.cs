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
    // Owned by a single scan until commit. Avoid allocating a multi-MB frame
    // or a fresh LOH-sized name band on every tick.
    byte[] frame=[],probe=[],gray=[],retryStrip=[];
    SoftwareBitmap? textBitmap;
    static byte[] Exact(ref byte[] buffer,int size)
    {
        if(buffer.Length!=size)buffer=GC.AllocateUninitializedArray<byte>(size);
        return buffer;
    }
    public byte[] RetryStrip(int size)=>Exact(ref retryStrip,size);
    public void Trim()
    {
        frame=probe=gray=retryStrip=[];
        textBitmap?.Dispose();
        textBitmap=null;
        lastWords=[];
        reuseUntil=0;
        engine=null;
    }
    static byte[]? Capture(IntPtr window,int x,int y,int width,int height,ref byte[] buffer)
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
            var pixels=Exact(ref buffer,checked(width*height*4));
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

    // Live scans share a serialized OCR lane. One engine keeps a single language model.
    static OcrEngine? engine;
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
    internal byte[]? CaptureVisible(IntPtr window, int x, int y, int width, int height,bool small=false)
    {
        if (width<=0 || height<=0 || (long)width*height>9_000_000 || GetForegroundWindow()!=window)return null;
        ref byte[] buffer=ref (small ? ref probe : ref frame);
        var origin = new ScreenPoint { X = x, Y = y };
        return (ClientToScreen(window, ref origin) ? Capture(IntPtr.Zero, origin.X, origin.Y, width, height,ref buffer) : null)
            ?? Capture(window, x, y, width, height,ref buffer);
    }

    internal readonly record struct LevelSample(int Value, Int32Rect Region);
    internal static Int32Rect LabelRegion(HudWord[][] lines, int width, int height)
    {
        foreach (var line in lines)
        {
            for (int i = 0; i < line.Length; i++)
            {
                var box = line[i].Bounds;
                string text = line[i].Text;
                for (int j = i; j < Math.Min(i + 4, line.Length); j++)
                {
                    if (j > i)
                    {
                        if (line[j].Bounds.Left - box.Right > box.Height * 1.6) break;
                        box.Union(line[j].Bounds);
                        text += " " + line[j].Text;
                    }
                    if (Parse([text], false) == 0) continue;
                    int left = Math.Max(0, (int)(box.Left - box.Height));
                    int top = Math.Max(0, (int)(box.Top - box.Height * .8));
                    return new Int32Rect(left, top, Math.Min(width-left, (int)(box.Width + box.Height * 2.6)),
                        Math.Min(height-top, (int)(box.Height * 2.6)));
                }
            }
        }
        return default;
    }

    // The XP counter and icons can cause OCR to drop the level on the same
    // line. Use the purchase button to locate a tighter crop, never as a level.
    internal static Int32Rect AboveXp(HudWord[][] lines, int width, int height)
    {
        foreach (var line in lines)
        for (int i = 1; i < line.Length; i++)
        {
            if (!line[i].Text.Equals("XP", StringComparison.OrdinalIgnoreCase) ||
                line[i-1].Text.ToLowerInvariant() is not ("mua" or "buy")) continue;
            var box = line[i-1].Bounds;
            double h = box.Height;
            int x = (int)Math.Round(box.Left - 1.85*h), y = (int)Math.Round(box.Top - 5.3*h);
            int w = (int)Math.Round(h * 6.45), span = (int)Math.Round(h * 2.45);
            if (x >= 0 && y > height * .6 && x+w <= width && y+span <= height && h > 5)
                return new Int32Rect(x, y, w, span);
        }
        return default;
    }

    internal static int ReadLabel(HudWord[][] lines) =>
        Parse(lines.Select(line => string.Join(" ", line.Select(word => word.Text))), false);

    public async Task<LevelSample> Read(IntPtr window,int width,int height,double ax,double ay,Int32Rect region)
    {
        if (ax>0 && ay>0)
        {
            int w = Math.Clamp(height / 42, 18, 96), h = Math.Clamp(height / 42, 17, 92);
            int x = Math.Clamp((int)(ax * width) - w / 2, 0, width - w);
            int y = Math.Clamp((int)(ay * height) - h / 2, 0, height - h);
            var pixels = CaptureVisible(window, x, y, w, h,true);
            if (pixels != null)
            {
                var digit = await ReadPixels(pixels, w, h, true, Math.Clamp(115 / h, 2, 6));
                if (digit > 0) return new(digit, default);
            }
        }
        // Once located, only read the explicit label. Reacquire on a HUD move,
        // scale change or occlusion rather than guessing a level from the round.
        int scale = Math.Clamp(2500 / height, 1, 3);
        async Task<int> Focus(Int32Rect box) => ReadLabel(await ReadRegion(window, box.X, box.Y, box.Width, box.Height, 3));
        if (region.Width > 0 && region.X + region.Width <= width && region.Y + region.Height <= height)
        {
            int value = await Focus(region);
            if (value > 0) return new(value, region);
        }
        int wide = Math.Min(width * 36 / 100, 1600), top = height * 65 / 100;
        var lines = await ReadRegion(window, 0, top, wide, height-top, scale);
        int level = ReadLabel(lines);
        if (level > 0) return new(level, LabelRegion(lines, width, height));
        var anchor = AboveXp(lines, width, height);
        if (anchor.IsEmpty || anchor == region) return default;
        int focused = await Focus(anchor);
        return focused > 0 ? new(focused, anchor) : default;
    }

    internal record HudWord(string Text, Rect Bounds);
    (int X,int Y,int W,int H,int Scale,ulong Hash) lastText;
    long reuseUntil;
    HudWord[][] lastWords=[];
    public async Task<HudWord[][]> ReadRegion(IntPtr window, int x, int y, int w, int h, int scale = 1)
    {
        var pixels = CaptureVisible(window, x, y, w, h);
        if(pixels==null)return [];
        // Static labels do not warrant an OCR call for every frame.
        ulong hash=14695981039346656037UL;
        for(int p=0;p<pixels.Length;p+=4)
            if(pixels[p+1]>145 && pixels[p+2]>155)hash=unchecked((hash^(uint)p)*1099511628211UL);
        var key=(x,y,w,h,scale,hash);
        if(lastText==key && Environment.TickCount64<reuseUntil)return lastWords;
        var words=await ReadRegionPixels(pixels,x,y,w,h,scale);
        lastText=key;
        lastWords=words;
        reuseUntil=Environment.TickCount64+(words.Length==0?850:1600);
        return words;
    }

    internal async Task<HudWord[][]> ReadRegionPixels(byte[] pixels, int x, int y, int w, int h, int scale,int offset=0)
    {
        if(w<=0 || h<=0 || offset<0 || scale<1 || (long)w*h>(pixels.Length-offset)/4)return [];
        var ocr = Engine();
        if (ocr == null) return [];
        double ratio = Math.Min(scale, (double)OcrEngine.MaxImageDimension / Math.Max(w, h));
        ratio=Math.Min(ratio,Math.Sqrt(1_350_000d/w/h));
        int width = Math.Max(1,(int)(w * ratio)), height = Math.Max(1,(int)(h * ratio));
        double sx = (double)w / width, sy = (double)h / height;
        int size=width*height;
        if(gray.Length<size)gray=GC.AllocateUninitializedArray<byte>(size);
        var mono=gray;
        for (int row = 0; row < height; row++)
        {
            int srcRow = (int)(row * sy) * w, dest = row * width;
            for (int col = 0; col < width; col++)
            {
                int p = offset+(srcRow + (int)(col * sx)) * 4;
                int luma = (pixels[p] + pixels[p + 1] * 2 + pixels[p + 2]) / 4;
                mono[dest + col] = (byte)Math.Clamp(485 - luma * 3, 0, 255);
            }
        }
        var buffer=mono.AsBuffer(0,size);
        if(textBitmap==null || textBitmap.PixelWidth!=width || textBitmap.PixelHeight!=height)
        {
            textBitmap?.Dispose();
            textBitmap=null;
            textBitmap=SoftwareBitmap.CreateCopyFromBuffer(buffer,BitmapPixelFormat.Gray8,width,height,BitmapAlphaMode.Ignore);
        }
        else textBitmap.CopyFromBuffer(buffer);
        var result = await ocr.RecognizeAsync(textBitmap);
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
    public bool Pending => streak > 0;
    public void Reset() { Level=candidate=streak=0; }
    public bool Observe(int n)
    {
        if (n is <1 or >11 || n == Level) { candidate=streak=0; return false; }
        if (candidate!=n) { candidate=n; streak=0; }
        // A false positive must not lock the overlay above the true level for
        // the rest of the match. Require sustained evidence to correct it.
        int required = n < Level ? 5 : Level > 0 && n > Level+1 ? 3 : 2;
        if (++streak < required) return false;
        Level=n;
        candidate=streak=0;
        return true;
    }
}
