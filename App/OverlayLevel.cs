using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;

namespace TftDesk;

sealed partial class OverlayManager
{
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Pt point);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr window,ref Pt point);
    readonly LevelReader reader=new();
    readonly LevelFilter levels=new();
    bool automatic=true, busy, missing;
    int generation, misses, fallbackPage;
    long nextRead, previewUntil;
    double levelX, levelY;

    bool Multiple => Ready && Boards.GetArrayLength()>1;
    string LevelState => !Multiple ? "" : !automatic ? "Thủ công" : previewUntil>0 ? "Xem thử" :
        reader.Unavailable ? "Thiếu OCR" : missing ? "Alt + L" : levels.Level==0 ? "Đang đọc" :
        Current.GetProperty("lv").GetInt32()==levels.Level ? "Tự động" : $"Bạn cấp {levels.Level}";
    void ResetTracking()
    {
        generation++;
        levels.Reset();
        previewUntil=nextRead=misses=0;
        missing=false;
    }
    void SetCalibration(double x,double y)
    {
        levelX=x; levelY=y;
        store.Save("levelSpot",JsonSerializer.Serialize(new {x,y}));
        ResetTracking();
        if (visible) DrawPanel();
    }
    void Calibrate()
    {
        if (!Multiple || GetForegroundWindow()!=gameWindow || !GetCursorPos(out var pt) ||
            !ScreenToClient(gameWindow,ref pt) || !GetClientRect(gameWindow,out var rect) ||
            pt.X<=0 || pt.Y<=0 || pt.X>=rect.R || pt.Y>=rect.B) return;
        if (!automatic) ToggleTracking();
        SetCalibration((double)pt.X/rect.R,(double)pt.Y/rect.B);
    }
    void ToggleTracking()
    {
        if (!Multiple) return;
        automatic=!automatic;
        store.Save("autoLevel",automatic ? "true":"false");
        ResetTracking();
        if (!automatic) SaveView();
        DrawPanel();
    }
    void FollowLevel()
    {
        if (!Multiple || !automatic || levels.Level==0 || previewUntil>0) return;
        page=Enumerable.Range(0,Boards.GetArrayLength())
            .OrderBy(i=>Math.Abs(Boards[i].GetProperty("lv").GetInt32()-levels.Level)).First();
        SetStage();
    }
    void AcceptLevel(int n)
    {
        var old=LevelState;
        if (n!=0 && n>=levels.Level) misses=0;
        else misses++;
        missing=misses>=10;
        bool changed=levels.Observe(n);
        if (changed)
        {
            previewUntil=0;
            FollowLevel();
        }
        if (changed || old!=LevelState) DrawPanel();
    }
    bool CanRead => active && gameActive &&
        !menuOpen && !editing && gameWindow!=IntPtr.Zero && GetForegroundWindow()==gameWindow;
    async void PollLevel(int w,int h)
    {
        if (!CanRead) return;
        var now=Environment.TickCount64;
        if (previewUntil>0 && now>=previewUntil)
        {
            previewUntil=0;
            FollowLevel();
            DrawPanel();
        }
        if (shopMarks.IsVisible && now >= shopMarkUntil) shopMarks.Hide();
        if (augmentMarks.IsVisible && (now >= augmentUntil || labelMode)) augmentMarks.Hide();
        bool readLevel = visible && Multiple && automatic && now >= nextRead;
        bool readRound = visible && Ready && now >= nextRoundRead;
        bool readShop = visible && Ready && now >= nextShopRead;
        bool readAugments = !labelMode && now >= nextAugmentRead && (shopNamesOnScreen == 0 || augmentMarks.IsVisible);
        if (busy || (!readLevel && !readRound && !readShop && !readAugments) || reader.Unavailable ||
            w<500 || h<300 || w>12000 || h>5000) return;
        int version=generation;
        var window = gameWindow;
        busy=true;
        bool CurrentCapture() => version == generation && CanRead && gameWindow == window &&
            GetClientRect(window, out var rect) && w == rect.R && h == rect.B;
        try
        {
            if (readLevel)
            {
                nextRead = now + 720;
                int n = await reader.Read(window,w,h,levelX,levelY);
                if (!CurrentCapture()) return;
                AcceptLevel(n);
            }
            if (readRound)
            {
                nextRoundRead = now + 950;
                var words = await reader.ReadRegion(window, w * 7 / 100, 0, w * 85 / 100, h * 8 / 100, w <= 1800 ? 2 : 1);
                if (!CurrentCapture()) return;
                ObserveRoundHud(words, w, h);
            }
            if (readShop)
            {
                nextShopRead = now + 550;
                var words = await reader.ReadRegion(window, w * 18 / 100, h * 83 / 100, w * 72 / 100, h * 17 / 100, w <= 1750 ? 2 : 1);
                if (CurrentCapture()) ShowShopMarks(words, w, h);
            }
            if (readAugments && CurrentCapture() && shopNamesOnScreen == 0)
            {
                nextAugmentRead = now + (augmentMarks.IsVisible ? 650 : 1100);
                var words = await reader.ReadRegion(window, w * 12 / 100, h * 37 / 100, w * 76 / 100, h * 17 / 100, w <= 1750 ? 2 : 1);
                if (CurrentCapture()) ShowAugmentMarks(words, w);
            }
        }
        catch (Exception e) when (e is COMException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            nextRead=nextRoundRead=nextShopRead=nextAugmentRead=now+1500;
            shopMarks.Hide();
            augmentMarks.Hide();
        }
        finally { busy=false; }
    }

    internal async Task TestLevelReader()
    {
        if (LevelReader.Parse(["CẤP 6    8/40"],false)!=6 || LevelReader.Parse(["Lv. 10"],false)!=10 ||
            LevelReader.Parse(["Cấp độ 8"],false)!=8 || LevelReader.Parse(["MUA 1 CẤP","Cấp 5/6","12","Cấp 0"],false)!=0 ||
            LevelReader.Parse(["Cấp 6","Level 7"],false)!=0 || LevelReader.Parse(["11"],true)!=11 ||
            LevelReader.Parse(["10/12"],true)!=0 || LevelReader.Parse(["Mua XP    Cấp 7"],false)!=7)
            throw new Exception("Level text parsing");
        var shop = FindShopNames([
            [new("Renata", new Rect(120, 75, 40, 14)), new("Glasc", new Rect(162, 75, 31, 14)),
                new("Qiyana", new Rect(260, 76, 43, 14))],
            [new("Kayle", new Rect(350, 16, 34, 14))]
        ], ShopNames());
        if (shop.Length != 2 || shop[0].Name != "renataglasc" || shop[1].Name != "qiyana")
            throw new Exception("Shop names and bounding boxes");
        var testReader=new LevelReader();
        if (Environment.GetEnvironmentVariable("AMEE_AUGMENT_FIXTURE") is { Length: > 0 } path)
        {
            var screenshot = new BitmapImage(new Uri(path));
            int w = screenshot.PixelWidth, h = screenshot.PixelHeight;
            int x = w * 12 / 100, y = h * 37 / 100, width = w * 76 / 100, height = h * 17 / 100;
            var crop = new CroppedBitmap(screenshot, new Int32Rect(x, y, width, height));
            var pixels = new byte[width * height * 4];
            new FormatConvertedBitmap(crop, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, width * 4, 0);
            var words = await testReader.ReadRegionPixels(pixels, x, y, width, height, w <= 1750 ? 2 : 1);
            var ids = FindAugmentCards(words, w).Select(card => card.Name).ToArray();
            if (!testReader.Unavailable && ids.Length < 3)
                throw new Exception($"Augment HUD fixture read {ids.Length}/3 cards.");
        }
        var shopVisual = new DrawingVisual();
        using (var dc = shopVisual.RenderOpen())
        {
            dc.DrawRectangle(ColorOf("#29313D"), null, new Rect(0, 0, 400, 48));
            var face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
            var label = new FormattedText("Renata Glasc           Qiyana", CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, face, 18, Brushes.White, 1);
            dc.DrawText(label, new Point(30, 12));
        }
        var shopSample = new RenderTargetBitmap(400, 48, 96, 96, PixelFormats.Pbgra32);
        shopSample.Render(shopVisual);
        var shopPixels = new byte[400 * 48 * 4];
        shopSample.CopyPixels(shopPixels, 400 * 4, 0);
        var shopRead = FindShopNames(await testReader.ReadRegionPixels(shopPixels, 100, 700, 400, 48, 2), ShopNames());
        if (!testReader.Unavailable && (shopRead.Length != 2 || shopRead.Any(hit => hit.Location.Top < 700 || hit.Location.Left < 100)))
            throw new Exception("Shop OCR position fixture");
        foreach(var (text,expected,size,w,h,digit) in new[]{("Cấp 6    8/40",6,20,370,200,false),("Lv. 10",10,18,370,200,false)}
            .Concat(Enumerable.Range(1,11).Select(i=>(i.ToString(),i,20,34,32,true))))
        {
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(17,35,51)),null,new Rect(0,0,w,h));
                var formatted=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),size,Brushes.White,1);
                dc.DrawText(formatted,new Point((w-formatted.Width)/2,(h-formatted.Height)/2));
            }
            var sample=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            sample.Render(visual);
            byte[] pixels=new byte[w*h*4];
            sample.CopyPixels(pixels,w*4,0);
            int found=await testReader.ReadPixels(pixels,w,h,digit,digit?4:2);
            if (!testReader.Unavailable && found!=expected) throw new Exception($"OCR level expected {expected}, read {found}");
        }
    }
}
