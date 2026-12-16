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
    long augmentUntil;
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
        augmentScan.Next = augmentUntil = 0;
    }

    const int AugmentIconSize = 22, AugmentGap = 3, AugmentPadding = 3;
    const int AugmentHeight = AugmentIconSize + 2 * (AugmentPadding + 1);

    string[] AugmentCarries(string augment)
    {
        const string tiers = "SABCD–";
        var units = data.GetProperty("units");
        var rows = data.GetProperty("comps").EnumerateArray();
        return rows.Where(c => c.GetProperty("links").TryGetProperty(augment, out _))
            .OrderByDescending(c => c.GetProperty("id").GetString() == comp)
            .ThenBy(c => tiers.IndexOf(c.GetProperty("tier").GetString()!, StringComparison.Ordinal))
            .ThenByDescending(c => c.GetProperty("count").GetInt32())
            .Select(c => library.TryGetValue(c.GetProperty("id").GetString()!, out var pin) &&
                pin.TryGetProperty("carry", out var carry) ? carry.GetString()! : c.GetProperty("ids")[0].GetString()!)
            .DistinctBy(id => units.GetProperty(id).GetProperty("n").GetString())
            .Take(2).ToArray();
    }

    Border AugmentCard(string id)
    {
        var aug = data.GetProperty("augs").GetProperty(id);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Tag(aug.GetProperty("tier").GetString()!, AugmentIconSize));
        foreach (var carry in AugmentCarries(id))
        {
            var portrait = Icon(carry, AugmentIconSize);
            if (portrait.Source == null) continue;
            portrait.Clip = new System.Windows.Media.RectangleGeometry(new Rect(0, 0, AugmentIconSize, AugmentIconSize), 4, 4);
            portrait.Margin = new Thickness(AugmentGap, 0, 0, 0);
            row.Children.Add(portrait);
        }
        var card = Tile(row, Surface, Divider, 6, AugmentPadding);
        card.Height = AugmentHeight;
        card.Width = AugmentHeight + (row.Children.Count - 1) * (AugmentIconSize + AugmentGap);
        card.IsHitTestVisible = false;
        return card;
    }

    (int Slot, string Name, double Center)[] FindAugmentCards(HudWord[][] words, int pixelWidth)
    {
        augmentNames ??= AugmentNames();
        return FindHudNames(words, augmentNames, AugmentKey, 8)
            .Select(v => (v.Name, X: (v.Location.Left + v.Location.Width / 2) / pixelWidth))
            .Where(v => v.X is > .15 and < .88)
            .GroupBy(v => Math.Clamp((int)Math.Round((v.X - .25) / .25), 0, 2))
            .Select(group => (Slot: group.Key, group.First().Name, Center: group.First().X))
            .OrderBy(v => v.Slot).ToArray();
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
        string layout = $"{frame.Width:0}:{comp}:{string.Join("|", matches.Select(m => (m.Name, Math.Round(m.Center * frame.Width / 6))))}";
        augmentMarks.Left = frame.Left;
        augmentMarks.Top = frame.Top + frame.Height * .601;
        if (augmentMarks.IsVisible && layout == augmentLayout) return;
        augmentLayout = layout;
        var canvas = new Canvas { Height = AugmentHeight, IsHitTestVisible = false };
        foreach (var (_, id, center) in matches)
        {
            var card = AugmentCard(id);
            Canvas.SetLeft(card, Math.Round(frame.Width * center - card.Width / 2));
            canvas.Children.Add(card);
        }
        augmentMarks.Width = frame.Width;
        augmentMarks.Content = canvas;
        Through(augmentMarks, true);
        if (!augmentMarks.IsVisible) augmentMarks.Show();
    }
}
