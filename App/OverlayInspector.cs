using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Documents;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using J = System.Text.Json.JsonElement;

namespace TftDesk;

sealed partial class OverlayManager
{
    sealed record HoverTarget(J Cell, string? Item = null, int Slot = -1);
    readonly Window inspector = Float(324);
    HoverTarget? inspected;
    readonly Dictionary<string, BitmapImage> splashImages = [];

    J[] GearOptions(J cell, string group, string? replaced = null)
    {
        var id = cell.GetProperty("u").GetString()!;
        var entry = data.GetProperty("comps").EnumerateArray().FirstOrDefault(c => c.GetProperty("id").GetString() == comp);
        if (entry.ValueKind != JsonValueKind.Object || !entry.GetProperty("flex").TryGetProperty(id, out var unit)) return [];
        var equipped = cell.GetProperty("items").EnumerateArray().Select(i => i.GetString()).ToHashSet();
        return unit.GetProperty(group).EnumerateArray().Where(option =>
        {
            var item = option.GetProperty("id").GetString();
            if (equipped.Contains(item)) return false;
            if (option.TryGetProperty("old", out var old))
                return replaced == null ? equipped.Contains(old.GetString()) : old.GetString() == replaced;
            return replaced == null;
        }).Take(3).ToArray();
    }

    FrameworkElement Artwork(string id)
    {
        if (!splashImages.TryGetValue(id, out var image))
        {
            var path = Path.Combine(Program.Www, "img", id + "_wide.png");
            if (!File.Exists(path)) return new Border();
            image = new BitmapImage(new Uri(path));
            image.Freeze();
            if(splashImages.Count>=12)splashImages.Remove(splashImages.Keys.First());
            splashImages.Add(id, image);
        }
        return new Border
        {
            Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top, Viewbox = new Rect(0, .085, 1, .915) },
            OpacityMask = new LinearGradientBrush(
                [new GradientStop(Colors.Transparent, .27), new GradientStop(Colors.Black, .76)], 0)
        };
    }

    void TrackInspector()
    {
        if (!active || !visible || progressMenu.IsVisible) { if (inspector.IsVisible) inspector.Hide(); return; }
        HoverTarget? target = null;
        var pointer = new Point();
        if (panel.IsVisible && !menuOpen && !editing && GetCursorPos(out var cursor))
        {
            pointer = new Point(cursor.X, cursor.Y);
            var local = panel.PointFromScreen(pointer);
            if (local.X >= 0 && local.Y >= 0 && local.X < panel.ActualWidth && local.Y < panel.ActualHeight)
            {
                var hit = VisualTreeHelper.HitTest(panel, local)?.VisualHit;
                for (var visual = hit; visual != null; visual = VisualTreeHelper.GetParent(visual))
                    if (visual is FrameworkElement { Tag: HoverTarget found }) { target = found; break; }
            }
        }
        if (target == null) { inspected = null; inspector.Hide(); return; }
        if (ReferenceEquals(inspected, target) && inspector.IsVisible) return;
        inspected = target;
        inspector.Content = InspectorCard(target);
        // Keep the card on the board's side of the screen, out of the play area.
        var card = (FrameworkElement)inspector.Content;
        card.Measure(new Size(inspector.Width, double.PositiveInfinity));
        double height = card.DesiredSize.Height;
        double left = panel.Left, top = panel.Top + panel.ActualHeight + 5;
        if (top + height > frame.Bottom - 4)
        {
            if (panel.Top - height - 5 >= frame.Top) top = panel.Top - height - 5;
            else
            {
                left = panel.Left + panel.Width + 5 + inspector.Width <= frame.Right
                    ? panel.Left + panel.Width + 5 : panel.Left - inspector.Width - 5;
                top = panel.Top;
            }
        }
        inspector.Left = Math.Clamp(left, frame.Left, Math.Max(frame.Left, frame.Right - inspector.Width - 4));
        inspector.Top = Math.Clamp(top, frame.Top, Math.Max(frame.Top, frame.Bottom - height - 4));
        Through(inspector, true);
        if (!inspector.IsVisible) inspector.Show();
        RaiseWithoutFocus(inspector);
    }

    // Only the backdrop is translucent. Keep the artwork, icons and type at full contrast.
    double backdrop = 1;
    Border Glass(UIElement child, bool light = false)
    {
        var sheet = Sheet(child);
        sheet.CornerRadius = new CornerRadius(7);
        sheet.BorderBrush = ColorOf("#685E8897");
        sheet.Background = new LinearGradientBrush(
            light ? Color.FromArgb(187, 12, 24, 36) : Color.FromArgb(229, 11, 21, 33),
            light ? Color.FromArgb(143, 7, 17, 27) : Color.FromArgb(204, 9, 19, 31), 115)
            { Opacity = backdrop };
        return sheet;
    }

    static Border Detail(UIElement child, double pad = 5) => new()
    {
        BorderBrush = ColorOf("#465B758D"), BorderThickness = new Thickness(0, 1, 0, 0),
        Padding = new Thickness(9, pad, 9, pad), Child = child
    };

    static string[] Recipe(J item) => item.TryGetProperty("recipe", out var parts) && parts.ValueKind == JsonValueKind.Array
        ? parts.EnumerateArray().Select(p => p.GetString()!).ToArray() : [];

    FrameworkElement? RecipeLine(J item)
    {
        var parts = Recipe(item);
        var items = data.GetProperty("items");
        if (parts.Length != 2 || parts.Any(id => !items.TryGetProperty(id, out _))) return null;
        var line = new Grid();
        line.ColumnDefinitions.Add(new ColumnDefinition());
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
        line.ColumnDefinitions.Add(new ColumnDefinition());
        var plus = Center("+", 17, Gold);
        Grid.SetColumn(plus, 1);
        line.Children.Add(plus);
        for (int i = 0; i < parts.Length; i++)
        {
            var key = parts[i];
            var part = items.GetProperty(key);
            var group = new DockPanel();
            group.Children.Add(PreviewIcon(key, part, 25));
            var label = Txt(part.GetProperty("n").GetString()!, 12, White, true);
            label.VerticalAlignment = VerticalAlignment.Center;
            group.Children.Add(label);
            Grid.SetColumn(group, i * 2);
            line.Children.Add(group);
        }
        return Detail(line);
    }

    void AddItemRow(StackPanel card, string label, IEnumerable<string> ids)
    {
        var items = data.GetProperty("items");
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var id in ids)
            if (items.TryGetProperty(id, out var item)) row.Children.Add(PreviewIcon(id, item, 23));
        if (row.Children.Count == 0) return;
        var line = new DockPanel();
        var caption = Txt(label, 12, Muted, true);
        caption.Width = 89;
        caption.VerticalAlignment = VerticalAlignment.Center;
        line.Children.Add(caption);
        line.Children.Add(row);
        card.Children.Add(line);
    }

    const string Surface = "#101923", Divider = "#304052", Muted = "#B3C5D5", White = "#F3F7FC", Amber = "#FFDA90";

    static TextBlock BodyText(string value, double size = 13)
    {
        var body = Txt(value, size, "#E0E9F2");
        body.LineHeight = Math.Ceiling(size * 1.5);
        body.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        return body;
    }

    static Border Section(UIElement child, double pad = 10) => new()
    {
        BorderBrush = ColorOf(Divider), BorderThickness = new Thickness(0, 1, 0, 0),
        Padding = new Thickness(13, pad, 13, pad), Child = child
    };

    static Border Sheet(UIElement content)
    {
        var sheet = Tile(content, Surface, "#506477", 9);
        sheet.UseLayoutRounding = true;
        TextElement.SetFontFamily(sheet, new FontFamily("Segoe UI"));
        TextOptions.SetTextFormattingMode(sheet, TextFormattingMode.Display);
        return sheet;
    }

    static TextBlock SkillText(string description)
    {
        var body = BodyText("", 13);
        body.LineHeight = 18;
        // Keep the catalog's star scaling intact. Unknown values stay explicit.
        description = description.Replace(" ( … / … )", "").Replace("gây thêm … sát thương", "gây thêm sát thương")
            .Replace(" trong … giây", "").Replace("phạm vi … ô", "khu vực lân cận")
            .Replace("bán kính … ô", "vùng ảnh hưởng").Replace("Thiêu Đốt …%", "Thiêu Đốt")
            .Replace("Ở mức … Máu, biến thành", "Khi chạm ngưỡng máu, biến thành")
            .Replace("Bắn ra một đạn đạo đánh dấu mục tiêu, sau đó khai hỏa phát thứ hai để kích nổ.",
                "Phát bắn đầu tiên đánh dấu mục tiêu. Phát thứ hai kích nổ dấu ấn.")
            .Replace("Mỗi lần thi triển thứ 3, thay vào đó, sẽ đánh trúng kẻ địch trong bán kính",
                "Cứ mỗi lần tung chiêu thứ ba, bán kính vụ nổ tăng lên")
            .Trim();
        foreach (var part in Regex.Split(description, @"(\d+(?:\.\d+)?%?(?:/\d+(?:\.\d+)?%?)+|(?:Nội Tại|Kích Hoạt|Nâng Cấp [^.:]{1,25}):|…)"))
        {
            if (part.Length == 0) continue;
            var run = new Run(part == "…" ? "—" : part);
            if (part.EndsWith(':'))
            {
                if (body.Inlines.Count > 0) body.Inlines.Add(new LineBreak());
                run.Foreground = ColorOf(Gold);
                run.FontWeight = FontWeights.SemiBold;
            }
            else if (part == "…" || (char.IsDigit(part[0]) && part.Contains('/')))
            {
                run.Foreground = ColorOf(Amber);
                run.FontWeight = FontWeights.SemiBold;
            }
            body.Inlines.Add(run);
        }
        return body;
    }

    FrameworkElement InspectorCard(HoverTarget target)
    {
        var cell = target.Cell;
        var id = cell.GetProperty("u").GetString()!;
        var units = data.GetProperty("units");
        var unit = units.GetProperty(id);
        var card = new StackPanel();
        if (target.Item is { } planned)
        {
            var itemId = target.Slot >= 0 ?
                confirmedItems.GetValueOrDefault(ItemSlot(cell, planned, target.Slot)) ??
                readGear.GetValueOrDefault(ItemSlot(cell, planned, target.Slot)) ?? planned : planned;
            var item = data.GetProperty("items").GetProperty(itemId);
            var heading = new DockPanel { Margin = new Thickness(8, 6, 8, 6) };
            heading.Children.Add(PreviewIcon(itemId, item, 36));
            var copy = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5,0,0,0) };
            copy.Children.Add(Txt(item.GetProperty("n").GetString()!, 15, White, true));
            var recipe = RecipeLine(item);
            var subtitle = recipe == null ? item.GetProperty("group").GetString() : "Công thức ghép";
            copy.Children.Add(Txt($"{unit.GetProperty("n").GetString()}  ·  {subtitle}", 11, Gold, true));
            heading.Children.Add(copy);
            card.Children.Add(heading);
            if (recipe != null) card.Children.Add(recipe);
            if (item.GetProperty("desc").GetString() is { Length: > 0 } desc)
            {
                var clean = Regex.Replace(desc, @"\{[^{}]*\}", "").Replace(" .", ".").Trim();
                if (clean.Length > 0) card.Children.Add(Detail(BodyText(clean)));
            }
            var alternatives = new StackPanel();
            if (target.Slot >= 0)
            {
                if (planned != itemId) AddItemRow(alternatives, "Theo bài", [planned]);
                AddItemRow(alternatives, "Thay thế", GearOptions(cell, "normal", planned)
                    .Select(v => v.GetProperty("id").GetString()!).Where(k => k != itemId));
                AddItemRow(alternatives, "Tạo tác", GearOptions(cell, "artifacts", planned)
                    .Select(v => v.GetProperty("id").GetString()!).Where(k => k != itemId));
            }
            var flexible = GearOptions(cell, "normal").Concat(GearOptions(cell, "artifacts"))
                .Where(v => !v.TryGetProperty("old", out _)).Select(v => v.GetProperty("id").GetString()!)
                .Where(k => k != itemId).Distinct();
            AddItemRow(alternatives, "Món khác", flexible.Take(5));
            if (alternatives.Children.Count > 0) card.Children.Add(Detail(alternatives, 3));
            if (target.Slot >= 0) card.Children.Add(Detail(Txt(ItemStatus(target), 11, Muted), 3));
            return FitCard(card);
        }

        int cost = unit.GetProperty("cost").GetInt32();
        var hero = new Grid { MinHeight = 68, Margin = new Thickness(0, 3, 3, 0) };
        hero.Children.Add(Artwork(id));
        var identity = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 1, 112, 2) };
        var role = unit.GetProperty("role").GetString()!;
        string type = role.Contains("Tank") ? "Đỡ đòn" : role.Contains("Fighter") ? "Đấu sĩ" :
            role.Contains("Marksman") ? "Xạ thủ" : role.Contains("Assassin") ? "Sát thủ" :
            role.Contains("Caster") ? (role.StartsWith("Magic") ? "Pháp sư" : "Kỹ năng vật lý") : "Chuyên biệt";
        identity.Children.Add(Txt(unit.GetProperty("n").GetString()!, 18, White, true));
        var meta = new StackPanel { Orientation = Orientation.Horizontal };
        meta.Children.Add(Txt($"{cost} vàng", 13, Amber, true));
        meta.Children.Add(Txt($" ·  {type}", 13, "#DFEBF6"));
        identity.Children.Add(meta);
        var traits = new WrapPanel();
        foreach (var trait in unit.GetProperty("traits").EnumerateArray())
        {
            var key = trait.GetString()!;
            var pair = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0,0,8,0) };
            pair.Children.Add(Icon(key, 15));
            pair.Children.Add(Txt(data.GetProperty("traits").GetProperty(key).GetProperty("n").GetString()!, 11, White, true));
            traits.Children.Add(pair);
        }
        identity.Children.Add(traits);
        hero.Children.Add(identity);
        card.Children.Add(hero);
        if (unit.TryGetProperty("ability", out var skill) && skill.GetProperty("n").GetString() is { Length: > 0 } skillName)
        {
            var details = new StackPanel();
            var heading = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
            double mana = skill.GetProperty("mana").GetDouble();
            if (mana > 0)
            {
                var energy = Txt($"{mana:g} mana", 12, "#98D7FF", true);
                energy.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(energy, Dock.Right);
                heading.Children.Add(energy);
            }
            heading.Children.Add(Txt(skillName, 14, White, true));
            details.Children.Add(heading);
            var description = SkillText(skill.GetProperty("desc").GetString()!);
            details.Children.Add(description);
            if (description.Inlines.OfType<Run>().Any(r => r.Text == "—"))
                details.Children.Add(Txt("Dấu — chỉ thông số chưa có trong dữ liệu.", 11, Muted));
            card.Children.Add(Detail(details));
        }
        if (unit.GetProperty("unlock").GetString() is { Length: > 0 } condition)
            card.Children.Add(Detail(Txt("Mở khóa · " + condition, 13, Amber, true), 6));

        var loadout = new StackPanel();
        AddItemRow(loadout, "Đang cầm", Equipped(id));
        AddItemRow(loadout, "Theo bài", cell.GetProperty("items").EnumerateArray().Select(i => i.GetString()!));
        AddItemRow(loadout, "Tạo tác", GearOptions(cell, "artifacts").Select(v => v.GetProperty("id").GetString()!));
        if (Current.TryGetProperty("swaps", out var swaps))
        {
            var row = new WrapPanel();
            foreach (var v in swaps.EnumerateArray().Where(v => v.GetProperty("out").GetString() == id))
            {
                var replacement = v.GetProperty("add").GetString()!;
                var candidate = units.GetProperty(replacement);
                var chip = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 7, 1) };
                chip.Children.Add(PreviewIcon(replacement, candidate, 23));
                chip.Children.Add(Center(candidate.GetProperty("n").GetString()!, 12, White));
                row.Children.Add(chip);
            }
            if (row.Children.Count > 0)
            {
                var group = new DockPanel();
                var label = Txt("Có thể thay", 12, Muted, true);
                label.Width = 89;
                label.VerticalAlignment = VerticalAlignment.Center;
                group.Children.Add(label);
                group.Children.Add(row);
                loadout.Children.Add(group);
            }
        }
        if (loadout.Children.Count > 0) card.Children.Add(Detail(loadout, 3));
        var footer = new DockPanel();
        var goal = Txt($"Mục tiêu   {new string('★', RequiredStars(cell))}", 12, Amber, true);
        DockPanel.SetDock(goal, Dock.Right);
        footer.Children.Add(goal);
        int stars = confirmedStars.GetValueOrDefault(id);
        footer.Children.Add(Txt(stars > 0 ? $"Đã ghi nhận   {stars}★" : "Chưa ghi nhận tướng", 11, Muted));
        card.Children.Add(Detail(footer, 3));
        return FitCard(card);
    }

    FrameworkElement FitCard(StackPanel card) => new Viewbox
    {
        StretchDirection = StretchDirection.DownOnly, MaxHeight = Math.Max(160, frame.Height - 12),
        Child = new Border { Width = inspector.Width, Child = Glass(card) }
    };

    FrameworkElement? ArtifactStrip(J[] units)
    {
        var roster = data.GetProperty("units");
        var items = data.GetProperty("items");
        var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var unit in units)
        {
            var options = GearOptions(unit, "artifacts");
            if (options.Length == 0) continue;
            var id = unit.GetProperty("u").GetString()!;
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            var portrait = PreviewIcon(id, roster.GetProperty(id), 20);
            portrait.Tag = new HoverTarget(unit);
            line.Children.Add(portrait);
            foreach (var option in options)
            {
                string item = option.GetProperty("id").GetString()!;
                var icon = PreviewIcon(item, items.GetProperty(item), 17);
                icon.Tag = new HoverTarget(unit, item);
                if (confirmedItems.Any(done => done.Key.Unit == id && done.Value == item)) icon.Opacity = .28;
                line.Children.Add(icon);
            }
            var pair = Tile(line, "#BC263239", "#4A5D63", 5, 3);
            pair.Margin = new Thickness(2, 1, 2, 1);
            row.Children.Add(pair);
        }
        if (row.Children.Count == 0) return null;
        var strip = new StackPanel();
        strip.Children.Add(Center("Tạo tác phù hợp", 11, Secondary));
        strip.Children.Add(row);
        return strip;
    }
}
