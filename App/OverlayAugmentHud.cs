using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using J = System.Text.Json.JsonElement;
using HudWord = TftDesk.LevelReader.HudWord;

namespace TftDesk;

sealed partial class OverlayManager
{
    readonly Window augmentMarks = Float(1);
    Dictionary<string, string>? augmentNames;
    long nextAugmentRead, augmentUntil;
    string augmentLayout = "";

    static string AugmentKey(string text) => string.Concat(Norm(text).Where(c => char.IsAsciiLetterOrDigit(c) || c == '+'));

    Dictionary<string, string> AugmentNames()
    {
        var names = new Dictionary<string, string>();
        foreach (var row in data.GetProperty("augs").EnumerateObject())
        {
            names.TryAdd(AugmentKey(row.Value.GetProperty("n").GetString()!), row.Name);
            names.TryAdd(AugmentKey(row.Value.GetProperty("en").GetString()!), row.Name);
        }
        return names;
    }

    void ResetAugmentHud()
    {
        augmentMarks.Hide();
        augmentLayout = "";
        nextAugmentRead = augmentUntil = 0;
    }

    (string Label, J[] Comps) AugmentComps(string augment)
    {
        const string tiers = "SABCD–";
        var rows = data.GetProperty("comps").EnumerateArray();
        var matches = rows.Where(c => c.GetProperty("links").TryGetProperty(augment, out _))
            .OrderByDescending(c => c.GetProperty("id").GetString() == comp)
            .ThenBy(c => tiers.IndexOf(c.GetProperty("tier").GetString()!, StringComparison.Ordinal))
            .ThenByDescending(c => c.GetProperty("count").GetInt32()).Take(2).ToArray();
        if (matches.Length > 0) return ("Bài phù hợp", matches);
        if (augment.StartsWith("DA_BranchingOut", StringComparison.Ordinal)) return ("Chọn bài theo Ấn nhận được", []);
        if (augment.StartsWith("DA_SilverDestiny", StringComparison.Ordinal)) return ("Chọn bài theo lõi Bạc nhận được", []);
        if (augment == "DA_ItemGrabBag")
        {
            var flexible = data.GetProperty("comps").EnumerateArray()
                .Where(c => c.GetProperty("tier").GetString() is "S" or "A")
                .OrderByDescending(c => c.GetProperty("flex").EnumerateObject().Sum(u =>
                    u.Value.GetProperty("normal").GetArrayLength()))
                .ThenByDescending(c => c.GetProperty("count").GetInt32()).Take(2).ToArray();
            return ("Bài linh hoạt đồ", flexible);
        }
        return ("Chưa có bài tương ứng", []);
    }

    FrameworkElement AugmentCard(string id, double width)
    {
        var aug = data.GetProperty("augs").GetProperty(id);
        var result = AugmentComps(id);
        var content = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
        var badge = Tag(aug.GetProperty("tier").GetString()!, 21);
        badge.Margin = new Thickness(0, 0, 6, 0);
        header.Children.Add(badge);
        header.Children.Add(Txt(aug.GetProperty("n").GetString()!, 13, "#F0FAF7", true));
        content.Children.Add(header);
        content.Children.Add(Txt(result.Label, 10, "#9CB4AD", true));
        var units = data.GetProperty("units");
        foreach (var c in result.Comps)
        {
            var idCarry = c.GetProperty("ids")[0].GetString()!;
            var line = new DockPanel();
            line.Children.Add(PreviewIcon(idCarry, units.GetProperty(idCarry), 17));
            line.Children.Add(Txt(c.GetProperty("n").GetString()!, 11, "#DDEDE7", true));
            content.Children.Add(line);
        }
        var card = Tile(content, "#F2162327", "#88AA9C", 8, 7);
        card.Width = width;
        return card;
    }

    (int Slot, string Name)[] FindAugmentCards(HudWord[][] words, int pixelWidth)
    {
        augmentNames ??= AugmentNames();
        return FindHudNames(words, augmentNames, AugmentKey, 8)
            .Select(v => (v.Name, X: (v.Location.Left + v.Location.Width / 2) / pixelWidth))
            .Where(v => v.X is > .15 and < .88)
            .GroupBy(v => Math.Clamp((int)Math.Round((v.X - .25) / .25), 0, 2))
            .Select(group => (Slot: group.Key, group.First().Name)).OrderBy(v => v.Slot).ToArray();
    }

    void ShowAugmentMarks(HudWord[][] words, int pixelWidth)
    {
        if (labelMode || menuOpen) { augmentMarks.Hide(); return; }
        var matches = FindAugmentCards(words, pixelWidth);
        if (matches.Length < 2)
        {
            if (Environment.TickCount64 >= augmentUntil) augmentMarks.Hide();
            return;
        }
        augmentUntil = Environment.TickCount64 + 1600;
        string layout = $"{frame.Width:0}:{comp}:{string.Join("|", matches)}";
        augmentMarks.Left = frame.Left;
        augmentMarks.Top = frame.Top + frame.Height * .601;
        if (augmentMarks.IsVisible && layout == augmentLayout) return;
        augmentLayout = layout;
        double width = Math.Clamp(frame.Width * .17, 126, 226);
        var canvas = new Canvas { Height = 115, IsHitTestVisible = false };
        foreach (var (slot, id) in matches)
        {
            var card = AugmentCard(id, width);
            Canvas.SetLeft(card, frame.Width * (.25 + .25 * slot) - width / 2);
            canvas.Children.Add(card);
        }
        augmentMarks.Width = frame.Width;
        augmentMarks.Content = canvas;
        Through(augmentMarks, true);
        if (!augmentMarks.IsVisible) augmentMarks.Show();
    }
}
