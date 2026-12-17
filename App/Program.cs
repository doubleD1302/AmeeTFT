using Microsoft.Data.Sqlite;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;
using J = System.Text.Json.JsonElement;
using BitmapImage = System.Windows.Media.Imaging.BitmapImage;

namespace TftDesk;

static class Program
{
    internal const string Name = "AmeeTFT";
    internal static string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NhipCoTFT");
    internal static string Www = Path.Combine(AppContext.BaseDirectory, "www");
    [STAThread]
    public static int Main(string[] args)
    {
        bool smoke = args.Contains("--smoke");
        if (smoke) Root = Environment.GetEnvironmentVariable("NHIPCO_CHECK") ?? Path.Combine(AppContext.BaseDirectory, "Smoke");
        Directory.CreateDirectory(Root);
        using var single = new Mutex(true, smoke ? "Local\\NhipCoCheck" : "Local\\NhipCoTFT", out bool first);
        if (!first) { if (!smoke) MessageBox.Show("Ứng dụng đang chạy. Hãy mở lại từ thanh tác vụ.", Name); return 1; }
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.DispatcherUnhandledException += (_, e) => { Log(e.Exception); if (!smoke) MessageBox.Show(e.Exception.Message, Name); e.Handled = true; app.Shutdown(2); };
        try
        {
            SQLitePCL.Batteries_V2.Init();
            var shell = new Shell(smoke);
            int result = app.Run(shell);
            if (!smoke && result == 0 && shell.PendingInstall is { } update)
            {
                single.ReleaseMutex();
                single.Dispose();
                update.Install(Root);
            }
            return result;
        }
        catch (Exception e) { Log(e); if (!smoke) MessageBox.Show(e.Message, Name); return 2; }
    }
    public static void Log(Exception e) => File.AppendAllText(Path.Combine(Root, "errors.txt"), DateTime.UtcNow + " " + e + "\n");
}
sealed class Storage : IDisposable
{
    readonly SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = Path.Combine(Program.Root, "desk.db") }.ToString());
    public Storage()
    {
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "CREATE TABLE IF NOT EXISTS settings(k TEXT PRIMARY KEY, value TEXT NOT NULL)";
        cmd.ExecuteNonQuery();
    }
    public void Save(string k, string value)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "INSERT OR REPLACE INTO settings(k,value) VALUES ($key,$val)";
        cmd.Parameters.AddWithValue("$key", k); cmd.Parameters.AddWithValue("$val", value); cmd.ExecuteNonQuery();
    }
    public J Read(string k)
    {
        using var cmd = connection.CreateCommand(); cmd.CommandText = "SELECT value FROM settings WHERE k=$key";
        cmd.Parameters.AddWithValue("$key", k);
        return JsonSerializer.Deserialize<J>(cmd.ExecuteScalar() as string ?? "{}");
    }
    public void Dispose() => connection.Dispose();
}
sealed partial class Shell : Window
{
    [StructLayout(LayoutKind.Sequential)] struct NativePoint { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct NativeRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct MinMaxInfo
    {
        public NativePoint Reserved, MaxSize, MaxPosition, MinTrackSize, MaxTrackSize;
    }
    [StructLayout(LayoutKind.Sequential)] struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor, Work;
        public uint Flags;
    }
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr handle, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr handle, out NativeRect rect);

    readonly WebView2 browser = new();
    readonly Storage store = new();
    readonly CatalogUpdates catalogs = new(Program.Root, Program.Www);
    readonly bool smoke;
    readonly OverlayManager overlays;
    public bool BrowserReady { get; private set; }
    readonly bool resumeOverlay = Environment.GetCommandLineArgs().Contains("--resume-overlay");
    const string Origin = "https://nhipco.local/";
    public Shell(bool test)
    {
        smoke = test;
        Title = Program.Name;
        Icon = new BitmapImage(new Uri(Path.Combine(Program.Www, "brand", "amee.png")));
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        if (resumeOverlay && !smoke) { ShowActivated = false; WindowState = WindowState.Minimized; }
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(12, 16, 20)); Content = browser;
        if (smoke) { Opacity = 0; ShowInTaskbar = false; ShowActivated = false; WindowState = WindowState.Normal; }
        browser.DefaultBackgroundColor = System.Drawing.Color.FromArgb(12, 16, 20);
        overlays = new OverlayManager(this, store, Toast, catalogs.Current);
        SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(handle)?.AddHook(WorkAreaBounds);
            if (!resumeOverlay || smoke) WindowState = WindowState.Maximized;
            if (!smoke) overlays.Bind();
        };
        Loaded += Start;
        Closed += (_, _) => { StopUpdates(); overlays.Dispose(); browser.Dispose(); store.Dispose(); };
    }
    static bool MonitorBounds(IntPtr handle, out MonitorInfo display)
    {
        display = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return GetMonitorInfo(MonitorFromWindow(handle, 2), ref display);
    }
    IntPtr WorkAreaBounds(IntPtr handle, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message != 0x0024 || !MonitorBounds(handle, out var display)) return IntPtr.Zero;
        var limits = Marshal.PtrToStructure<MinMaxInfo>(lParam);
        // WM_GETMINMAXINFO positions are relative to this monitor, including on secondary displays.
        limits.MaxPosition = new NativePoint { X = display.Work.Left - display.Monitor.Left, Y = display.Work.Top - display.Monitor.Top };
        limits.MaxSize = new NativePoint { X = display.Work.Right - display.Work.Left, Y = display.Work.Bottom - display.Work.Top };
        Marshal.StructureToPtr(limits, lParam, false);
        handled = true;
        return IntPtr.Zero;
    }
    public void OpenCompositions()
    {
        WindowState = WindowState.Maximized;
        if (!smoke && !Activate())
        {
            Topmost = true;
            Activate();
            Topmost = false;
        }
        Post(new { type = "showCompositions" });
    }
    bool suspending;
    async void UpdateBrowserMemory(object? sender,EventArgs args)
    {
        if(smoke || !IsLoaded || !BrowserReady)return;
        try
        {
            var core=browser.CoreWebView2;
            if(core==null)return;
            bool minimized=WindowState==WindowState.Minimized;
            if(!minimized && core.IsSuspended)core.Resume();
            core.MemoryUsageTargetLevel=minimized || !IsActive
                ?CoreWebView2MemoryUsageTargetLevel.Low:CoreWebView2MemoryUsageTargetLevel.Normal;
            if(minimized && !core.IsSuspended && !suspending)
            {
                suspending=true;
                try
                {
                    if(await core.TrySuspendAsync() && IsLoaded && WindowState!=WindowState.Minimized)core.Resume();
                }
                finally{suspending=false;}
            }
        }
        catch(Exception e) when(e is InvalidOperationException or NotImplementedException or COMException or NotSupportedException)
        {
            // Older WebView2 runtimes can omit the optional memory hints.
        }
    }
    async void Start(object sender, RoutedEventArgs args)
    {
        var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Program.Root, "view"));
        await browser.EnsureCoreWebView2Async(env);
        var core = browser.CoreWebView2;
        core.SetVirtualHostNameToFolderMapping("nhipco.local", Program.Www, CoreWebView2HostResourceAccessKind.Deny);
        core.Settings.AreDevToolsEnabled = false; core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsStatusBarEnabled = false; core.Settings.IsZoomControlEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.NavigationStarting += (_, e) => e.Cancel = e.Uri != Origin + "index.html";
        core.NewWindowRequested += (_, e) => e.Handled = true;
        core.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
        core.WebMessageReceived += Message;
        Activated+=UpdateBrowserMemory;
        Deactivated+=UpdateBrowserMemory;
        StateChanged+=UpdateBrowserMemory;
        core.Navigate(Origin + "index.html");
        if (smoke) { await Task.Delay(Environment.GetEnvironmentVariable("AMEE_AUGMENT_AUDIT")=="1" ? 90000 : 25000); if (IsLoaded) Application.Current.Shutdown(9); }
    }
    public void Post(object m) { if (IsLoaded) browser.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(m)); }
    void Toast(string s) => Post(new { type = "toast", message = s });
    async void Message(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (e.Source != Origin + "index.html") return;
        try
        {
            var m = JsonSerializer.Deserialize<J>(e.WebMessageAsJson);
            switch (m.GetProperty("type").GetString())
            {
                case "ready": Post(new { type = "init", catalog = catalogs.Current, state = store.Read("profile"), history=overlays.Archive.History(), status = overlays.Status, resume = resumeOverlay && !smoke }); break;
                case "loaded" when !smoke: BrowserReady = true; StartUpdates(); UpdateBrowserMemory(this,EventArgs.Empty); ShowPendingReview(); break;
                case "editReport":
                    overlays.Archive.Edit(m.GetProperty("id").GetString()!,
                        m.TryGetProperty("place",out var place) && place.ValueKind==JsonValueKind.Number?place.GetInt32():null,
                        m.TryGetProperty("remove",out var remove) && remove.ValueKind==JsonValueKind.True,
                        m.TryGetProperty("health",out var corrections)?corrections:default,
                        m.TryGetProperty("amendment",out var amendment)?amendment:default);
                    Post(new{type="reviewSaved",history=overlays.Archive.History()});
                    break;
                case "sync" when !smoke: await CheckUpdates(true); break;
                case "autoUpdate" when !smoke: ChangeUpdates(m); break;
                case "installUpdate" when !smoke: InstallNow(); break;
                case "save": store.Save("profile", m.GetProperty("state").GetRawText()); break;
                case "minimizeWindow": WindowState = WindowState.Minimized; break;
                case "closeWindow": Close(); break;
                case "pin": overlays.Pin(m.GetProperty("pin")); break;
                case "preparePin": overlays.Prepare(m.GetProperty("library"), catalogs.Current); break;
                case "unpin": overlays.Unpin(); break;
                case "compact": overlays.Compact(); break;
                case "toggle": overlays.Toggle(); break;
                case "labels": overlays.Labels(m.GetProperty("comp").GetString()); break;
                case "align": overlays.Align(); break;
                case "hide": overlays.Hide(); break;
                case "reset": overlays.Reset(); break;
                case "opacity": overlays.Opacity(m.GetProperty("value").GetDouble()); break;
                case "copy":
                    Clipboard.SetText(m.GetProperty("code").GetString()!); Toast("Đã sao chép Mã Đội."); break;
                case "source":
                    string? url = m.GetProperty("id").GetString() switch { "comps" => "https://www.metatft.com/comps", "augments" => "https://www.metatft.com/augments", "riot" => "https://developer.riotgames.com/docs/tft", _ => null };
                    if (url != null) Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); break;
                case "ocr":
                    var id = m.GetProperty("request").GetInt32();
                    try { var text = await Recognize(m.GetProperty("image").GetString()!); Post(new { type = "ocr", text, request = id }); }
                    catch (Exception) { Post(new { type = "ocr", text = "", request = id }); Toast("Chưa đọc được ảnh. Hãy kiểm tra gói OCR của Windows."); }
                    break;
                case "loaded" when smoke:
                    await Task.Delay(650);
                    var handle = new WindowInteropHelper(this).Handle;
                    if (WindowStyle != WindowStyle.None || WindowState != WindowState.Maximized ||
                        !MonitorBounds(handle, out var display) || !GetWindowRect(handle, out var rect) ||
                        Math.Abs(rect.Left - display.Work.Left) > 1 || Math.Abs(rect.Top - display.Work.Top) > 1 ||
                        Math.Abs(rect.Right - display.Work.Right) > 1 || Math.Abs(rect.Bottom - display.Work.Bottom) > 1)
                        throw new Exception("The main window does not fit the Windows work area.");
                    string check = await browser.ExecuteScriptAsync("document.querySelectorAll('.listrow').length");
                    if (check == "0") throw new Exception("No compositions");
                    var commandOpen = await browser.ExecuteScriptAsync(
                        "document.dispatchEvent(new KeyboardEvent('keydown', {key:'k', ctrlKey:true})); document.querySelector('#command').open");
                    if (commandOpen != "true") throw new Exception("Command palette shortcut");
                    await browser.ExecuteScriptAsync("document.querySelector('#command').close()");
                    store.Save("test", "{\"ok\":true}"); if (!store.Read("test").GetProperty("ok").GetBoolean()) throw new Exception("Storage");
                    using (var file = File.Create(Path.Combine(Program.Root, "main.png"))) await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, file);
                    overlays.Test();
                    await overlays.TestLevelReader();
                    var review=overlays.TestMatchReports();
                    Post(new{type="matchFinished",gameId=review.Id,open=true,history=overlays.Archive.History()});
                    await Task.Delay(250);
                    if(await browser.ExecuteScriptAsync("document.querySelectorAll('.mr-row').length")!="6")
                        throw new Exception("Automatic match review did not open.");
                    using(var file=File.Create(Path.Combine(Program.Root,"review.png")))
                        await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
                    await browser.ExecuteScriptAsync("document.querySelector('[data-a=\"match:stage,3\"]').click()");
                    await Task.Delay(120);
                    if(await browser.ExecuteScriptAsync("document.querySelectorAll('#matchJournal tbody tr').length")!="5")
                        throw new Exception("Stage journal did not load.");
                    using(var file=File.Create(Path.Combine(Program.Root,"journal.png")))
                        await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
                    await browser.ExecuteScriptAsync("document.querySelector('#rail [data-a=\"go:items\"]').click()");
                    overlays.OpenMainComps();
                    await Task.Delay(100);
                    if (await browser.ExecuteScriptAsync("Boolean(document.querySelector('.academy .tierband'))") != "true")
                        throw new Exception("The overlay did not return to the team library.");
                    ReportUpdates();
                    await browser.ExecuteScriptAsync("document.querySelector('#rail [data-a=\"go:setting\"]').click()");
                    if (await browser.ExecuteScriptAsync("document.querySelectorAll('#update-panel [role=switch]').length") != "2")
                        throw new Exception("Update controls did not load.");
                    await browser.ExecuteScriptAsync("document.querySelector('#rail [data-a=\"go:coach\"]').click()");
                    if (await browser.ExecuteScriptAsync("document.querySelectorAll('.lab-steps button').length") != "5")
                        throw new Exception("Training room did not load.");
                    await browser.ExecuteScriptAsync("document.querySelector('[data-a=\"lab:step,2\"]').click()");
                    if (await browser.ExecuteScriptAsync("document.querySelectorAll('.lab-board button').length") != "28")
                        throw new Exception("Training board did not load.");
                    var ocrResult = "not available";
                    try
                    {
                        var sample = await browser.ExecuteScriptAsync("(()=>{let c=document.createElement('canvas');c.width=550;c.height=110;let g=c.getContext('2d');g.fillStyle='white';g.fillRect(0,0,550,110);g.fillStyle='black';g.font='42px Arial';g.fillText('Round 4-1 Gold 36',20,68);return c.toDataURL().split(',')[1]})()");
                        ocrResult = await Recognize(JsonSerializer.Deserialize<string>(sample)!);
                    }
                    catch (Exception err) { Program.Log(err); }
                    File.WriteAllText(Path.Combine(Program.Root, "ok.txt"), $"Loaded {check} groups. Work area {rect.Right-rect.Left}x{rect.Bottom-rect.Top}, monitor {display.Monitor.Right-display.Monitor.Left}x{display.Monitor.Bottom-display.Monitor.Top}, training, SQLite and overlay controls passed. OCR: " + ocrResult);
                    Application.Current.Shutdown(0); break;
            }
        }
        catch (Exception ex) { Program.Log(ex); Toast("Thao tác chưa hoàn tất. " + ex.Message); if (smoke) Application.Current.Shutdown(3); }
    }
    static async Task<string> Recognize(string base64)
    {
        if (base64.Length > 12500000) throw new InvalidDataException();
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream))
        {
            writer.WriteBytes(Convert.FromBase64String(base64)); await writer.StoreAsync(); writer.DetachStream();
        }
        stream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(stream);
        using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);
        var engine = OcrEngine.TryCreateFromUserProfileLanguages() ?? OcrEngine.AvailableRecognizerLanguages.Select(OcrEngine.TryCreateFromLanguage).FirstOrDefault();
        return engine == null ? "" : (await engine.RecognizeAsync(bitmap)).Text;
    }
}

