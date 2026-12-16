using System.IO;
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
            splashImages.Add(id, image);
        }
        return new Border
        {
            Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top },
            OpacityMask = new LinearGradientBrush(
                [new GradientStop(Colors.Transparent, .1), new GradientStop(Color.FromArgb(182, 0, 0, 0), 1)], 0)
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
        var p = panel.PointFromScreen(pointer);
        inspector.Left = Math.Clamp(panel.Left + p.X + 15, frame.Left, Math.Max(frame.Left, frame.Right - inspector.Width - 4));
        var card = (FrameworkElement)inspector.Content;
        card.Measure(new Size(inspector.Width, double.PositiveInfinity));
        inspector.Top = Math.Clamp(panel.Top + p.Y + 15, frame.Top, Math.Max(frame.Top, frame.Bottom - card.DesiredSize.Height - 4));
        Through(inspector, true);
        FadeIn(card);
        if (!inspector.IsVisible) inspector.Show();
        RaiseWithoutFocus(inspector);
    }

    void AddItemRow(StackPanel card, string label, IEnumerable<string> ids)
    {
        var items = data.GetProperty("items");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(1, 3, 0, 5) };
        foreach (var id in ids.Distinct())
            if (items.TryGetProperty(id, out var item)) row.Children.Add(PreviewIcon(id, item, 26));
        if (row.Children.Count == 0) return;
        card.Children.Add(Txt(label, 11, Secondary, true));
        card.Children.Add(row);
    }

    FrameworkElement InspectorCard(HoverTarget target)
    {
        var cell = target.Cell;
        var id = cell.GetProperty("u").GetString()!;
        var units = data.GetProperty("units");
        var unit = units.GetProperty(id);
        var card = new StackPanel();
        if (target.Item is { } itemId)
        {
            var item = data.GetProperty("items").GetProperty(itemId);
            var heading = new DockPanel();
            heading.Children.Add(PreviewIcon(itemId, item, 33));
            var title = Txt(item.GetProperty("n").GetString()!, 16, "#F4FFFA", true);
            title.VerticalAlignment = VerticalAlignment.Center;
            heading.Children.Add(title);
            card.Children.Add(heading);
            card.Children.Add(Txt("Trang bị của " + unit.GetProperty("n").GetString(), 11, Secondary));
            if (item.GetProperty("desc").GetString() is { Length: > 0 } desc) card.Children.Add(Txt(desc, 12));
            AddItemRow(card, "Đồ thay thế", GearOptions(cell, "normal", itemId).Select(v => v.GetProperty("id").GetString()!));
            AddItemRow(card, "Tạo tác thay thế", GearOptions(cell, "artifacts", itemId).Select(v => v.GetProperty("id").GetString()!));
            var flexible = GearOptions(cell, "normal").Concat(GearOptions(cell, "artifacts"))
                .Where(v => !v.TryGetProperty("old", out _)).Select(v => v.GetProperty("id").GetString()!);
            AddItemRow(card, "Lựa chọn khác cho tướng", flexible.Take(5));
            if (target.Slot >= 0) card.Children.Add(Txt("Alt + D · Xác nhận món đang mang", 11, Secondary));
            return Tile(card, "#F2192329", "#62827E", 10, 11);
        }

        var hero = new Grid { Height = 67, ClipToBounds = true };
        hero.Children.Add(Artwork(id));
        var identity = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 6, 0) };
        identity.Children.Add(ShortText(unit.GetProperty("n").GetString()!, 19, "#F4FFFA", true));
        var role = unit.GetProperty("role").GetString()!;
        string type = role.Contains("Tank") ? "Chống chịu" : role.Contains("Fighter") ? "Đấu sĩ" :
            role.Contains("Marksman") ? "Xạ thủ" : role.Contains("Caster") ? "Thi triển kỹ năng" : "Chuyên biệt";
        identity.Children.Add(ShortText($"{unit.GetProperty("cost").GetInt32()} vàng · {type}", 12, "#D4E5DF"));
        var traits = data.GetProperty("traits");
        identity.Children.Add(ShortText(string.Join("  ·  ", unit.GetProperty("traits").EnumerateArray()
            .Select(t => traits.GetProperty(t.GetString()!).GetProperty("n").GetString())), 12, Gold));
        hero.Children.Add(identity);
        card.Children.Add(Tile(hero, "#FF1E2D34", "#304D53", 7));
        if (unit.TryGetProperty("ability", out var skill) && skill.GetProperty("n").GetString() is { Length: > 0 } skillName)
        {
            var mana = skill.GetProperty("mana").GetDouble();
            card.Children.Add(Txt(skillName + (mana > 0 ? $"  ·  {mana:g} năng lượng" : ""), 13, Gold, true));
            var description = Txt(skill.GetProperty("desc").GetString()!, 12);
            description.MaxHeight = 116;
            description.TextTrimming = TextTrimming.CharacterEllipsis;
            card.Children.Add(description);
        }
        if (unit.GetProperty("unlock").GetString() is { Length: > 0 } condition)
        {
            var unlock = Txt("Mở khóa · " + condition, 11, "#E5D9AF", true);
            var box = Tile(unlock, "#493D22", "#857343", 5, 4);
            box.Margin = new Thickness(1, 4, 1, 4);
            card.Children.Add(box);
        }
        AddItemRow(card, "Trang bị trong bài", cell.GetProperty("items").EnumerateArray().Select(i => i.GetString()!));
        AddItemRow(card, "Tạo tác phù hợp", GearOptions(cell, "artifacts").Select(v => v.GetProperty("id").GetString()!));
        if (Current.TryGetProperty("swaps", out var swaps))
        {
            var row = new WrapPanel();
            foreach (var v in swaps.EnumerateArray().Where(v => v.GetProperty("out").GetString() == id))
            {
                var replacement = v.GetProperty("add").GetString()!;
                var candidate = units.GetProperty(replacement);
                var chip = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(1, 1, 7, 1) };
                chip.Children.Add(PreviewIcon(replacement, candidate, 23));
                chip.Children.Add(Center(candidate.GetProperty("n").GetString()!, 11, "#DFF9EF"));
                row.Children.Add(chip);
            }
            if (row.Children.Count > 0) { card.Children.Add(Txt("Tướng thay thế", 11, Secondary, true)); card.Children.Add(row); }
        }
        card.Children.Add(Txt($"Alt + D · Xác nhận số sao  /  Mục tiêu {RequiredStars(cell)}★", 11, Secondary));
        return Tile(card, "#F2192329", "#62827E", 10, 9);
    }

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
