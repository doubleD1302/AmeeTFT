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
    sealed class Scan
    {
        public readonly LevelReader Reader = new();
        public bool Busy;
        public long Next;
    }
    readonly Scan levelScan = new(), roundScan = new(), shopScan = new(), augmentScan = new();
    Int32Rect labelRegion;
    readonly LevelFilter levels=new();
    bool automatic=true, missing;
    int generation, misses, fallbackPage;
    long previewUntil;
    double levelX, levelY;

    bool Multiple => Ready && Boards.GetArrayLength()>1;
    string LevelState => !Multiple ? "" : !automatic ? "Thủ công" : previewUntil>0 ? "Xem thử" :
        levelScan.Reader.Unavailable ? "Thiếu OCR" : missing ? "Căn cấp · Alt + L" : levels.Level==0 ? "Đang đọc cấp" :
        Current.GetProperty("lv").GetInt32()==levels.Level ? "Tự động" : $"Bạn cấp {levels.Level}";
    void ResetTracking()
    {
        generation++;
        levels.Reset();
        previewUntil=levelScan.Next=misses=0;
        labelRegion = default;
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
        int prior = page;
        page=Enumerable.Range(0,Boards.GetArrayLength())
            .OrderBy(i=>Math.Abs(Boards[i].GetProperty("lv").GetInt32()-levels.Level)).First();
        if (page != prior && step != followedStep) followedStep = -1;
        SetStage();
    }
    void AcceptLevel(int n)
    {
        if (Scouting)
        {
            if (levels.Observe(n)) RefreshSuggestions();
            return;
        }
        var old=LevelState;
        if (n!=0) misses=0;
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
    // Each HUD region has its own OCR engine and at most one outstanding
    // capture. A delayed shop or augment read cannot stall level confirmation.
    async void StartScan<T>(Scan scan, int w, int h, int delay, Func<IntPtr, LevelReader, Task<T>> read, Action<T> commit)
    {
        long now = Environment.TickCount64;
        if (scan.Busy || now < scan.Next || scan.Reader.Unavailable && scan != augmentScan) return;
        int version = generation;
        var window = gameWindow;
        scan.Busy = true;
        scan.Next = now + delay;
        try
        {
            T value = await Task.Run(() => read(window, scan.Reader));
            if (version == generation && CanRead && gameWindow == window && GetClientRect(window, out var rect)
                && w == rect.R && h == rect.B) commit(value);
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            scan.Next = Environment.TickCount64 + 750;
        }
        finally { scan.Busy = false; }
    }

    void PollLevel(int w,int h)
    {
        if (!CanRead || w<500 || h<300 || w>12000 || h>5000) return;
        var now = Environment.TickCount64;
        if (previewUntil>0 && now>=previewUntil)
        {
            previewUntil=0;
            FollowLevel();
            DrawPanel();
        }
        if (visible && carouselOpen && CarouselRound && now - lastCarouselSeen > 45000) ToggleCarousel();
        if (shopMarks.IsVisible && now >= shopMarkUntil) shopMarks.Hide();
        if ((Scouting || visible && Multiple) && automatic)
        {
            var region = labelRegion;
            double ax = levelX, ay = levelY;
            StartScan(levelScan, w, h, missing ? 650 : 340,
                (window, ocr) => ocr.Read(window, w, h, ax, ay, region), sample =>
                {
                    if (!automatic || !(Scouting || visible && Multiple)) return;
                    labelRegion = sample.Region;
                    AcceptLevel(sample.Value);
                    if (levels.Pending) levelScan.Next = 0;
                });
        }
        // Round information also disambiguates shared augment artwork with the board hidden.
        if (Scouting || Ready)
        {
            StartScan(roundScan, w, h, 510,
                (window, ocr) => ocr.ReadRegion(window, w/4, 0, w*37/100, h*8/100, w <= 1800 ? 2 : 1),
                words =>
                {
                    if (!Ready && !Scouting) return;
                    ObserveRoundHud(words, w, h);
                    if (roundReads > 0) roundScan.Next = 0;
                });
        }
        if (Scouting || visible && Ready)
        {
            StartScan<(ShopCapture? Image, LevelReader.HudWord[][] Words)>(shopScan, w, h, 340, async (window, ocr) =>
            {
                int x = w * 12 / 100, y = h * 77 / 100, width = w * 82 / 100, height = h - y;
                var pixels = LevelReader.CaptureVisible(window, x, y, width, height);
                if (pixels == null) return (null, Array.Empty<LevelReader.HudWord[]>());
                int strip = h / 10;
                var words = await ocr.ReadRegionPixels(pixels[^(strip*width*4)..], x, h-strip, width, strip, w <= 1750 ? 2 : 1);
                return (new ShopCapture(pixels, x, y, width, height), words);
            }, result =>
            {
                if ((visible || Scouting) && result.Image != null) ShowShopMarks(result.Words, result.Image);
            });
        }
        if (!labelMode && augmentVision is { } vision)
        {
            int delay = augmentTracker.Active ? 450 : shopNamesOnScreen < 2 ? 800 : 1800;
            string stage = AugmentStage;
            bool retry=augmentTracker.NeedsRetry;
            StartScan(augmentScan, w, h, delay,
                (window, ocr) => ReadAugmentHud(window,ocr,vision,w,h,stage,retry),
                read => ShowAugmentMarks(read,w));
        }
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
        var filter = new LevelFilter();
        foreach (int value in new[] { 5, 0, 6, 6, 8, 7, 0, 9, 9 })
            filter.Observe(value);
        if (filter.Level != 6 || !filter.Pending) throw new Exception("Unstable level");
        filter.Observe(9);
        for (int i = 0; i < 4; i++) filter.Observe(7);
        if (filter.Level != 9 || !filter.Observe(7) || filter.Level != 7) throw new Exception("Level correction");
        var xp = LevelReader.AboveXp([[new("Mua", new Rect(220,1050,39,14)), new("XP",new Rect(265,1050,26,14))]],1920,1200);
        if (xp.IsEmpty || !new Rect(xp.X, xp.Y, xp.Width, xp.Height).Contains(245,996)) throw new Exception("Level region above XP button");
        var testReader=new LevelReader();
        TestAugmentReader();
        if (Environment.GetEnvironmentVariable("AMEE_AUGMENT_AUDIT")=="1")
            await AuditAugments(testReader);
        if (Environment.GetEnvironmentVariable("AMEE_CARDS_FIXTURE") is { Length: > 0 } cards)
        {
            // 1398 x 872 crop of a 1920 x 1200 game window, captured at 125% Windows scaling.
            var shot = new BitmapImage(new Uri(cards));
            int width = shot.PixelWidth, height = 132;
            var pixels = new byte[width*height*4];
            var crop = new CroppedBitmap(shot,new Int32Rect(0,328,width,height));
            new FormatConvertedBitmap(crop, PixelFormats.Bgra32, null, 0).CopyPixels(pixels,width*4,0);
            var words = await testReader.ReadRegionPixels(pixels,264,516,width,height,1);
            var hits = FindAugmentCards(words,1920);
            var image = new byte[width*shot.PixelHeight*4];
            new FormatConvertedBitmap(shot,PixelFormats.Bgra32,null,0).CopyPixels(image,width*4,0);
            var vision = augmentVision!;
            var icons = await Task.Run(()=>ReadIcons(vision,image,width,264,188,1920,1200,"2-1"));
            var retry = await Task.Run(()=>ReadCardPixels(testReader,vision,image,264,188,width,1920,1200,"2-1",true));
            if (!ResolveCards(retry,1920,out _).Select(m=>m.Name).SequenceEqual(hits.Select(m=>m.Name)))
                throw new Exception("Failed to recover separate augment titles");
            var visualResult = string.Join(", ",icons.Select(m=>m.Name));
            System.IO.File.WriteAllText(System.IO.Path.Combine(Program.Root,"icon-check.txt"),$"{vision.Count} templates, {visualResult}");
            if (vision.Count!=data.GetProperty("augs").EnumerateObject().Count() ||
                !ResolveCards(new([],icons),1920,out _).Select(m=>m.Name).SequenceEqual(hits.Select(m=>m.Name)))
                throw new Exception($"Icon recovery: {vision.Count} templates, {visualResult}");
            if (vision.Identify(image,width,1173,279,478,"")!=null)
                throw new Exception("Assigned a tier to an ambiguous shared icon");
            var single = ResolveCards(new([[new("Trượng Đại Thiên Sứ",new Rect(855,598,212,20))]],[icons[1]]),1920,out bool confirmed);
            var one = new AugmentTracker();
            one.Observe(single,1920,confirmed ? 478 : 0);
            if (!one.Active || one.Names[1]!="DA_SeraphimsStaff" || one.Names.Count(s=>s!=null)!=1)
                throw new Exception("Independent single card recovery");
            var result = string.Join(", ",hits.Select(m => $"{m.Name} {m.X} {m.Y}"));
            System.IO.File.WriteAllText(System.IO.Path.Combine(Program.Root,"cards.txt"),result);
            if (!hits.Select(m => m.Name).SequenceEqual(new[]{"DA_IonicSpark19_ForeverBurningBrighter","DA_SeraphimsStaff","DA_GoldDestiny"}))
                throw new Exception("Three augment fixture: " + result);
            var state = new AugmentTracker();
            state.Observe(hits,1920);
            double top = BadgeTop(state,.8) * 1.25 - 188;
            if (top < 618 || top + AugmentHeight * 1.25 > 727) throw new Exception("Badges overlap text or reroll buttons");
            var canvas = AugmentCanvas(state,.8);
            canvas.Measure(new Size(1536,AugmentHeight));
            canvas.Arrange(new Rect(0,0,1536,AugmentHeight));
            var scene = new DrawingVisual();
            using (var dc = scene.RenderOpen())
            {
                dc.DrawImage(shot,new Rect(0,0,width,shot.PixelHeight));
                dc.PushTransform(new TranslateTransform(-264,top));
                dc.PushTransform(new ScaleTransform(1.25,1.25));
                dc.DrawRectangle(new VisualBrush(canvas) { ViewboxUnits=BrushMappingMode.Absolute, Viewbox=new Rect(0,0,1536,AugmentHeight) },
                    null,new Rect(0,0,1536,AugmentHeight));
            }
            var preview = new RenderTargetBitmap(width,shot.PixelHeight,96,96,PixelFormats.Pbgra32);
            preview.Render(scene);
            WriteSnapshot("cards.png",preview);
        }
        if (Environment.GetEnvironmentVariable("AMEE_HUD_FIXTURE") is { Length: > 0 } hudFile)
        {
            var screenshot = new BitmapImage(new Uri(hudFile));
            int width = screenshot.PixelWidth, height = screenshot.PixelHeight;
            async Task<LevelReader.HudWord[][]> ReadStrip(int x, int y, int w, int h, int scale)
            {
                var crop = new CroppedBitmap(screenshot, new Int32Rect(x, y, w, h));
                var buffer = new byte[w * h * 4];
                new FormatConvertedBitmap(crop, PixelFormats.Bgra32, null, 0).CopyPixels(buffer, w*4, 0);
                return await testReader.ReadRegionPixels(buffer, x, y, w, h, scale);
            }
            var levelWords = await ReadStrip(0,height*65/100,width*36/100,height-height*65/100,2);
            var roundWords = await ReadStrip(width/4,0,width*37/100,height*8/100,width <= 1800 ? 2 : 1);
            var row = await ReadStrip(width*12/100,height-height/10,width*82/100,height/10,width <= 1750 ? 2 : 1);
            var box = LevelReader.AboveXp(levelWords, width, height);
            var level = LevelReader.ReadLabel(levelWords);
            if (level == 0 && !box.IsEmpty)
                level = LevelReader.ReadLabel(await ReadStrip(box.X, box.Y, box.Width, box.Height, 3));
            var rounds = roundWords.SelectMany(line => line).Select(w => RoundCode(w.Text)).Where(n => n > 0);
            var shopRow = FindShopNames(row, ShopNames());
            var image=new byte[width*height*4];
            new FormatConvertedBitmap(screenshot,PixelFormats.Bgra32,null,0).CopyPixels(image,width*4,0);
            if (ReadIcons(augmentVision!,image,width,0,0,width,height,"2-1").Length>0)
                throw new Exception("Ordinary shop triggered augment icon match");
            if (Scouting)
            {
                AcceptLevel(level); AcceptLevel(level);
                ObserveOffers(shopRow.Select(m=>m.Name).ToArray());
                if (suggestedBuys.Count==0 || !suggestedBuys.IsSubsetOf(shopRow.Select(m=>m.Name))) throw new Exception("Real shop fixture has no actionable advice");
                var realShop = new ShopCapture(image,0,0,width,height);
                double spacing = ShopCapture.Pitch(shopRow.Select(m=>m.Location).ToArray());
                var boxes = shopRow.Where(m=>suggestedBuys.Contains(m.Name)).Select(m=>(m.Name,Box:realShop.Locate(m.Location,spacing))).ToArray();
                System.IO.File.WriteAllLines(System.IO.Path.Combine(Program.Root,"suggested-buys.txt"),boxes.Select(b=>$"{b.Name} {b.Box}"));
                if (boxes.Any(b=>b.Box.IsEmpty || b.Box.Width<width*.09 || b.Box.Height<height*.115))
                    throw new Exception("Missing shop frames for suggested units");
                Snapshot(selector,"scouting-shop.png");
            }
            string result = $"Level {level}, round {string.Join(",", rounds)}, shop {shopRow.Length}";
            System.IO.File.WriteAllText(System.IO.Path.Combine(Program.Root, "fixture.txt"), result);
            if (!testReader.Unavailable && (level != 3 || !rounds.Contains(14) || shopRow.Length != 5))
                throw new Exception("HUD fixture mismatch: " + result);
        }
        // Match the measured 216 x 167 shop cards, with names of very different widths.
        foreach (double scale in new[] { .75, 1, 1.25, 1.5 })
        {
            var scene = new DrawingVisual();
            using (var dc = scene.RenderOpen())
            {
                dc.PushTransform(new ScaleTransform(scale, scale));
                dc.DrawRectangle(ColorOf("#101618"), null, new Rect(0,0,480,181));
                foreach (var (name, left) in new[] { ("Katarina", 20), ("Kayn", 244) })
                {
                    dc.DrawRectangle(Brushes.Black,null,new Rect(left,12,217,167));
                    dc.DrawRectangle(ColorOf("#324049"),null,new Rect(left+2,14,213,163));
                    dc.DrawRectangle(ColorOf("#192733"),null,new Rect(left+4,16,209,159));
                    dc.DrawImage(new BitmapImage(new Uri(System.IO.Path.Combine(Program.Www,"img",$"DA_{name}19_wide.png"))),
                        new Rect(left+6,19,205,118));
                    var label = new FormattedText(name, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        new Typeface(new FontFamily("Georgia"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                        17, Brushes.White, 1);
                    dc.DrawText(label, new Point(left+9,149));
                    dc.DrawText(new FormattedText("1", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        new Typeface("Segoe UI"), 16, ColorOf(Amber), 1), new Point(left+197,148));
                }
            }
            int w = (int)(480*scale), h = (int)(181*scale);
            var sample = new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            sample.Render(scene);
            var pixels = new byte[w*h*4];
            new FormatConvertedBitmap(sample, PixelFormats.Bgra32, null, 0).CopyPixels(pixels,w*4,0);
            var shot = new ShopCapture(pixels, 0, 0, w, h);
            int strip = (int)(45*scale);
            var labels = FindShopNames(await testReader.ReadRegionPixels(pixels[^(strip*w*4)..],0,h-strip,w,strip,2), ShopNames());
            var pitch = ShopCapture.Pitch(labels.Select(r => r.Location).ToArray());
            var report = string.Join("\n", labels.Select(r => $"{r.Name} {r.Location} => {shot.Locate(r.Location,pitch)} / {shot.Locate(r.Location,0)}"));
            System.IO.File.WriteAllText(System.IO.Path.Combine(Program.Root, $"shop-{scale}.txt"), report);
            if (!testReader.Unavailable && scale == 1 && !labels.Any(r => r.Name == "kayn")) throw new Exception("Kayn not found in shop");
            foreach (var (name, label) in labels.Concat(new[] { ("kayn", new Rect(254*scale,153*scale,44*scale,13*scale)) }))
            {
                if (name != "kayn" && name != "katarina") continue;
                foreach (double spacing in new[] { pitch, 0 })
                {
                    var rect = shot.Locate(label, spacing);
                    if (rect.IsEmpty || Math.Abs(rect.Left / scale - (name == "kayn" ? 244 : 20)) > 4 ||
                        Math.Abs(rect.Top / scale - 12) > 4 || Math.Abs(rect.Width / scale - 217) > 6 || Math.Abs(rect.Bottom / scale - 179) > 4)
                        throw new Exception($"Shop frame mismatch {scale} {name} {rect}");
                    if (scale == 1 && name == "kayn")
                    {
                        var frame = ShopFrame(rect.Width, rect.Height);
                        frame.Measure(rect.Size);
                        frame.Arrange(new Rect(rect.Size));
                        var overlay = new DrawingVisual();
                        using (var dc = overlay.RenderOpen()) dc.DrawRectangle(new VisualBrush(frame), null, rect);
                        sample.Render(overlay);
                        WriteSnapshot("shop.png", sample);
                    }
                }
            }
        }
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
            int found=await Task.Run(() => testReader.ReadPixels(pixels,w,h,digit,digit?4:2));
            if (!digit && !testReader.Unavailable)
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                var lines = await Task.Run(() => testReader.ReadRegionPixels(pixels,0,0,w,h,2));
                long search = timer.ElapsedMilliseconds;
                var spot = LevelReader.LabelRegion(lines,w,h);
                if (spot.IsEmpty) throw new Exception($"Missed label {text}");
                var cropped = new CroppedBitmap(sample,spot);
                var patch = new byte[spot.Width*spot.Height*4];
                cropped.CopyPixels(patch,spot.Width*4,0);
                timer.Restart();
                for (int i = 0; i < 5; i++)
                    if (await Task.Run(() => testReader.ReadPixels(patch,spot.Width,spot.Height,false,2)) != expected)
                        throw new Exception($"Lost level after narrowing ROI {text}");
                System.IO.File.WriteAllText(System.IO.Path.Combine(Program.Root, $"timing-{expected}.txt"),
                    $"{w}x{h} search {search}ms, {spot.Width}x{spot.Height} cached label mean {timer.ElapsedMilliseconds/5.0:F1}ms");
            }
            if (!testReader.Unavailable && found!=expected) throw new Exception($"OCR level expected {expected}, read {found}");
        }
    }
}
