using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using J = System.Text.Json.JsonElement;
using Shape = System.Windows.Shapes.Path;

namespace TftDesk;

sealed partial class OverlayManager
{
    const string Gold = "#81EDC8", Ink = "#122019", Secondary = "#BACBCB";
    const int RosterWidth = 45, BoardCellWidth = 58;
    const double ActionsWidth = 263;
    static readonly string[] Rims = ["#8093AC", "#B3B4BE", "#20C978", "#159DFF", "#B369FD", "#FAC514", "#FF8764"];
    static Border Tile(UIElement child, string fill, string edge, double radius = 8, double pad = 0) => new()
    {
        Background = ColorOf(fill), BorderBrush = ColorOf(edge), BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(radius), Padding = new Thickness(pad), Child = child,
        SnapsToDevicePixels = true
    };
    static Border Control(UIElement face, string title, Action command, bool selected = false)
    {
        string bg = selected ? Gold : "#272940";
        var btn = Tile(face, bg, selected ? Gold : "#545471", 6, 4);
        btn.Cursor = Cursors.Hand;
        btn.ToolTip = title;
        btn.MouseEnter += (_, _) => btn.Background = ColorOf(selected ? "#B0F9DC" : "#364950");
        btn.MouseLeave += (_, _) => btn.Background = ColorOf(bg);
        btn.MouseLeftButtonDown += (_, e) => { e.Handled = true; command(); };
        return btn;
    }
    static TextBlock Center(string s, double size, string color)
    {
        var t = ShortText(s, size, color, true);
        t.TextAlignment = TextAlignment.Center;
        t.VerticalAlignment = VerticalAlignment.Center;
        return t;
    }
    static Border ButtonText(string text, string tooltip, Action action, bool selected = false) =>
        Control(Center(text, 12, selected ? Ink : "#F1F1F3"), tooltip, action, selected);

    HashSet<string> Targets()
    {
        if (pinned.TryGetProperty("targets", out var targets))
            return targets.EnumerateArray().Select(t => t.GetString()!).ToHashSet();
        // Older pins lack targets. Preserve the intent of reroll builds at early levels.
        if (Current.GetProperty("source").GetString() == "Bản nháp") return [];
        var c = data.GetProperty("comps").EnumerateArray().FirstOrDefault(c => c.GetProperty("id").GetString() == comp);
        return c.ValueKind == JsonValueKind.Object && c.GetProperty("style").GetString()!.StartsWith("lvl")
            ? c.GetProperty("stars").EnumerateArray().Select(t => t.GetString()!).ToHashSet() : [];
    }

    static Shape Star() => new()
    {
        Data = Geometry.Parse("M7,0 L9.1,4.55 14,5.25 10.4,8.7 11.3,13.7 7,11.25 2.7,13.7 3.6,8.7 0,5.25 4.9,4.55 Z"),
        Fill = ColorOf(Ink), Margin = new Thickness(1, 0, 1, 0),
        Width = 11, Height = 11, Stretch = Stretch.Uniform
    };

    static Geometry Hex(double width, double height)
    {
        var shape = new StreamGeometry();
        using (var pen = shape.Open())
        {
            pen.BeginFigure(new Point(width / 2, 0), true, true);
            pen.PolyLineTo([new(width, height * .245), new(width, height * .755),
                new(width / 2, height), new(0, height * .755), new(0, height * .245)], true, false);
        }
        shape.Freeze();
        return shape;
    }

    FrameworkElement Portrait(J cell, HashSet<string> targets, bool board = false)
    {
        string uid = cell.GetProperty("u").GetString()!;
        var unit = data.GetProperty("units").GetProperty(uid);
        string rim = Rims[Math.Clamp(unit.GetProperty("cost").GetInt32(), 0, Rims.Length - 1)];
        bool triple = cell.GetProperty("stars").GetInt32() >= 3 || targets.Contains(uid);
        int size = board ? 39 : 34;
        int itemSize = board ? 14 : 12;
        var area = new Grid { Width = board ? BoardCellWidth : RosterWidth, Height = size + 17, Tag = new HoverTarget(cell) };
        // Clip the photo independently so each cost border has a crisp, consistent width.
        var avatar = Icon(uid, size);
        avatar.Height = size + 5;
        var frame = new Grid { Width = size + 5, Height = size + 10,
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0) };
        frame.Children.Add(new Shape { Data = Hex(size + 5, size + 10), Fill = ColorOf(rim) });
        avatar.Clip = Hex(size, size + 5);
        frame.Children.Add(avatar);
        bool completeUnit = CompletedUnit(cell);
        if (completeUnit) frame.Opacity = .24;
        area.Children.Add(frame);
        if (triple)
        {
            var stars = new StackPanel { Orientation = Orientation.Horizontal };
            for (int k = 0; k < 3; k++) stars.Children.Add(Star());
            var badge = Tile(stars, Gold, Gold, 4, 1);
            badge.RenderTransformOrigin = new Point(.5,.5);
            badge.RenderTransform = new SkewTransform(-9, 0);
            badge.VerticalAlignment = VerticalAlignment.Top;
            badge.HorizontalAlignment = HorizontalAlignment.Center;
            if (completeUnit) badge.Opacity = .28;
            area.Children.Add(badge);
        }
        var gear = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom };
        int itemSlot = 0;
        foreach (var item in cell.GetProperty("items").EnumerateArray().Take(3))
        {
            var id = item.GetString()!;
            var complete = confirmedItems.TryGetValue(ItemSlot(cell, id, itemSlot), out var actual);
            var im = Icon(actual ?? id, itemSize);
            im.Clip = new RectangleGeometry(new Rect(0, 0, itemSize, itemSize), 3, 3);
            var slot = Tile(im, Ink, "#6B897E", 4);
            slot.Tag = new HoverTarget(cell, id, itemSlot++);
            slot.Opacity = complete ? .28 : 1;
            gear.Children.Add(slot);
        }
        area.Children.Add(gear);
        return area;
    }

    void DrawPanel()
    {
        var cells = Current.GetProperty("cells");
        var units = cells.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.Object)
            .OrderByDescending(c => c.GetProperty("items").GetArrayLength()).ToArray();
        var desiredWidth = compact ? Math.Max(444, units.Length * RosterWidth + 14) : 470;
        panel.Width = Math.Min(desiredWidth, Math.Max(360, frame.Width - 18));
        int capacity = Math.Max(1, (int)(panel.Width - 18) / RosterWidth);
        int rows = Math.Max(1, (units.Length + capacity - 1) / capacity);
        int columns = Math.Max(1, (units.Length + rows - 1) / rows);
        var col = new StackPanel { UseLayoutRounding = true };
        var row = new DockPanel { MinHeight = 34, Margin = new Thickness(2, 0, ActionsWidth, 4) };
        if (Current.GetProperty("source").GetString()!="Bản nháp" && library.ContainsKey(comp))
        {
            var tier=data.GetProperty("comps").EnumerateArray().First(c=>c.GetProperty("id").GetString()==comp).GetProperty("tier").GetString()!;
            var rank=Tag(tier,22);
            rank.Margin=new Thickness(0,0,5,0);
            row.Children.Add(rank);
        }
        var title = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        title.Children.Add(Txt(pinned.GetProperty("name").GetString()!, 14, "#F0F9F6", true));
        if (Multiple) title.Children.Add(ShortText(LevelState, 11, Secondary));
        row.Children.Add(title);
        col.Children.Add(row);
        var targets = Targets();
        foreach (var group in compact ? units.Chunk(columns) : [])
        {
            var rowCards = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            foreach (var unit in group) rowCards.Children.Add(Portrait(unit, targets));
            col.Children.Add(rowCards);
        }
        if (!locked)
        {
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            buttons.Children.Add(ButtonText("‹", "Cấp trước", () => ChangeLevel(-1)));
            buttons.Children.Add(ButtonText("Theo dõi cấp", "Alt + T bật hoặc tắt theo dõi cấp", ToggleTracking, automatic));
            buttons.Children.Add(ButtonText("›", "Cấp sau", () => ChangeLevel(1)));
            col.Children.Add(buttons);
        }
        if (!compact)
        {
            var position = new StackPanel();
            var traits = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(1, 0, 1, 5) };
            var unitsData = data.GetProperty("units");
            var traitsData = data.GetProperty("traits");
            var itemData = data.GetProperty("items");
            var contributions = new Dictionary<(string Unit, string Trait), int>();
            foreach (var cell in units)
            {
                string unit = cell.GetProperty("u").GetString()!;
                var unitTraits = unitsData.GetProperty(unit).GetProperty("traits").EnumerateArray()
                    .Select(t => t.GetString()!);
                var emblemTraits = cell.GetProperty("items").EnumerateArray()
                    .Select(item => itemData.TryGetProperty(item.GetString()!, out var entry)
                        && entry.TryGetProperty("trait", out var traitId) ? traitId.GetString() : null)
                    .OfType<string>();
                foreach (var id in unitTraits.Concat(emblemTraits).Distinct())
                {
                    var trait = traitsData.GetProperty(id);
                    bool stars = trait.TryGetProperty("count", out var kind) && kind.GetString() == "stars";
                    int value = stars ? cell.GetProperty("stars").GetInt32() : 1;
                    var key = (unit, id);
                    contributions[key] = Math.Max(value, contributions.GetValueOrDefault(key));
                }
            }
            foreach (var (id, count) in contributions.GroupBy(pair => pair.Key.Trait)
                .Select(group => (group.Key, group.Sum(pair => pair.Value))).OrderByDescending(entry => entry.Item2))
            {
                var trait = traitsData.GetProperty(id);
                var steps = trait.GetProperty("steps").EnumerateArray().Select(v => v.GetInt32()).ToArray();
                if (!steps.Any(step => step <= count)) continue;
                bool hasStars = trait.TryGetProperty("count", out var kind) && kind.GetString() == "stars";
                var chip = new StackPanel { Orientation = Orientation.Horizontal };
                chip.Children.Add(Icon(id, 14));
                chip.Children.Add(Center(count + (hasStars ? "★" : ""), 11, "#B5EFDA"));
                var badge = Tile(chip, "#203833", "#36564D", 4, 2);
                badge.Margin = new Thickness(2);
                string name = trait.GetProperty("n").GetString()!;
                string? reward = null;
                if (trait.TryGetProperty("rewards", out var rewards))
                    foreach (var step in steps.Where(step => step <= count))
                        if (rewards.TryGetProperty(step.ToString(), out var value)) reward = value.GetString();
                badge.ToolTip = reward is null ? name : name + " · " + reward;
                traits.Children.Add(badge);
            }
            if (traits.Children.Count > 0) position.Children.Add(traits);
            var board = new Canvas { Height = 204, Width = BoardCellWidth * 7.5 };
            for (int i = 0; i < 28; i++)
            {
                var s = cells[i];
                bool occupied = s.ValueKind == JsonValueKind.Object;
                UIElement child = occupied ? Portrait(s, targets, true) :
                    new Shape { Data = Hex(44, 49), Stroke = ColorOf("#6C8186"), StrokeThickness = .8, Fill = ColorOf("#61233038") };
                Canvas.SetLeft(child, i % 7 * BoardCellWidth + i / 7 % 2 * BoardCellWidth / 2.0 + (occupied ? 0 : 7));
                Canvas.SetTop(child, i / 7 * 49 + (occupied ? 0 : 4));
                board.Children.Add(child);
            }
            if (Current.TryGetProperty("objects", out var objects) && objects.ValueKind == JsonValueKind.Array)
            {
                foreach (var obj in objects.EnumerateArray())
                {
                    int index = obj.GetProperty("index").GetInt32();
                    if (index < 0 || index >= 28) continue;
                    string? type = obj.GetProperty("type").GetString();
                    var (icon, label, color) = type switch
                    {
                        "instrument" => ("DA_OceanSong19", "Vị trí gợi ý · Nhạc cụ Beach Pop", "#79F1C5"),
                        "spotlight" => ("DA_Manager19", "Vị trí gợi ý · Ô hào quang Quản Lý", "#FFCF7A"),
                        "clone" => ("DA_Rakan19", "Vị trí gợi ý · Phân thân Rakan", "#CBB4FF"),
                        _ => ("", "", "")
                    };
                    if (icon.Length == 0) continue;
                    bool spotlight = type == "spotlight";
                    var marker = Tile(Icon(icon, spotlight ? 14 : 23), "#263447", color, 9, 3);
                    marker.ToolTip = label;
                    Canvas.SetLeft(marker, index % 7 * BoardCellWidth + index / 7 % 2 * BoardCellWidth / 2.0 + (spotlight ? 36 : 14));
                    Canvas.SetTop(marker, index / 7 * 49 + (spotlight ? 1 : 13));
                    board.Children.Add(marker);
                }
            }
            position.Children.Add(new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = board });
            var artifacts = ArtifactStrip(units);
            if (artifacts != null) position.Children.Add(artifacts);
            var mat = Tile(position, "#72132027", "#546A70", 8, 4);
            mat.Margin = new Thickness(0, 6, 0, 0);
            col.Children.Add(mat);
        }
        inspected = null;
        panel.Content = Tile(col, "#E1181A29", "#636281", 9, 7);
        if (visible && !menuOpen) DrawSelector();
        DrawTips();
    }

    void SelectStep(int index)
    {
        step = index;
        reminder = true;
        DrawTips();
    }
    void ToggleTips()
    {
        reminder = !reminder;
        DrawTips();
        if (reminder && pinned.GetProperty("notes").GetString() is string text && text.Length > 0)
            shell.Post(new { type = "voice", message = text });
    }
    void PositionTips()
    {
        double rightOfRound = frame.Left + frame.Width * (roundHudRight > 0 ? roundHudRight : .855) + 6;
        var anchor = reminder ? rightOfRound + 30 - tips.Width : rightOfRound;
        tips.Left = Math.Clamp(anchor, frame.Left + 6, Math.Max(frame.Left + 6, frame.Right - tips.Width - 8));
        tips.Top = frame.Top + (reminder ? 52 : 8);
        if (reminder && tips.Left < panel.Left + panel.Width && tips.Left + tips.Width > panel.Left &&
            tips.Top < panel.Top + panel.ActualHeight && tips.Top + tips.ActualHeight > panel.Top)
            tips.Top = Math.Min(frame.Bottom - tips.ActualHeight - 6, panel.Top + panel.ActualHeight + 7);
    }

    (J Pin, int Step, bool Open, bool Large, bool Trial, double Width) tipLayout;
    void DrawTips()
    {
        double width = reminder ? Math.Min(frame.Width - 16, zoom ? 414 : 344) : 30;
        var layout = (pinned, step, reminder, zoom, tockers, width);
        if (tipLayout.Equals(layout)) { PositionTips(); return; }
        tipLayout = layout;
        var hwnd = new WindowInteropHelper(tips).EnsureHandle();
        SetWindowLong(hwnd, -20, (GetWindowLong(hwnd, -20) | 0x08000000) & ~0x20);
        var bulb = new Shape
        {
            Data = Geometry.Parse("M9,18 C9,14 5,14 5,9 A7,7 0 1 1 19,9 C19,14 15,14 15,18 Z M9,21 L15,21 M11,24 L13,24 M12,17 L12,12 M10,10 L12,12 14,10"),
            Stroke = ColorOf(Gold), StrokeThickness = 1.8, StrokeLineJoin = PenLineJoin.Round,
            Width = 16, Height = 18, Stretch = Stretch.Uniform
        };
        var lamp = Control(bulb, "Gợi ý · Alt + R", ToggleTips);
        lamp.Width = lamp.Height = 30;
        tips.Width = width;
        if (!reminder)
        {
            tips.Content = lamp;
            PositionTips();
            return;
        }

        var current = Steps[step];
        var stack = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
        var close = ButtonText("×", "Thu gợi ý · Alt + R", ToggleTips);
        close.Width = 26;
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        var resize = ButtonText(zoom ? "A−" : "A+", "Đổi cỡ chữ", () => { zoom = !zoom; DrawTips(); });
        resize.Width = 42;
        resize.Margin = new Thickness(4, 0, 4, 0);
        DockPanel.SetDock(resize, Dock.Right);
        header.Children.Add(resize);
        var phase = Txt(current[0].GetString()!, 12, Gold, true);
        phase.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(phase);
        stack.Children.Add(header);

        var content = new StackPanel { Margin = new Thickness(2, 1, 2, 4) };
        if (current.GetArrayLength() > 3)
            content.Children.Add(Txt(current[3].GetString()!, zoom ? 17 : 14, "#F1FAF7", true));
        if (current.GetArrayLength() > 5)
        {
            foreach (var hint in current[5].EnumerateArray())
            {
                var row = new DockPanel { Margin = new Thickness(0, 3, 0, 0) };
                var label = Txt(hint[0].GetString()!, 11, Gold, true);
                label.Width = 40;
                row.Children.Add(label);
                row.Children.Add(Txt(hint[1].GetString()!, zoom ? 15 : 12));
                content.Children.Add(row);
            }
        }
        else content.Children.Add(Txt(current[1].GetString()!, zoom ? 16 : 13));
        if (pinned.GetProperty("notes").GetString() is { Length: > 0 } notes && notes != current[1].GetString())
            content.Children.Add(Txt(notes, 11, Secondary));
        stack.Children.Add(new ScrollViewer { Content = content, MaxHeight = 174, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        if (Steps.GetArrayLength() > 1)
        {
            var footer = new DockPanel { Margin = new Thickness(2, 6, 2, 0) };
            var previous = ButtonText("‹", "Mốc trước", () => SelectStep(Math.Max(0, step - 1)));
            var next = ButtonText("›", "Mốc sau · Alt + E", () => SelectStep(Math.Min(Steps.GetArrayLength() - 1, step + 1)));
            previous.Width = next.Width = 26;
            previous.IsEnabled = step > 0;
            next.IsEnabled = step + 1 < Steps.GetArrayLength();
            if (!previous.IsEnabled) previous.Opacity = .35;
            if (!next.IsEnabled) next.Opacity = .35;
            DockPanel.SetDock(next, Dock.Right);
            footer.Children.Add(previous);
            footer.Children.Add(next);
            footer.Children.Add(Center($"{step + 1} / {Steps.GetArrayLength()}", 11, Secondary));
            stack.Children.Add(footer);
        }
        var card = Tile(stack, "#EF1C1D34", "#6E678E", 9, 8);
        tips.Content = card;
        FadeIn(card);
        PositionTips();
    }

    static void FadeIn(UIElement face)
    {
        face.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(.76, 1,
            new Duration(TimeSpan.FromMilliseconds(115))));
    }
}
