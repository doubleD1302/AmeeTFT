using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Globalization;
using J = System.Text.Json.JsonElement;

namespace TftDesk;

sealed partial class OverlayManager : IDisposable
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int index, int value);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder value, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr window, StringBuilder value, int max);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out Rect32 rect);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref Pt p);
    [StructLayout(LayoutKind.Sequential)] struct Rect32 { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct Pt { public int X, Y; }
    static readonly Dictionary<string,Brush> brushes=[];
    static Brush ColorOf(string s)
    {
        if(brushes.TryGetValue(s,out var existing))return existing;
        var brush=(Brush)new BrushConverter().ConvertFromString(s)!;
        brush.Freeze();
        if(brushes.Count<160)brushes[s]=brush;
        return brush;
    }
    static TextBlock Txt(string s, double size = 13, string color = "#F1F1F2", bool bold = false) => new()
    {
        Text = s,
        FontSize = size,
        Foreground = ColorOf(color),
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(2, 2, 2, 2),
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal
    };
    static Border Panel(UIElement content) => new()
    {
        Background = ColorOf("#FA151517"),
        BorderBrush = ColorOf("#424247"),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(13),
        Padding = new Thickness(11),
        Child = content
    };
    static Window Float(double width) => new() { Width = width, SizeToContent = SizeToContent.Height, AllowsTransparency = true, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowActivated = false, ShowInTaskbar = false, Topmost = true, Background = Brushes.Transparent };
    static void Through(Window w, bool on)
    {
        var hwnd = new WindowInteropHelper(w).EnsureHandle();
        const int flags = 0x20 | 0x08000000;
        int old = GetWindowLong(hwnd, -20);
        SetWindowLong(hwnd, -20, on ? old | flags : old & ~flags);
    }
    static string Norm(string s) => string.Concat(s.ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
    static readonly Dictionary<string, BitmapImage> icons = new();
    static Image Icon(string id, double size)
    {
        var im = new Image { Width = size, Height = size, Stretch = Stretch.UniformToFill };
        RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality);
        if (id.Length < 90 && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '_' || c == '+'))
        {
            string path = Path.Combine(Program.Www, "img", id + ".png");
            if (!icons.TryGetValue(path, out var bitmap) && File.Exists(path))
            {
                bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.DecodePixelWidth=88;
                bitmap.CacheOption=BitmapCacheOption.OnLoad;
                bitmap.UriSource=new Uri(path);
                bitmap.EndInit();
                bitmap.Freeze();
                if(icons.Count>=240)icons.Remove(icons.Keys.First());
                icons[path] = bitmap;
            }
            im.Source = bitmap;
        }
        return im;
    }
    readonly Shell shell;
    readonly Action<string> toast;
    readonly Storage store;
    J data;
    public bool InMatch { get; private set; }
    readonly Window panel = Float(390);
    readonly Window tips = Float(40);
    readonly Window[] labels = [Float(60), Float(60), Float(60)];
    readonly string?[] options = new string?[3];
    readonly string[] shortcuts = ["Q", "W", "E", "R", "A", "1", "2", "3", "M", "←", "→", "C", "T", "L", "G", "D"];
    readonly HashSet<int> registered = [];
    int keyMode;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    readonly DispatcherTimer hoverTimer = new() { Interval = TimeSpan.FromMilliseconds(70) };
    J pinned;
    int step, page;
    bool compact = true, zoom;
    J Boards => pinned.GetProperty("boards");
    J Current => Boards[page];
    string comp = "", round = "2-1";
    bool locked = true, reminder, labelMode, editing, active;
    const double DefaultAnchor = .74, DefaultSpacing = .25;
    double x = 10, y = 10, anchor = DefaultAnchor, separation = DefaultSpacing;
    IntPtr main, previous;
    uint previousPid;
    bool gameActive;
    string lastGame = "Chưa nhận diện cửa sổ TFT từ khi mở app.";
    string report = "", keyReport = "";
    Rect frame;
    Window? picker;
    public OverlayManager(Shell owner, Storage db, Action<string> notify, J catalog)
    {
        shell = owner; store = db; toast = notify;
        Archive=new MatchArchive(db);
        data = catalog;
        var pos = db.Read("anchor");
        automatic = db.Read("autoLevel").ValueKind != JsonValueKind.False;
        var spot = db.Read("levelSpot");
        if (spot.TryGetProperty("x",out var sx) && spot.TryGetProperty("y",out var sy)) {
            levelX=sx.GetDouble(); levelY=sy.GetDouble();
        }
        if (pos.TryGetProperty("anchor", out var savedAnchor) && savedAnchor.GetDouble() != .245)
            anchor = savedAnchor.GetDouble();
        if (pos.TryGetProperty("separation", out var savedSpacing) && savedSpacing.GetDouble() != .228)
            separation = savedSpacing.GetDouble();
        panel.MouseLeftButtonDown += (_, e) => { if (!locked && e.ButtonState == MouseButtonState.Pressed) { panel.DragMove(); x = panel.Left - frame.X; y = panel.Top - frame.Y; SavePos(); } };
        timer.Tick += (_, _) => Track();
        shopTimer.Tick += (_, _) => PollShop();
        hoverTimer.Tick += (_, _) => TrackInspector();
        frame = new Rect(0, 0, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
    }
    void SavePos() => store.Save("anchor", JsonSerializer.Serialize(new { x, y, anchor, separation }));
    public string Bind()
    {
        main = new WindowInteropHelper(shell).Handle;
        HwndSource.FromHwnd(main)?.AddHook(Hook);
        timer.Start();
        hoverTimer.Start();
        shopTimer.Start();
        return Status;
    }
    string EnableKeys()
    {
        List<string> failures = [];
        for (int i = 0; i < shortcuts.Length; i++)
        {
            if (i == 14 && tockers) continue;
            if (i is >= 5 and <= 7 or 11 ? !labelMode : i is not (0 or 4) && !visible && !(i==15&&Scouting)) continue;
            uint key = i switch { 9 => 0x25, 10 => 0x27, _ => shortcuts[i][0] };
            if (RegisterHotKey(main, 210 + i, 0x4001, key)) registered.Add(i);
            else failures.Add("Alt + " + shortcuts[i]);
        }
        keyReport = failures.Count > 0 ? "Phím đang được dùng bởi ứng dụng khác: " + string.Join(", ", failures) : "Phím tắt đã sẵn sàng.";
        return Status;
    }
    void DisableKeys()
    {
        foreach (var i in registered) UnregisterHotKey(main, 210 + i);
        registered.Clear(); if (!keyReport.StartsWith("Phím đang")) keyReport = "";
    }
    IntPtr Hook(IntPtr h, int msg, IntPtr wp, IntPtr lp, ref bool handled)
    {
        if (msg != 0x312 || !active) return IntPtr.Zero;
        int i = wp.ToInt32() - 210;
        if (i < 0 || i >= shortcuts.Length) return IntPtr.Zero;
        handled = true;
        shell.Dispatcher.BeginInvoke(() => KeyAction(i));
        return IntPtr.Zero;
    }
    void KeyAction(int i)
    {
        Track();
        if (!active || !registered.Contains(i)) return;
        if (i == 0) Toggle();
        else if (i == 4) Labels(null);
        else if (i == 11) Align();
        else if (i is >= 5 and <= 7 && labelMode) Pick(i - 5);
        else if (i==15 && Scouting && !menuOpen && !labelMode) BindWearer();
        else if (visible)
        {
            switch (i)
            {
                case 1: locked = !locked; Through(panel, locked); DrawPanel(); break;
                case 2: SelectStep((step + 1) % Steps.GetArrayLength()); break;
                case 3: ToggleTips(); break;
                case 8: Compact(); break;
                case 9: ChangeLevel(-1); break;
                case 10: ChangeLevel(1); break;
                case 12: ToggleTracking(); break;
                case 13: Calibrate(); break;
                case 14: ToggleCarousel(); break;
                case 15: BindWearer(); break;
            }
        }
        Track();
    }

    bool visible;
    readonly MatchPresence presence = new();
    int match;
    DateTime started;
    IntPtr gameWindow;
    uint gamePid;
    bool tockers;
    readonly J trialSteps = JsonSerializer.Deserialize<J>(
        File.ReadAllBytes(Path.Combine(Program.Www, "data", "tockers.json")));
    J Steps
    {
        get
        {
            var guide = library.TryGetValue(comp, out var entry) ? entry : pinned;
            if (!tockers) return guide.GetProperty("steps");
            return guide.TryGetProperty("trialSteps", out var tailored) ? tailored : trialSteps;
        }
    }
    bool Ready => pinned.ValueKind == JsonValueKind.Object;
    public string Status => lastGame + " " + (Ready ? $"{pinned.GetProperty("name").GetString()} · Cấp {Current.GetProperty("lv").GetInt32()}. " : "") + keyReport;
    void SaveView()
    {
        fallbackPage=page;
        store.Save("panelView", JsonSerializer.Serialize(new { page }));
    }
    void ApplyPin(J pin, int index)
    {
        ClearSuggestions();
        pinned = pin;
        fallbackPage=page = Math.Clamp(index, 0, Boards.GetArrayLength() - 1);
        previewUntil=0;
        generation++;
        shopMarks.Hide();
        shopNamesOnScreen = 0;
        levelScan.Next = roundScan.Next = shopScan.Next = 0;
        followedStep = -1;
        comp = pin.GetProperty("comp").GetString() ?? "";
        SetCarousel(CarouselRound);
        backdrop = Math.Clamp(pin.GetProperty("opacity").GetDouble(), .6, 1);
        SetStage();
        DrawPanel();
        if (labelMode) DrawLabels();
    }
    readonly Dictionary<string, J> library = [];
    bool pendingOpen;
    bool hasRoute => Ready && !tockers && Steps[0].GetArrayLength() >= 3;
    void Prepare(J collection) => Prepare(collection, data);
    public void Prepare(J collection, J catalog)
    {
        generation++;
        data = catalog;
        augmentVision = new AugmentVision(catalog);
        itemVision = new ItemVision(catalog);
        icons.Clear();
        splashImages.Clear();
        shopNames = null;
        augmentNames = null;
        ResetAugmentHud();
        library.Clear();
        foreach (var entry in collection.EnumerateArray())
            library[entry.GetProperty("comp").GetString()!] = entry;
        BuildRoutes();
        if(!InMatch || Ready)ClearSuggestions();
        else suggestionKey="";
        var saved = store.Read("pinnedBoard");
        var state = store.Read("panelView");
        if (saved.TryGetProperty("boards", out var rows) && rows.GetArrayLength() > 0 &&
            saved.GetProperty("patch").GetString() == data.GetProperty("meta").GetProperty("patch").GetString())
        {
            int original = saved.GetProperty("page").GetInt32();
            int index = state.TryGetProperty("page", out var p) ? p.GetInt32() : original;
            // Use the current catalog for a pinned main guide. Preserve custom boards and explicit alternatives.
            if (original >= 0 && original < rows.GetArrayLength() &&
                rows[original].TryGetProperty("source", out var source) && source.GetString() == "Bài chính" &&
                library.TryGetValue(saved.GetProperty("comp").GetString() ?? "", out var fresh))
            {
                saved = fresh;
                if (index == original) index = fresh.GetProperty("page").GetInt32();
            }
            ApplyPin(saved, index);
            pendingOpen = true;
            if (active) OpenPinned();
        }
        else pinned = default;
        DrawSelector();
        NotifyPin(false);
    }
    void NotifyPin(bool fromGame)
    {
        if (main != IntPtr.Zero) shell.Post(new { type="pinState", name=Ready ? pinned.GetProperty("name").GetString() : "", comp, fromGame });
    }
    public void Pin(J pin, bool fromGame = false)
    {
        ApplyPin(pin, pin.GetProperty("page").GetInt32());
        store.Save("pinnedBoard", pin.GetRawText());
        SaveView();
        pendingOpen = true;
        if (active) OpenPinned();
        CloseSelector();
        NotifyPin(fromGame);
    }
    public void Unpin()
    {
        generation++;
        previewUntil=0;
        ClearSuggestions();
        shopScan.Next = roundScan.Next = levelScan.Next = shopNamesOnScreen = 0;
        Hide();
        pendingOpen = false;
        pinned = default;
        comp = "";
        store.Save("pinnedBoard", "{}");
        store.Save("panelView", "{}");
        CloseSelector();
        NotifyPin(false);
    }
    static int StageFor(int lv) => lv <= 5 ? 0 : lv <= 7 ? 1 : 2;
    void SetStage()
    {
        int lv = Current.GetProperty("lv").GetInt32();
        int next;
        if (hasRoute && detectedRound > 0)
            next = Enumerable.Range(0, Steps.GetArrayLength())
                .LastOrDefault(i => RoundCode(Steps[i][0].GetString()!) <= detectedRound);
        else if (hasRoute)
            next = Enumerable.Range(0, Steps.GetArrayLength()).OrderBy(i=>Math.Abs(Steps[i][2].GetInt32()-lv)).First();
        else
            next = Math.Min(Steps.GetArrayLength()-1,
                detectedRound == 0 || levels.Level > 0 || !automatic ? StageFor(lv) :
                detectedRound < 30 ? 0 : detectedRound < 50 ? 1 : 2);
        if (next == followedStep) return;
        step = followedStep = next;
        if (visible) reminder = true;
    }
    void ChangeLevel(int delta)
    {
        if (!Ready) return;
        page = Math.Clamp(page + delta, 0, Boards.GetArrayLength() - 1);
        followedStep = -1;
        SetStage();
        if (automatic && Multiple && levels.Level>0)
            previewUntil=Environment.TickCount64+12000;
        else SaveView();
        DrawPanel();
    }
    public void Compact()
    {
        if (!active || !visible) { toast("Trong trận, nhấn Alt + M để đổi kích thước bảng đã ghim."); return; }
        compact = !compact;
        DrawPanel();
    }
    public void Opacity(double value)
    {
        backdrop = Math.Clamp(value, .6, 1);
        if (Ready && visible) DrawPanel();
    }
    public void Toggle()
    {
        if (!active) { toast("Bảng đã ghim sẽ tự mở khi vào trận."); return; }
        if (!Ready) { ToggleSelector(); return; }
        if (visible) { generation++; shopNamesOnScreen = 0; visible = false; panel.Hide(); tips.Hide(); shopMarks.Hide(); inspector.Hide(); CloseProgress(); DrawSelector(); return; }
        OpenPinned();
    }
    void OpenPinned()
    {
        if (exploring)
        {
            generation++;
            ClearSuggestions();
            shopMarks.Hide();
            shopScan.Next=0;
        }
        pendingOpen = false;
        visible = compact = locked = true;
        reminder = true;
        zoom = false;
        followedStep = -1;
        x = y = 10;
        if (Multiple && automatic && detectedRound == 0 && levels.Level == 0) { step = followedStep = 0; }
        else SetStage();
        FollowLevel();
        Through(panel, true);
        DrawPanel();
    }
    void UpdatePresence(bool focused, bool inMatch, int session, bool trial)
    {
        InMatch = inMatch;
        bool entered = inMatch && session != match;
        if (entered || (!inMatch && (active || levels.Level!=0))) {
            ResetTracking();
            ResetHud();
            ResetProgress();
            page=fallbackPage;
            if (Scouting) DrawSelector();
        }
        if (active && (!focused || !inMatch))
        {
            generation++;
            ResetAugmentHud();
            ReleaseScanBuffers();
            if(!inMatch){icons.Clear();splashImages.Clear();}
        }
        if (!active && focused) levelScan.Next = roundScan.Next = shopScan.Next = 0;
        if (!inMatch || entered)
        {
            if (visible || labelMode || editing || menuOpen) Hide();
            tockers = inMatch && trial;
            round = tockers ? "Gà Máy" : "2-1";
            if (entered)
            {
                pendingOpen = Ready;
                CloseSelector();
            }
        }
        match = session;
        active = focused && inMatch;
        if (active && pendingOpen && Ready) OpenPinned();
    }

    static bool IsTftProcess(string name) =>
        name.Replace(" ", "").ToLowerInvariant() is
            "tftclient-win64-shipping" or "tftclient" or "tft-win64-shipping" or
            "leagueoflegends" or "teamfighttactics" or "tft";

    static bool IsTftWindow(IntPtr window, uint pid)
    {
        if (window == IntPtr.Zero || pid == 0) return false;
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById((int)pid);
            if (!string.IsNullOrWhiteSpace(process.ProcessName)) return IsTftProcess(process.ProcessName);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
        // Some protected game windows only expose the window class and caption.
        var cls = new StringBuilder(64);
        GetClassName(window, cls, cls.Capacity);
        if (cls.ToString() != "UnrealWindow") return false;
        var title = new StringBuilder(128);
        GetWindowText(window, title, title.Capacity);
        return title.ToString().Trim() is "TFT" or "Teamfight Tactics";
    }
    static void RaiseWithoutFocus(Window w) =>
        SetWindowPos(new WindowInteropHelper(w).Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);

    void Track()
    {
        IntPtr foreground = GetForegroundWindow();
        GetWindowThreadProcessId(foreground, out var current);
        bool changed = foreground != previous || current != previousPid;
        if (changed)
        {
            previous = foreground; previousPid = current;
            gameActive = current != Environment.ProcessId && IsTftWindow(foreground, current);
            if (gameActive)
            {
                if (gamePid != current) { Hide(); gamePid = current; }
                gameWindow = foreground;
                try { using var process = System.Diagnostics.Process.GetProcessById((int)current); started = process.StartTime; }
                catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
                { started = DateTime.MaxValue; }
            }
        }
        bool focused = gameActive || (picker != null && foreground == new WindowInteropHelper(picker).Handle)
            || (selector.IsVisible && foreground == new WindowInteropHelper(selector).Handle)
            || (visible && foreground == new WindowInteropHelper(tips).Handle)
            || (visible && !locked && foreground == new WindowInteropHelper(panel).Handle);
        bool freshPresence=focused || Archive.Current!=null && Environment.TickCount64>=backgroundRead;
        if (freshPresence)
        {
            GetWindowThreadProcessId(gameWindow, out var pid);
            focused = focused && gamePid != 0 && pid == gamePid && GetClientRect(gameWindow, out var r) && r.R > 500 && r.B > 300;
            backgroundRead=Environment.TickCount64+1200;
            presence.Refresh(started);
            lastGame = !presence.Available ? "Không xác minh được trận qua TFT.log." :
                presence.Tockers ? "Thử Thách Của Gà Máy · Alt + Q để bật hoặc tắt bảng." :
                presence.InGame ? "Trong trận. Nhấn Alt + Q để bật hoặc tắt bảng." : "Đang ở ngoài trận. Overlay đã tắt.";
        }
        UpdatePresence(focused, presence.InGame, presence.Match, presence.Tockers);
        if(freshPresence)ReviewLifecycle();
        if (freshPresence && InMatch && presence.UnitUpdates.Count > 0)
        {
            if(active && gameActive && detectedRound!=0 && roundCandidate==0 &&
                Archive.Current is {} live && presence.StarEvents.Count>0 && live.At(detectedRound) is {} roundRow)
                RecordStarEvents(roundRow,presence.StarEvents);
            ObserveUnits(presence.UnitUpdates);
        }
        int desired = !active ? 0 : 1 | (visible ? 2 : 0) | (labelMode ? 4 : 0) | (tockers ? 8 : 0) | (Scouting ? 16 : 0);
        if (desired != keyMode && main != IntPtr.Zero)
        {
            DisableKeys();
            keyMode = desired;
            if (active) EnableKeys();
        }
        if (report != Status && shell.BrowserReady)
        {
            report = Status;
            shell.Post(new { type = "overlayStatus", message = report });
        }
        if (!active)
        {
            if (editing) picker?.Close();
            if (menuOpen) CloseSelector();
            foreach (var w in labels.Append(panel).Append(tips).Append(selector).Append(shopMarks).Append(augmentMarks).Append(inspector).Append(progressMenu)) if (w.IsVisible) w.Hide();
            return;
        }

        if (GetClientRect(gameWindow, out var rect))
        {
            Pt pt = new();
            if (ClientToScreen(gameWindow, ref pt))
            {
                var scale = VisualTreeHelper.GetDpi(shell);
                var width = rect.R / scale.DpiScaleX;
                var resized = Math.Abs(frame.Width - width) > 1 || Math.Abs(frame.Height - rect.B / scale.DpiScaleY) > 1;
                frame = new Rect(pt.X / scale.DpiScaleX, pt.Y / scale.DpiScaleY, width, rect.B / scale.DpiScaleY);
                if (resized) ResetAugmentHud();
                if (resized && visible)
                {
                    labelRegion = default;
                    generation++;
                    shopMarks.Hide();
                    levelScan.Next = roundScan.Next = shopScan.Next = 0;
                    DrawPanel();
                }
                PollLevel(rect.R,rect.B);
            }
        }
        bool openedBoard = false;
        if (visible)
        {
            if (Mouse.LeftButton != MouseButtonState.Pressed || locked)
            {
                panel.Left = frame.X + Math.Clamp(x, 0, Math.Max(0, frame.Width - panel.Width));
                panel.Top = frame.Y + Math.Clamp(y, 0, Math.Max(0, frame.Height - panel.ActualHeight));
            }
            if (!panel.IsVisible) { panel.Show(); openedBoard = true; }
            PositionTips();
            if (!tips.IsVisible) tips.Show();
            if (changed && gameActive) { RaiseWithoutFocus(panel); RaiseWithoutFocus(tips); }
        }
        if (library.Count > 0)
        {
            PositionSelector();
            if (!selector.IsVisible) selector.Show();
            if (openedBoard || (changed && gameActive)) RaiseWithoutFocus(selector);
        }
        if (labelMode) for (int i = 0; i < 3; i++)
        {
            var w = labels[i];
            w.Left = frame.Left + frame.Width * (.5 + (i - 1) * separation) - w.Width / 2;
            if (!w.IsVisible) w.Show();
            if (changed && gameActive) RaiseWithoutFocus(w);
            w.Top = frame.Top + Math.Max(0, frame.Height * anchor - w.ActualHeight);
        }
    }

    static TextBlock ShortText(string text, double size, string color, bool bold = false)
    {
        var title=Txt(text,size,color,bold);
        title.TextWrapping=TextWrapping.NoWrap;
        title.TextTrimming=TextTrimming.CharacterEllipsis;
        return title;
    }
    public void Labels(string? current)
    {
        if (!active) { toast("Vào trận TFT rồi nhấn Alt + A để mở nhãn lõi."); return; }
        if (labelMode) { CloseLabels(); return; }
        if (!visible && current != null) comp = current;
        if (!tockers && AugmentStage is "2-1" or "3-2" or "4-2") round=AugmentStage;
        augmentTracker.Names.CopyTo(options,0);
        labelMode = true; DrawLabels(); Track(); timer.Start();
    }
    void CloseLabels() { labelMode = false; picker?.Close(); Array.Clear(options); foreach (var w in labels) w.Hide(); RefreshSuggestions(); }
    void DrawLabels()
    {
        ResetAugmentHud();
        RefreshSuggestions();
        for (int i = 0; i < 3; i++)
        {
            var w = labels[i];
            Border badge;
            if (options[i] is string id) badge = AugmentCard(id);
            else
            {
                badge = Tile(Center($"Alt + {i + 1}", 12, Muted), Surface, Divider, 6);
                badge.Width = 60;
                badge.Height = AugmentHeight;
            }
            w.Width = badge.Width;
            w.Content = badge;
            Through(w, true);
        }
    }
    static Button ButtonOf(string label, Action fn)
    {
        var btn = new Button { Content = label, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(3) };
        btn.Click += (_, _) => fn(); return btn;
    }
    void Pick(int index)
    {
        picker?.Close();
        var w = Float(340); picker = w; w.ShowActivated = true; w.Focusable = true;
        w.Left = frame.Left + Math.Max(0, frame.Width - w.Width - 10); w.Top = frame.Top + 56;
        var stack = new StackPanel(); w.Content = Panel(stack);
        stack.Children.Add(Txt("Ô " + (index + 1) + (tockers ? "   ·   Gà Máy · Hạng PvP" : "   ·   Chọn vòng và tra lõi"), 15, "#FFCE08", true));
        var input = new TextBox { Padding = new Thickness(7), Margin = new Thickness(2) };
        var list = new ListBox { Height = 220, Margin = new Thickness(2), Background = ColorOf("#222225"), Foreground = Brushes.White };
        var sources = data.GetProperty("augs");
        var desc = Txt("", 12);
        void Fill()
        {
            string query = Norm(input.Text.Trim());
            list.Items.Clear();
            foreach (var a in sources.EnumerateObject().OrderBy(a=>"SABCD–".IndexOf(a.Value.GetProperty("tier").GetString()!,StringComparison.Ordinal)))
            {
                var v = a.Value; var r = v.GetProperty("rounds");
                if (!tockers && query.Length == 0 && r.GetArrayLength() > 0 && !r.EnumerateArray().Any(x => x.GetString() == round)) continue;
                string name = v.GetProperty("n").GetString()!;
                if (!Norm(name + " " + v.GetProperty("en").GetString()).Contains(query)) continue;
                var row = new DockPanel();
                var badge = Tag(v.GetProperty("tier").GetString()!,19);
                badge.Margin = new Thickness(0,0,5,0);
                row.Children.Add(badge);
                row.Children.Add(ShortText(name,13,"#F8F8F8"));
                list.Items.Add(new ListBoxItem { Tag = a.Name, Content = row, Padding = new Thickness(5) });
            }
            if (list.Items.Count > 0) list.SelectedIndex = 0;
            else desc.Text = "Không có kết quả ở vòng này.";
        }
        void Select()
        {
            if (list.SelectedItem is ListBoxItem item) { options[index] = (string)item.Tag; DrawLabels(); w.Close(); }
        }
        var controls = new WrapPanel();
        if (!tockers) foreach (string r in new[] { "2-1", "3-2", "4-2" }) controls.Children.Add(ButtonOf(r, () => { if (r != round) { round = r; Array.Clear(options); DrawLabels(); Fill(); } }));
        controls.Children.Add(ButtonOf("Đóng", w.Close)); stack.Children.Add(controls); stack.Children.Add(input); stack.Children.Add(list);
        stack.Children.Add(ButtonOf("Gán nhãn   ·   Enter", Select)); stack.Children.Add(desc);
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is not ListBoxItem item) return;
            var aug = sources.GetProperty((string)item.Tag);
            var stages = string.Join(", ", aug.GetProperty("rounds").EnumerateArray().Select(r => r.GetString()));
            desc.Text = (tockers || stages.Length == 0 ? "" : stages + "  ·  ") + aug.GetProperty("desc").GetString();
        };
        input.TextChanged += (_, _) => Fill(); list.MouseDoubleClick += (_, _) => Select();
        w.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); if (e.Key == Key.Enter) Select(); if (e.Key == Key.Down && list.SelectedIndex + 1 < list.Items.Count) { list.SelectedIndex++; list.ScrollIntoView(list.SelectedItem); e.Handled = true; } };
        w.Closed += (_, _) => { picker = null; editing = false; previous = IntPtr.Zero; };
        editing = true; Fill(); w.Show(); w.Activate(); input.Focus();
    }
    public void Align()
    {
        if (!active || !labelMode) { toast("Trong trận, nhấn Alt + A rồi Alt + C để căn nhãn."); return; }
        picker?.Close();
        var w = Float(320); picker = w; editing = true;
        w.Closed += (_, _) => { picker = null; editing = false; previous = IntPtr.Zero; }; w.ShowActivated = true; w.Left = frame.X + 35; w.Top = frame.Y + frame.Height * .55;
        var s = new StackPanel(); w.Content = Panel(s); s.Children.Add(Txt("Căn nhãn nâng cấp", 16, "#FFCE08"));
        void SliderFor(string title, double min, double max, double val, Action<double> change)
        {
            s.Children.Add(Txt(title)); var slider = new Slider { Minimum = min, Maximum = max, Value = val };
            slider.ValueChanged += (_, _) => { change(slider.Value); Track(); }; s.Children.Add(slider);
        }
        SliderFor("Chiều cao", .12, .85, anchor, v => anchor = v); SliderFor("Khoảng cách", .18, .32, separation, v => separation = v);
        s.Children.Add(ButtonOf("Lưu vị trí", () => { SavePos(); w.Close(); })); w.Show(); w.Activate();
    }
    public void Reset() { x = y = 10; anchor = DefaultAnchor; separation = DefaultSpacing; SetCalibration(0,0); SavePos(); Track(); }
    public void Hide() { pendingOpen = visible = false; panel.Hide(); tips.Hide(); shopMarks.Hide(); ResetAugmentHud(); inspector.Hide(); CloseProgress(); CloseLabels(); CloseSelector(); }
    public void Test()
    {
        foreach (var supported in new[] { "TFTClient-Win64-Shipping", "TFTClient", "TFT-Win64-Shipping", "League of Legends", "Teamfight Tactics" })
            if (!IsTftProcess(supported)) throw new Exception("Game not recognized: " + supported);
        foreach (var other in new[] { "TFTAcademy", "TftDesk", "LeagueClientUx", "Riot Client", "chrome", "" })
            if (IsTftProcess(other)) throw new Exception("Unexpected game match: " + other);
        var c = data.GetProperty("comps")[0];
        if (library.Count != data.GetProperty("comps").GetArrayLength()) throw new Exception("Incomplete selection");
        var collection = JsonSerializer.SerializeToElement(library.Values);
        var original = library.Values.First();
        Unpin();
        store.Save("panelView", "{\"auto\":true,\"compact\":false}");
        Prepare(collection);
        if (visible || !compact) throw new Exception("Old view preferences bypassed gate");
        var path = Path.Combine(Program.Root, "match-fixture.log");
        const string header = "Log file open, 12/16/26 15:05:40\r\n";
        const string enter = "TFT: [Client] Entering LobbyState[ETFTLobbyState::InGame]\r\n";
        var game = new MatchPresence(path);
        var stamp = new DateTime(2026,12,16,15,05,30);
        void Check(bool expected, bool focused = true)
        {
            game.Refresh(stamp);
            if (game.InGame != expected) throw new Exception("Match marker mismatch");
            UpdatePresence(focused, game.InGame, game.Match, game.Tockers);
        }
        File.WriteAllText(path, header + "TFT: [Client] Entering LobbyState[ETFTLobbyState::Matchmaking]\r\n" + enter[..20]);
        Check(false);
        Toggle();
        if (visible || active) throw new Exception("Lobby overlay");
        File.AppendAllText(path, enter[20..]);
        Check(true);
        if (Ready || visible || menuOpen) throw new Exception("Unpinned default");
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None)) Check(true);
        Check(true);
        if (game.Match != 1) throw new Exception("Temporary log lock restarted match");
        const string audio = "TFT: [Client] TFTAudioEventSubsystem: ";
        const string actor = "Actor[TFTCharacter_42 {DA_Kayn19}]";
        File.AppendAllText(path, audio + "Trigger[Audio.Event.VO.Unit.Spell] " + actor + "\n" +
            audio + "Trigger[Audio.Event.VO.Unit.Purchase] " + actor);
        Check(true);
        if (game.UnitUpdates.Count != 0) throw new Exception("Partial purchase or unrelated spell");
        File.AppendAllText(path, "\r\n");
        Check(true);
        ObserveUnits(game.UnitUpdates);
        if (confirmedStars.GetValueOrDefault("DA_Kayn19") != 1) throw new Exception("Missed purchase");
        File.AppendAllText(path, audio + actor + " and Event[Audio.Event.VO.Unit.StarUp.3Star] was blocked\n" +
            audio + "Trigger[Audio.Event.VO.Unit.StarUp.2Star] " + actor + "\n");
        Check(true);
        ObserveUnits(game.UnitUpdates);
        ObserveUnits(new() { ["DA_Kayn19"] = 1 });
        if (confirmedStars["DA_Kayn19"] != 3) throw new Exception("Star upgrade lost on secondary merge");
        ResetProgress();
        ClearSuggestions();
        DrawSelector();
        Snapshot(selector, "launch.png");
        TestSuggestions();
        ToggleSelector();
        Snapshot(selector, "selector.png");
        PreviewComp(original.GetProperty("comp").GetString()!);
        Snapshot(selector, "preview.png");
        previewFlex=true;
        DrawSelector();
        Snapshot(selector,"flex.png");
        ChooseComp(previewId,3);
        if (!visible || menuOpen || page != 3 || watchList.Count!=0 || suggestions.Length!=0) throw new Exception("Pin from preview");
        progressMenu.Content = Tile(LevelChooser(), "#F2141D22", "#51716A", 9, 8);
        Snapshot(progressMenu, "levels.png");
        ChooseComp(library.Keys.Skip(1).First());
        if (!visible || comp != library.Keys.Skip(1).First()) throw new Exception("Switch comp");
        Unpin();
        if (Ready || visible) throw new Exception("Unpin");
        Pin(original);
        if (!hasRoute || Steps[step][0].GetString() != "2-1") throw new Exception("Missing opening");
        Toggle();
        Check(true);
        if (visible) throw new Exception("Manual hide");
        Explore();
        ObserveOffers(["gnar","annie"]);
        if (!Scouting || !Ready || visible || suggestedBuys.Count==0) throw new Exception("Scouting with a saved pin");
        Snapshot(selector,"scouting-saved.png");
        Toggle();
        if (Scouting || comp!=original.GetProperty("comp").GetString()) throw new Exception("Restore saved team");
        if (!visible || !compact || x != 10 || y != 10 || !reminder) throw new Exception("Initial overlay");
        Check(true, false);
        if (active || !visible) throw new Exception("Switch away");
        Check(true);
        if (!active || !visible) throw new Exception("Switch back");
        page = 0;
        for (int i = 1; i < Boards.GetArrayLength(); i++)
        {
            ChangeLevel(1);
            if (Current.GetProperty("lv").GetInt32() != i + 1) throw new Exception("Level progression");
        }
        ChangeLevel(1);
        if (page != Boards.GetArrayLength() - 1) throw new Exception("Level maximum");
        page = 5;
        ChangeLevel(1);
        if (Steps[step][2].GetInt32() != 7 || Targets().Count < 1) throw new Exception("Stage or targets");
        if (reminder) ToggleTips();
        Snapshot(panel, "compact.png");
        Snapshot(tips, "bulb.png");
        SnapshotGroup("hud.png");
        // Verify real layered HWND styles after Show without covering the game or moving focus.
        var left = SystemParameters.VirtualScreenLeft - 1800;
        panel.Left = tips.Left = left; panel.Top = tips.Top = SystemParameters.VirtualScreenTop;
        selector.Left = left; selector.Top = panel.Top;
        selector.Show();
        selector.UpdateLayout();
        if (!selector.IsVisible || selector.ActualHeight < 30 ||
            (GetWindowLong(new WindowInteropHelper(selector).Handle, -20) & 0x08000020) != 0x08000000)
            throw new Exception("Selector not clickable");
        selector.Hide();
        panel.Show(); tips.Show();
        panel.UpdateLayout(); tips.UpdateLayout();
        if (!panel.IsVisible || panel.ActualHeight < 50 || tips.ActualHeight < 28 ||
            (GetWindowLong(new WindowInteropHelper(panel).Handle, -20) & 0x08000020) != 0x08000020 ||
            (GetWindowLong(new WindowInteropHelper(tips).Handle, -20) & 0x08000020) != 0x08000000)
            throw new Exception("Shown window settings");
        panel.Hide(); tips.Hide();
        page = 0; SetStage(); DrawPanel();
        if (step != 0) throw new Exception("Early game");
        Snapshot(panel, "early.png");
        page = 8; SetStage(); DrawPanel();
        if (Steps[step][2].GetInt32() != 9) throw new Exception("Late game");
        Snapshot(panel, "late.png");
        page = 6; SetStage(); DrawPanel();
        if (!reminder) ToggleTips();
        Snapshot(tips, "tips.png");
        SnapshotGroup("hud-tips.png");
        zoom = true; SelectStep(2);
        Snapshot(tips, "zoom.png");
        ToggleTips();
        if (reminder || step != 2) throw new Exception("Tips");
        Compact();
        if (compact || page != 6) throw new Exception("Expanded panel");
        SnapshotGroup("hud-board.png");
        var bulbStyle = GetWindowLong(new WindowInteropHelper(tips).Handle, -20);
        if ((bulbStyle & 0x08000020) != 0x08000000) throw new Exception("Bulb interactivity");
        options[1] = c.GetProperty("links").EnumerateObject().First().Name;
        DrawLabels(); Through(panel, true);
        var hw = new WindowInteropHelper(panel).Handle;
        if ((GetWindowLong(hw, -20) & 0x08000020) != 0x08000020) throw new Exception("Click through");
        Through(panel, false);
        if ((GetWindowLong(hw, -20) & 0x20) != 0) throw new Exception("Unlock");
        foreach (var window in labels.Append(panel)) Snapshot(window, "overlay" + Array.IndexOf(labels,window) + ".png");
        labelMode = true;
        File.AppendAllText(path, "LogLoad: LoadMap: /Mode_Bootstrap/Bootstrap\r\n" + enter);
        Check(true);
        if (!visible || labelMode || game.Match != 2) throw new Exception("Missed match boundary");
        if (!compact || !visible || !reminder || zoom || step != 0) throw new Exception("Next match reset");
        File.AppendAllText(path, "TFT: [Client] Entering LobbyState[ETFTLobbyState::EndOfGameInterstitial]\r\n");
        Check(false);
        if (visible) throw new Exception("End of game");
        const string loadTrial = "Map: /Game/Maps/Empty, Game: /Mode_Tockers19/Modes/BP_Mode_Tockers_19.BP_Mode_Tockers_19_C\r\n";
        File.AppendAllText(path, "Loading 3d level[Lobby_Tockers] for lobby\r\nTFT: [Client] Entering LobbyState[ETFTLobbyState::SoloMode]\r\n");
        Check(false);
        if (game.Tockers || tockers || active) throw new Exception("Tockers lobby");
        File.AppendAllText(path, loadTrial[..38]);
        Check(false);
        File.AppendAllText(path, loadTrial[38..]);
        Check(false);
        File.AppendAllText(path, enter);
        Check(true);
        if (!tockers || round != "Gà Máy" || !visible || game.TockersMatches != 1) throw new Exception("Trial activation");
        if (!compact || !visible || !reminder || Steps.GetArrayLength() != 3) throw new Exception("Trial overlay");
        Check(true, false);
        Check(true);
        AcceptRound(31);
        if (step != 1) AcceptRound(31);
        if (step != 1 || !reminder) throw new Exception("Trial stage tips");
        Snapshot(tips, "trial-tips.png");
        SnapshotGroup("trial.png");
        options[1] = c.GetProperty("links").EnumerateObject().First().Name;
        labelMode = true;
        DrawLabels();
        Snapshot(labels[1], "trial-aug.png");
        File.AppendAllText(path, "LogLoad: LoadMap: /Mode_Bootstrap/Bootstrap\r\n");
        Check(false);
        if (tockers || visible || labelMode || round != "2-1") throw new Exception("Trial reset");
        File.AppendAllText(path, "Loading 3d level[Lobby_Tockers] for lobby\r\n" + enter);
        Check(true);
        if (game.Tockers || tockers || !visible) throw new Exception("Trial mode leaked");
        File.WriteAllText(path, header + enter);
        Check(true);
        game.Refresh(stamp.AddHours(1));
        if (game.InGame || game.Available) throw new Exception("Stale log");
        File.Delete(path);
        Check(false);
        Prepare(collection);
        if (visible || page != 6) throw new Exception("Persist only level");
        File.WriteAllText(path,header+enter);
        Check(true);
        if (!visible || !Ready || page != 6 || Steps[step][0].GetString() != "2-1") throw new Exception("Restore pin on entry");
        if (!reminder) ToggleTips();
        Snapshot(tips,"open-tips.png");
        SnapshotGroup("opening.png");
        AcceptLevel(4);
        AcceptLevel(0);
        AcceptLevel(4);
        if(page!=6) throw new Exception("Unconfirmed level changed board");
        AcceptLevel(4);
        if(page!=3) throw new Exception("Level 4 sync");
        AcceptLevel(3); AcceptLevel(3);
        if(page!=3) throw new Exception("Spurious downgrade");
        ChangeLevel(1);
        AcceptLevel(4);
        if(page!=4 || previewUntil==0) throw new Exception("Preview lost");
        AcceptLevel(7); AcceptLevel(7);
        if(page!=4) throw new Exception("Unconfirmed jump");
        AcceptLevel(7);
        if(page!=6 || previewUntil!=0) throw new Exception("Level jump sync");
        SnapshotGroup("auto-level.png");
        var (trackedCell, trackedItem) = Current.GetProperty("cells").EnumerateArray()
            .Where(v => v.ValueKind == JsonValueKind.Object)
            .SelectMany(cell => cell.GetProperty("items").EnumerateArray().Select(item => (cell, item.GetString()!)))
            .First(pair => GearOptions(pair.cell, "normal", pair.Item2).Length > 0);
        inspector.Content = InspectorCard(new HoverTarget(trackedCell));
        Snapshot(inspector, "hover-unit.png");
        inspector.Content = InspectorCard(new HoverTarget(trackedCell, trackedItem, 0));
        Snapshot(inspector, "hover-item.png");
        var alternate = Current.GetProperty("swaps").EnumerateArray().First().GetProperty("out").GetString();
        var swapCell = Current.GetProperty("cells").EnumerateArray()
            .First(v => v.ValueKind == JsonValueKind.Object && v.GetProperty("u").GetString() == alternate);
        inspector.Content = InspectorCard(new HoverTarget(swapCell));
        Snapshot(inspector, "hover-swap.png");
        int required = RequiredStars(trackedCell);
        confirmedStars[UnitId(trackedCell)] = required - 1;
        if (CompletedUnit(trackedCell)) throw new Exception("Early completion");
        confirmedStars[UnitId(trackedCell)] = required;
        if (!CompletedUnit(trackedCell)) throw new Exception("Completion at required stars");
        var gear = trackedCell.GetProperty("items").EnumerateArray().Select(g => g.GetString()!).ToList();
        var key = ItemSlot(trackedCell, trackedItem, gear.IndexOf(trackedItem));
        confirmedItems[key] = GearOptions(trackedCell, "normal", trackedItem)[0].GetProperty("id").GetString()!;
        DrawPanel();
        SnapshotGroup("hud-progress.png");
        ResetProgress();
        TestAugmentBadges("pinned");
        var augPreview = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var id in new [] { "DA_EpicRolldown", "DA_Glitterbomb19_RerollExe", "DA_SilverDestiny" })
        {
            var badge = AugmentCard(id);
            var row = (StackPanel)badge.Child;
            if (badge.Height != 30 || badge.Width > 80 || row.Children.Count is < 1 or > 3 ||
                row.Children.Cast<UIElement>().Skip(1).Any(child => child is not Image))
                throw new Exception("Augment badge must contain only tier and portraits");
            if (row.Children.Count < 2)
                throw new Exception("Unexpected augment portrait count");
            badge.Margin = new Thickness(5, 0, 5, 0);
            augPreview.Children.Add(badge);
        }
        augPreview.Measure(new Size(double.PositiveInfinity, AugmentHeight));
        augmentMarks.Width = augPreview.DesiredSize.Width;
        augmentMarks.Content = augPreview;
        Snapshot(augmentMarks, "hud-augments.png");
        if (ArtifactStrip(Current.GetProperty("cells").EnumerateArray().Where(v => v.ValueKind == JsonValueKind.Object).ToArray()) == null)
            throw new Exception("Missing board artifact suggestions");
        var expectedStage = step;
        // A level-seven route can already be at 5-1. Test against its final checkpoint.
        int finalRound = RoundCode(Steps[Steps.GetArrayLength()-1][0].GetString()!);
        ToggleTips();
        AcceptRound(finalRound);
        if (step != expectedStage) throw new Exception("Round accepted on one scan");
        AcceptRound(finalRound);
        if (step != Steps.GetArrayLength()-1 || step <= expectedStage || !reminder) throw new Exception("Round did not advance automatic tips");
        ChooseComp(library.Keys.Skip(1).First());
        if(page!=6) throw new Exception("Sync on switch");
        UpdatePresence(false,false,game.Match,false);
        UpdatePresence(true,true,game.Match+1,true);
        AcceptLevel(2); AcceptLevel(2);
        if(page!=1 || !tockers) throw new Exception("Trial reset sync");
        AcceptRound(24); AcceptRound(24);
        if (carouselOpen) throw new Exception("Unexpected PvE carousel");
        AcceptRound(41); AcceptRound(41); AcceptRound(41);
        if (step != 0) throw new Exception("Trial level should take precedence over a round-like number");
        AcceptLevel(6); AcceptLevel(6); AcceptLevel(6);
        if (step != 1 || page != 5) throw new Exception("Trial level transition");
        AcceptRound(21); AcceptRound(21);
        if (detectedRound != 41) throw new Exception("Transient round regression");
        AcceptRound(21); AcceptRound(21); AcceptRound(21);
        if (detectedRound != 21) throw new Exception("Round could not recover");
        ObserveRoundHud([[new("2-5", new Rect(683, 8, 36, 18)), new("3-1", new Rect(930, 8, 36, 18))]],1920,1080);
        if (roundReads != 0) throw new Exception("Ambiguous round");

        var malz = library.FirstOrDefault(entry => entry.Value.GetProperty("name").GetString()=="Phi Thường Malzahar");
        if (malz.Key!=null)
        {
            UpdatePresence(false,false,game.Match+1,false);
            UpdatePresence(true,true,game.Match+2,false);
            ChooseComp(malz.Key);
            AcceptRound(26); AcceptRound(26);
            AcceptLevel(6); AcceptLevel(6);
            Snapshot(tips,"malzahar.png");
            if (tips.Width>320 || ((FrameworkElement)tips.Content).ActualHeight>240)
                throw new Exception("Compact advice footprint");
            const string rod="DA_Component_NeedlesslyLargeRod", glove="DA_Component_SparringGloves";
            const string gauntlet="DA_JeweledGauntlet";
            ObserveUnits(new() { ["DA_Malzahar19"]=2 });
            var recipe=new ItemVision.Reading([rod,glove],[]);
            ObserveEquipment(recipe);
            if (rack.Length!=0 || InRack([rod],rod,rod) || !InRack([rod,rod],rod,rod))
                throw new Exception("Unstable rack or repeated component count");
            ObserveEquipment(recipe);
            var craft=LiveGear();
            if (craft[2].GetString()!=gauntlet || craft[3].GetString()!="DA_Malzahar19" ||
                !craft[4].GetProperty("brief").GetString()!.Contains("Ghép ngay"))
                throw new Exception("Craftable carry gear missed: "+craft);
            Snapshot(tips,"live-craft.png");
            var loose=new ItemVision.Reading([gauntlet],[]);
            ObserveEquipment(loose); ObserveEquipment(loose);
            if (!LiveGear()[4].GetProperty("available").GetBoolean())
                throw new Exception("Suggested crafting an available item");
            var equipped=new ItemVision.Reading([rod],[new ItemVision.Bar(550,530,[gauntlet])]);
            ObserveEquipment(equipped); ObserveEquipment(equipped);
            if (observedGear.Count>0)throw new Exception("Unassigned item was attributed to a champion");
            field.Assign(field.Visible.Single(),"DA_Malzahar19");
            RefreshProgress();
            var nextGear=LiveGear();
            if (nextGear.ValueKind==JsonValueKind.Array&&nextGear[2].GetString()==gauntlet || confirmedItems.Count!=0)
                throw new Exception("Repeated equipped item or invented recipient");
            Snapshot(tips,"live-next.png");
            TestFieldGear();
            ResetProgress();
            DrawPanel();
            zoom=true; DrawTips();
            Snapshot(tips,"malzahar-full.png");
        }
        var aphelios = library.FirstOrDefault(entry => entry.Value.GetProperty("name").GetString() == "Heartsteel Aphelios");
        if (aphelios.Key != null)
        {
            UpdatePresence(false, false, game.Match+1, false);
            UpdatePresence(true, true, game.Match+2, false);
            ChooseComp(aphelios.Key);
            AcceptRound(21); AcceptRound(21);
            AcceptLevel(4); AcceptLevel(4);
            Snapshot(tips, "aphelios-4.png");
            bool beforeCarousel = reminder;
            int beforePage = page;
            AcceptRound(24);
            if (carouselOpen) throw new Exception("Unconfirmed carousel");
            AcceptRound(24);
            if (!carouselOpen || fullItems || CarouselOptions().Items.Length != 2)
                throw new Exception("Missing carousel suggestions");
            Snapshot(tips, "carousel.png");
            heldPart = "DA_Component_BFSword";
            DrawTips();
            var optionsWithSword = CarouselOptions();
            if (!optionsWithSword.Items.Any(p => p.Result == "DA_InfinityEdge" && p.Take == "DA_Component_SparringGloves") ||
                optionsWithSword.Items.Any(p => p.Partner != heldPart)) throw new Exception("Incompatible carousel recipe");
            Snapshot(tips, "carousel-sword.png");
            var suggestion = optionsWithSword.Items[0];
            confirmedItems[(suggestion.Owner, suggestion.Result, 0)] = suggestion.Result;
            var priorityUnit = optionsWithSword.Champions.First();
            confirmedStars[UnitId(priorityUnit)] = RequiredStars(priorityUnit);
            RefreshProgress();
            var remaining = CarouselOptions();
            if (remaining.Items.Any(p => p.Result == suggestion.Result && p.Owner == suggestion.Owner) ||
                remaining.Champions.Any(c => UnitId(c) == UnitId(priorityUnit)))
                throw new Exception("Carousel ignored progress");
            ResetProgress();
            AcceptRound(25); AcceptRound(25);
            if (carouselOpen || reminder != beforeCarousel || page != beforePage) throw new Exception("Carousel did not restore guide");
            ToggleCarousel();
            if (!carouselOpen || heldPart != "") throw new Exception("Manual carousel");
            ToggleCarousel();
            AcceptRound(42); AcceptRound(42); AcceptRound(42);
            if (page != 3 || tipLayout.Board.GetProperty("lv").GetInt32() != 4 || tipLayout.Live != 1)
                throw new Exception("Checkpoint overrode current board");
            Snapshot(tips, "aphelios.png");
            var ezreal = Current.GetProperty("cells").EnumerateArray()
                .FirstOrDefault(s => s.ValueKind == JsonValueKind.Object && UnitId(s) == "DA_Ezreal19");
            if (ezreal.ValueKind == JsonValueKind.Object)
            {
                inspector.Content = InspectorCard(new HoverTarget(ezreal));
                Snapshot(inspector, "ezreal.png");
                inspector.Content = InspectorCard(new HoverTarget(ezreal, "DA_InfinityEdge", 0));
                Snapshot(inspector, "recipe.png");
                inspector.Content = InspectorCard(new HoverTarget(ezreal, "DA_Deathblade"));
                Snapshot(inspector, "recipe-double.png");
                var sword = data.GetProperty("items").GetProperty("DA_Deathblade");
                if (Recipe(sword) is not ["DA_Component_BFSword", "DA_Component_BFSword"] ||
                    RecipeLine(data.GetProperty("items").GetProperty("DA_Component_BFSword")) != null)
                    throw new Exception("Component multiplicity or standalone item");
                var kayn = Current.GetProperty("cells").EnumerateArray()
                    .FirstOrDefault(s => s.ValueKind == JsonValueKind.Object && UnitId(s) == "DA_Kayn19");
                if (kayn.ValueKind == JsonValueKind.Object)
                {
                    inspector.Content = InspectorCard(new HoverTarget(kayn));
                    Snapshot(inspector, "kayn.png");
                }
            }
            AcceptLevel(8); AcceptLevel(8); AcceptLevel(8);
            Snapshot(tips, "aphelios-8.png");
            SnapshotGroup("aphelios-overlay.png");
            AcceptRound(54); AcceptRound(54); AcceptRound(54);
            if (!carouselOpen || !fullItems || CarouselOptions().Items.Any(p => p.Take != p.Result))
                throw new Exception("Late carousel mode");
            Snapshot(tips, "carousel-late.png");
        }
        Unpin();
        Prepare(collection);
        Check(true);
        if (visible || Ready || menuOpen) throw new Exception("Unpin persistence");
        ToggleSelector();
        if (!menuOpen) throw new Exception("Missing selector");
        File.Delete(path);
        Check(false);
        if (menuOpen || active) throw new Exception("Selector did not close");
        if (Environment.GetEnvironmentVariable("NHIPCO_TEST_LOG") is string sample)
        {
            var replay = new MatchPresence(sample);
            replay.Refresh(DateTime.UnixEpoch);
            File.WriteAllText(Path.Combine(Program.Root, "replay.txt"), $"Matches {replay.Match}, Tockers {replay.TockersMatches}, in game {replay.InGame}");
            if (!replay.Available) throw new Exception("Replay unavailable");
        }
    }

    void SnapshotGroup(string name)
    {
        var board = (FrameworkElement)panel.Content;
        var bulb = (FrameworkElement)tips.Content;
        var actions = (FrameworkElement)selector.Content;
        board.Measure(new Size(panel.Width, double.PositiveInfinity));
        board.Arrange(new Rect(0, 0, panel.Width, board.DesiredSize.Height));
        actions.Measure(new Size(selector.Width, double.PositiveInfinity));
        actions.Arrange(new Rect(0, 0, selector.Width, actions.DesiredSize.Height));
        var height = (int)Math.Ceiling(Math.Max(board.ActualHeight, bulb.ActualHeight));
        var composite = new DrawingVisual();
        using (var dc = composite.RenderOpen())
        {
            dc.DrawRectangle(new VisualBrush(board), null, new Rect(0,0,board.ActualWidth,board.ActualHeight));
            if (visible && !menuOpen)
                dc.DrawRectangle(new VisualBrush(actions), null, new Rect(panel.Width - selector.Width - 7,5,actions.ActualWidth,actions.ActualHeight));
            dc.DrawRectangle(new VisualBrush(bulb), null, new Rect(panel.Width + 5,0,bulb.ActualWidth,bulb.ActualHeight));
        }
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(panel.Width + 5 + tips.Width), height, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(composite);
        WriteSnapshot(name, bmp);
    }
    static void Snapshot(Window window,string name)
    {
        var root=(FrameworkElement)window.Content;
        root.UpdateLayout();
        root.Measure(new Size(window.Width, double.PositiveInfinity));
        root.Arrange(new Rect(0,0,window.Width,root.DesiredSize.Height));
        root.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)Math.Ceiling(window.Width),(int)Math.Ceiling(root.ActualHeight),96,96,PixelFormats.Pbgra32);
        bmp.Render(root);
        WriteSnapshot(name, bmp);
    }
    static void WriteSnapshot(string name, RenderTargetBitmap bmp)
    {
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var file=File.Create(Path.Combine(Program.Root,name));
        encoder.Save(file);
    }
    public void Dispose() { generation++; timer.Stop(); shopTimer.Stop(); hoverTimer.Stop(); DisableKeys(); picker?.Close(); foreach (var w in labels) w.Close(); progressMenu.Close(); augmentMarks.Close(); shopMarks.Close(); inspector.Close(); selector.Close(); tips.Close(); panel.Close(); }
}

