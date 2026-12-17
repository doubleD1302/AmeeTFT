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
    const double ActionsWidth = 207;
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
        int size = board ? 39 : 32;
        int itemSize = board ? 14 : 12;
        var area = new Grid { Width = board ? BoardCellWidth : RosterWidth, Height = size + 17, Tag = new HoverTarget(cell) };
        void Correct(object sender, MouseButtonEventArgs e)
        {
            if (locked || sender is not FrameworkElement { Tag: HoverTarget target }) return;
            e.Handled = true;
            EditProgress(target);
        }
        area.MouseRightButtonUp += Correct;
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
        int acquired = confirmedStars.GetValueOrDefault(uid);
        if (triple || acquired > 0)
        {
            var stars = new StackPanel { Orientation = Orientation.Horizontal };
            for (int k = 0; k < (triple ? 3 : acquired); k++)
            {
                var star = Star();
                star.Fill = ColorOf(k < acquired ? Amber : Gold);
                star.Opacity = k < acquired ? 1 : .55;
                stars.Children.Add(star);
            }
            var badge = Tile(stars, Ink, Ink, 4, 1);
            badge.RenderTransformOrigin = new Point(.5,.5);
            badge.RenderTransform = new SkewTransform(-9, 0);
            badge.VerticalAlignment = VerticalAlignment.Top;
            badge.HorizontalAlignment = HorizontalAlignment.Center;
            area.Children.Add(badge);
        }
        var gear = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom };
        int itemSlot = 0;
        foreach (var item in cell.GetProperty("items").EnumerateArray().Take(3))
        {
            var id = item.GetString()!;
            var key = ItemSlot(cell, id, itemSlot);
            var complete = confirmedItems.TryGetValue(key, out var actual);
            var im = Icon(actual ?? readGear.GetValueOrDefault(key) ?? id, itemSize);
            im.Clip = new RectangleGeometry(new Rect(0, 0, itemSize, itemSize), 3, 3);
            var slot = Tile(im, Ink, "#6B897E", 4);
            slot.Tag = new HoverTarget(cell, id, itemSlot++);
            slot.MouseRightButtonUp += Correct;
            slot.Opacity = complete ? .28 : observedGear.Contains(key) ? .45 : 1;
            gear.Children.Add(slot);
        }
        area.Children.Add(gear);
        return area;
    }

    void DrawPanel()
    {
        var cells = Current.GetProperty("cells");
        readGear = MatchGear(cells.EnumerateArray());
        observedGear = readGear.Keys.ToHashSet();
        var units = cells.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.Object)
            .OrderByDescending(c => c.GetProperty("items").GetArrayLength()).ToArray();
        var desiredWidth = compact ? Math.Max(366, units.Length * RosterWidth + 12) : 460;
        panel.Width = Math.Min(desiredWidth, Math.Max(360, frame.Width - 18));
        int capacity = Math.Max(1, (int)(panel.Width - 12) / RosterWidth);
        int rows = Math.Max(1, (units.Length + capacity - 1) / capacity);
        int columns = Math.Max(1, (units.Length + rows - 1) / rows);
        var col = new StackPanel { UseLayoutRounding = true };
        var row = new DockPanel { MinHeight = 34, Margin = new Thickness(7, 3, ActionsWidth + 10, 3) };
        if (Current.GetProperty("source").GetString()!="Bản nháp" && library.ContainsKey(comp))
        {
            var tier=data.GetProperty("comps").EnumerateArray().First(c=>c.GetProperty("id").GetString()==comp).GetProperty("tier").GetString()!;
            var rank=Tag(tier,22);
            rank.Margin=new Thickness(0,0,5,0);
            row.Children.Add(rank);
        }
        var title = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var teamName = ShortText(pinned.GetProperty("name").GetString()!, 13, White, true);
        teamName.Margin = new Thickness(0);
        title.Children.Add(teamName);
        if (Multiple && LevelState != "Tự động")
        {
            var status = ShortText(LevelState, 10, Muted);
            status.Margin = new Thickness(0);
            title.Children.Add(status);
        }
        row.Children.Add(title);
        col.Children.Add(Glass(row));
        var targets = Targets();
        if (compact)
        {
            var roster = new StackPanel { Margin = new Thickness(5, 0, 5, 4) };
            foreach (var group in units.Chunk(columns))
            {
                var rowCards = new StackPanel { Orientation = Orientation.Horizontal };
                foreach (var unit in group) rowCards.Children.Add(Portrait(unit, targets));
                roster.Children.Add(rowCards);
            }
            var strip = Glass(roster, true);
            strip.HorizontalAlignment = HorizontalAlignment.Left;
            strip.Margin = new Thickness(0, 3, 0, 0);
            col.Children.Add(strip);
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
            var mat = Glass(position, true);
            mat.Padding = new Thickness(4);
            mat.Margin = new Thickness(0, 6, 0, 0);
            col.Children.Add(mat);
        }
        inspected = null;
        panel.Content = col;
        if (visible && !menuOpen) DrawSelector();
        DrawTips();
    }

    void SelectStep(int index)
    {
        if (carouselOpen) SetCarousel(false);
        step = index;
        reminder = true;
        DrawTips();
    }
    void ToggleTips()
    {
        if (carouselOpen) { ToggleCarousel(); return; }
        reminder = !reminder;
        DrawTips();
        if (reminder && pinned.GetProperty("notes").GetString() is string text && text.Length > 0)
            shell.Post(new { type = "voice", message = text });
    }
    void PositionTips()
    {
        double rightOfRound = frame.Left + frame.Width * (roundHudRight > 0 ? roundHudRight : .855) + 6;
        bool expanded = reminder || carouselOpen;
        var anchor = expanded ? rightOfRound + 30 - tips.Width : rightOfRound;
        tips.Left = Math.Clamp(anchor, frame.Left + 6, Math.Max(frame.Left + 6, frame.Right - tips.Width - 8));
        tips.Top = frame.Top + (expanded ? 52 : 8);
        if (expanded && tips.Left < panel.Left + panel.Width && tips.Left + tips.Width > panel.Left &&
            tips.Top < panel.Top + panel.ActualHeight && tips.Top + tips.ActualHeight > panel.Top)
            tips.Top = Math.Min(frame.Bottom - tips.ActualHeight - 6, panel.Top + panel.ActualHeight + 7);
    }

    static Border GuideButton(string label,string help,Action command,bool enabled=true)
    {
        var button=Control(Center(label,label.Length>1 ? 12 : 17,White),help,command);
        button.Height=24;
        button.Width=label.Length>1 ? 31 : 24;
        button.Padding=new Thickness(0);
        button.Background=System.Windows.Media.Brushes.Transparent;
        button.BorderThickness=new Thickness(0);
        button.IsEnabled=enabled;
        if (!enabled) button.Opacity=.32;
        button.MouseLeave+=(_,_)=>button.Background=System.Windows.Media.Brushes.Transparent;
        return button;
    }

    FrameworkElement SmallHint(J hint, J details)
    {
        var units=data.GetProperty("units");
        var items=data.GetProperty("items");
        string key=hint[2].GetString()!;
        var row=new DockPanel { LastChildFill=true };
        if (details.TryGetProperty("guard",out var guard))
        {
            var pair=new System.Windows.Controls.Primitives.UniformGrid { Rows=1, Columns=2 };
            void Position(string id,int index)
            {
                string side=(index%7) switch { <2=>"Trái", >4=>"Phải", _=>"Giữa" };
                string rank=new[]{"hàng đầu","hàng hai","hàng ba","hàng cuối"}[index/7];
                var line=new DockPanel();
                line.Children.Add(PreviewIcon(id,units.GetProperty(id),26));
                var labels=new StackPanel { Margin=new Thickness(6,0,0,0) };
                labels.Children.Add(new TextBlock { Text=UnitName(id),FontSize=12.5,FontWeight=FontWeights.SemiBold,
                    Foreground=ColorOf(White),TextTrimming=TextTrimming.CharacterEllipsis });
                labels.Children.Add(new TextBlock { Text=$"{side} {rank}",FontSize=11.5,Foreground=ColorOf(Muted) });
                line.Children.Add(labels);
                pair.Children.Add(line);
            }
            Position(key,guard.GetInt32());
            Position(details.GetProperty("lead").GetString()!,details.GetProperty("dealer").GetInt32());
            row.Children.Add(pair);
        }
        else if (items.TryGetProperty(key,out var item))
        {
            row.Children.Add(PreviewIcon(key,item,28));
            if (!(details.TryGetProperty("available",out var hasItem) && hasItem.GetBoolean()) &&
                Recipe(item) is [var a,var b] && items.TryGetProperty(a,out var left) && items.TryGetProperty(b,out var right))
            {
                var parts=new StackPanel { Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center };
                var first=PreviewIcon(a,left,21);
                var second=PreviewIcon(b,right,21);
                if (details.TryGetProperty("missing",out var need) && need.GetString() is string part)
                {
                    if (part==b) first.Opacity=.45;
                    else second.Opacity=.45;
                }
                parts.Children.Add(first);
                parts.Children.Add(Center("+",12,Muted));
                parts.Children.Add(second);
                DockPanel.SetDock(parts,Dock.Right);
                row.Children.Add(parts);
            }
            var info=new StackPanel { Margin=new Thickness(6,0,5,0),VerticalAlignment=VerticalAlignment.Center };
            var label=Txt(item.GetProperty("n").GetString()!,13,Amber,true);
            label.Margin=new Thickness(0);
            info.Children.Add(label);
            var owner=UnitName(hint[3].GetString()!);
            var recipient=details.TryGetProperty("brief",out var brief) ? brief.GetString()! :
                details.GetProperty("transfer").GetString() is string to ? $"{owner}  →  {UnitName(to)}" : $"Ghép cho {owner}";
            var note=Txt(recipient,12,Muted);
            note.Margin=new Thickness(0);
            info.Children.Add(note);
            row.Children.Add(info);
        }
        else
        {
            row.Children.Add(PreviewIcon(key,units.GetProperty(key),28));
            var text=BodyText(details.GetProperty("brief").GetString()!,13);
            text.Margin=new Thickness(6,0,0,0);
            text.LineHeight=18;
            text.VerticalAlignment=VerticalAlignment.Center;
            row.Children.Add(text);
        }
        var wrap=Section(row,6);
        wrap.ToolTip=new TextBlock { Text=hint[1].GetString(), MaxWidth=300, TextWrapping=TextWrapping.Wrap };
        return wrap;
    }

    FrameworkElement HintRow(J hint)
    {
        if (!zoom && hint.GetArrayLength()>4 && hint[4].ValueKind==JsonValueKind.Object)
            return SmallHint(hint,hint[4]);
        var row = new DockPanel();
        if (hint.GetArrayLength() > 2 && hint[2].GetString() is string key)
        {
            var pictures = new Grid { Width = zoom ? 54 : 46, Height = zoom ? 56 : 48,
                VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 3, 10, 0) };
            var isUnit = data.GetProperty("units").TryGetProperty(key, out var entry);
            if (isUnit || data.GetProperty("items").TryGetProperty(key, out entry))
            {
                var face = PreviewIcon(key, entry, zoom ? 44 : 38);
                face.HorizontalAlignment = HorizontalAlignment.Left;
                face.VerticalAlignment = VerticalAlignment.Top;
                pictures.Children.Add(face);
            }
            if (hint.GetArrayLength() > 3 && hint[3].GetString() is string owner &&
                data.GetProperty("units").TryGetProperty(owner, out var unit))
            {
                var badge = Tile(PreviewIcon(owner, unit, zoom ? 22 : 19), Surface, Divider, 5);
                badge.HorizontalAlignment = HorizontalAlignment.Right;
                badge.VerticalAlignment = VerticalAlignment.Bottom;
                pictures.Children.Add(badge);
            }
            row.Children.Add(pictures);
        }
        var copy = new StackPanel();
        copy.Children.Add(Txt(hint[0].GetString()!, zoom ? 14 : 12, Gold, true));
        copy.Children.Add(BodyText(hint[1].GetString()!, zoom ? 16 : 14));
        row.Children.Add(copy);
        return Section(row, 7);
    }

    (J Pin, J Board, int Step, int Live, int Round, bool Open, bool Large, bool Trial, double Width, double Height,int Level,bool Preview) tipLayout;
    void EnableTipControls()
    {
        var hwnd = new WindowInteropHelper(tips).EnsureHandle();
        SetWindowLong(hwnd, -20, (GetWindowLong(hwnd, -20) | 0x08000000) & ~0x20);
    }

    void DrawTips()
    {
        if (carouselOpen)
        {
            tipLayout = default;
            EnableTipControls();
            tips.Width = Math.Min(frame.Width - 16, 334);
            tips.Content = CarouselCard();
            PositionTips();
            return;
        }
        double width = reminder ? Math.Min(frame.Width - 16, zoom ? 406 : 314) : 30;
        bool following = step == followedStep;
        bool useBoard = following && (levels.Level > 0 || !automatic || previewUntil > 0);
        var layout = (pinned, Current, step, useBoard ? 1 : following ? 0 : -1, detectedRound, reminder, zoom, tockers, width, frame.Height,RosterLevel,previewUntil>0);
        if (tipLayout.Equals(layout)) { PositionTips(); return; }
        tipLayout = layout;
        EnableTipControls();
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
        var header = new DockPanel { Margin = new Thickness(11, 5, 6, 0) };
        var close = GuideButton("×", "Thu gợi ý · Alt + R", ToggleTips);
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        var resize = GuideButton(zoom ? "A−" : "A+", zoom ? "Xem tóm tắt" : "Xem hướng dẫn đầy đủ", () => { zoom = !zoom; DrawTips(); });
        resize.Margin = new Thickness(5, 0, 0, 0);
        DockPanel.SetDock(resize, Dock.Right);
        header.Children.Add(resize);
        if (Steps.GetArrayLength()>1)
        {
            var nav=new StackPanel { Orientation=Orientation.Horizontal };
            nav.Children.Add(GuideButton("‹","Mốc trước",()=>SelectStep(Math.Max(0,step-1)),step>0));
            var count=Center($"{step+1}/{Steps.GetArrayLength()}",12,following ? Muted : Amber);
            if (!following && followedStep>=0)
            {
                var back=Control(count,"Về mốc hiện tại",()=>SelectStep(followedStep));
                back.Padding=new Thickness(2,0,2,0);
                nav.Children.Add(back);
            }
            else nav.Children.Add(count);
            nav.Children.Add(GuideButton("›","Mốc tiếp theo · Alt + E",()=>SelectStep(Math.Min(Steps.GetArrayLength()-1,step+1)),step+1<Steps.GetArrayLength()));
            DockPanel.SetDock(nav,Dock.Right);
            header.Children.Add(nav);
        }
        var checkpoint = current[0].GetString()!;
        var summary = current[1].GetString()!;
        int lv = current.GetArrayLength() > 2 ? current[2].GetInt32() : 0;
        string title = current.GetArrayLength() > 3 ? current[3].GetString()! : "";
        J hints = current.GetArrayLength() > 5 ? current[5] : default;
        if (useBoard && library.TryGetValue(comp, out var guide))
        {
            int boardLevel = Current.GetProperty("lv").GetInt32();
            // Keep checkpoint-specific instructions only when the displayed
            // roster matches the checkpoint. A saved variant can differ.
            var original = guide.GetProperty("boards").EnumerateArray()
                .FirstOrDefault(b => b.GetProperty("lv").GetInt32() == boardLevel);
            bool standard = original.ValueKind == JsonValueKind.Object &&
                J.DeepEquals(original.GetProperty("cells"), Current.GetProperty("cells"));
            var source = standard ? original : Current;
            if ((boardLevel != lv || !standard) && source.TryGetProperty(tockers ? "trialAdvice" : "advice", out var advice))
            {
                title = advice.GetProperty("title").GetString()!;
                hints = advice.GetProperty("rows");
            }
            else if (!standard && !source.TryGetProperty("advice", out _))
            {
                // Older saved variants and player-authored boards have no generated advice.
                title = pinned.GetProperty("name").GetString()!;
                hints = default;
                summary = pinned.GetProperty("notes").GetString() is { Length: > 0 } note ? note :
                    "Dùng sơ đồ đã ghim để đối chiếu vị trí và trang bị. Nhấn Alt + M để mở bàn cờ.";
            }
            lv = boardLevel;
        }
        string stage = tockers ? "Gà Máy  ·  " + checkpoint :
            following && detectedRound > 0 ? $"Vòng {detectedRound / 10}-{detectedRound % 10}" :
            hasRoute ? (useBoard ? "Đội hình" : "Mốc " + checkpoint) : checkpoint;
        if (lv > 0) stage += $"  ·  Cấp {lv}";
        bool live=following && previewUntil==0 && !tockers;
        if(live)
        {
            int unknown=field.Visible.Count(t=>t.Unit==null&&t.Gear.Length>0);
            var gear=GuideButton(gearView?"Sân":unknown>0?"Đồ ?":"Đồ","Kiểm tra đồ trên từng tướng",()=>
            {
                gearView=!gearView;
                tipLayout=default;
                DrawTips();
            });
            gear.Width=43;
            gear.BorderBrush=ColorOf("#335B5E");gear.BorderThickness=new Thickness(1);
            DockPanel.SetDock(gear,Dock.Right);
            header.Children.Add(gear);
            stage=(detectedRound>0?$"{detectedRound/10}-{detectedRound%10}  ·  ":"")+$"Cấp {RosterLevel}";
        }
        var phase = GuideLine(stage, zoom ? 14 : 12, Gold, true);
        phase.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(phase);
        stack.Children.Add(header);
        if (!live && title.Length > 0)
        {
            var heading = Txt(title, zoom ? 18 : 16, White, true);
            heading.Margin = new Thickness(13, 0, 10, 7);
            stack.Children.Add(heading);
        }
        var content = new StackPanel();
        if(live && gearView)content.Children.Add(EquipmentList());
        else if(live)
        {
            var plan=ArrangeRoster();
            int count=plan.Places.Keys.Sum(u=>u=="DA_BaronNashor19"?2:1);
            string headline=plan.Template?"Vị trí theo giáo án":$"{count}/{plan.Level} ô  ·  "+
                (plan.Traits.Length>0?plan.Traits:"Tướng đã ghi nhận");
            var heading=GuideLine(headline,zoom?16:13.5,White,true);
            heading.Margin=new Thickness(12,4,8,2);
            content.Children.Add(heading);
            content.Children.Add(PositionCard(plan));
            content.Children.Add(EquipmentCard(LiveGear(plan),plan));
            if(liveDecision.Length>0)content.Children.Add(GuideBlock(BodyText(liveDecision,zoom?14:12)));
        }
        else if (hints.ValueKind == JsonValueKind.Array)
        {
            foreach (var hint in hints.EnumerateArray())
            {
                if (hint.ValueKind==JsonValueKind.Array) content.Children.Add(HintRow(hint));
            }
        }
        else content.Children.Add(Section(BodyText(summary, zoom ? 16 : 14)));
        if (pinned.GetProperty("notes").GetString() is { Length: > 0 } notes && notes != summary)
            content.Children.Add(Section(BodyText(notes)));
        stack.Children.Add(new ScrollViewer { Content = content, MaxHeight = Math.Clamp(frame.Height - 242, 115, zoom ? 464 : 392),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });

        var guideCard = Sheet(stack);
        guideCard.Background = ColorOf("#F0101923");
        guideCard.BorderBrush = ColorOf("#495C70");
        tips.Content = guideCard;
        PositionTips();
    }
}
