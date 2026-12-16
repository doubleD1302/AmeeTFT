using System.Text.RegularExpressions;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using J = System.Text.Json.JsonElement;
using HudWord = TftDesk.LevelReader.HudWord;

namespace TftDesk;

sealed partial class OverlayManager
{
    readonly Window shopMarks = Float(1);
    Dictionary<string, string>? shopNames;
    long nextRoundRead, nextShopRead, shopMarkUntil;
    int shopNamesOnScreen;
    int detectedRound, roundCandidate, roundReads, followedStep = -1;
    static readonly Regex roundPattern = new(@"(?<![0-9])([1-9])[ ]*[-–−][ ]*([1-9])(?![0-9])", RegexOptions.CultureInvariant);
    double roundHudRight;
    string shopLayout = "";

    static int RoundCode(string text)
    {
        var match = roundPattern.Match(text);
        return match.Success ? (match.Groups[1].Value[0] - '0') * 10 + match.Groups[2].Value[0] - '0' : 0;
    }

    void AcceptRound(int value)
    {
        if (value <= detectedRound) { roundCandidate = roundReads = 0; return; }
        if (value != roundCandidate) { roundCandidate = value; roundReads = 0; }
        if (++roundReads < 2) return;
        detectedRound = value;
        SetStage();
        DrawTips();
    }

    void ObserveRoundHud(HudWord[][] lines, int width, int height)
    {
        var matches = new List<(int Round, Rect Rect)>();
        foreach (var line in lines)
        {
            for (int i = 0; i < line.Length; i++)
            {
                Rect bounds = line[i].Bounds;
                var value = line[i].Text;
                for (int j = i; j < Math.Min(i + 3, line.Length); j++)
                {
                    if (j > i)
                    {
                        if (line[j].Bounds.Left - bounds.Right > bounds.Height) break;
                        value += " " + line[j].Text;
                        bounds.Union(line[j].Bounds);
                    }
                    int roundCode = RoundCode(value);
                    if (roundCode == 0 || bounds.X < width * .28 || bounds.X > width * .58) continue;
                    matches.Add((roundCode, bounds));
                    break;
                }
            }
        }
        if (matches.Count == 0) { AcceptRound(0); return; }
        var match = matches.OrderBy(v => v.Rect.Y).First();
        var edge = (match.Rect.Right + height * .59) / width;
        roundHudRight = Math.Clamp(edge, .76, .91);
        AcceptRound(match.Round);
    }

    void ResetHud()
    {
        detectedRound = roundCandidate = roundReads = 0;
        followedStep = -1;
        roundHudRight = 0;
        nextRoundRead = nextShopRead = shopMarkUntil = 0;
        shopNamesOnScreen = 0;
        ResetAugmentHud();
        shopMarks.Hide();
        shopLayout = "";
    }

    static string ShopName(string text) => string.Concat(Norm(text).Where(char.IsAsciiLetterOrDigit));

    Dictionary<string, string> ShopNames()
    {
        var names = new Dictionary<string, string>();
        foreach (var u in data.GetProperty("units").EnumerateObject())
        {
            if (u.Value.GetProperty("cost").GetInt32() <= 0) continue;
            var name = ShopName(u.Value.GetProperty("n").GetString()!);
            names[name] = name;
            if (u.Value.TryGetProperty("en", out var en)) names[ShopName(en.GetString()!)] = name;
        }
        return names;
    }

    internal static (string Name, Rect Location)[] FindShopNames(HudWord[][] lines, IReadOnlyDictionary<string, string> names) =>
        FindHudNames(lines, names, ShopName, 4);

    static (string Name, Rect Location)[] FindHudNames(HudWord[][] lines, IReadOnlyDictionary<string, string> names,
        Func<string, string> normalize, int maxWords)
    {
        var found = new List<(string Name, Rect Location)>();
        foreach (var line in lines)
            for (int i = 0; i < line.Length; i++)
            {
                int lastMatch = i;
                string key = "", matched = "";
                Rect box = Rect.Empty, matchedBounds = Rect.Empty;
                for (int j = i; j < Math.Min(i + maxWords, line.Length); j++)
                {
                    var word = line[j];
                    if (j > i && (word.Bounds.Left - box.Right > word.Bounds.Height * 1.4 ||
                        Math.Abs(word.Bounds.Top - box.Top) > word.Bounds.Height * .6)) break;
                    box.Union(word.Bounds);
                    key += normalize(word.Text);
                    if (!names.TryGetValue(key, out var name)) continue;
                    lastMatch = j;
                    matched = name;
                    matchedBounds = box;
                }
                if (matched.Length > 0) found.Add((matched, matchedBounds));
                i = lastMatch;
            }
        if (found.Count == 0) return [];
        // Prefer champion names on the same horizontal row as the shop labels.
        return found.Select(anchor => found.Where(other =>
                Math.Abs(anchor.Location.Bottom - other.Location.Bottom) <= anchor.Location.Height * .6).ToArray())
            .OrderByDescending(row => row.Length).ThenByDescending(row => row[0].Location.Bottom).First();
    }

    void ShowShopMarks(HudWord[][] lines, int pixelWidth, int pixelHeight)
    {
        shopNames ??= ShopNames();
        var units = data.GetProperty("units");
        var wanted = new HashSet<string>();
        void Add(J cells)
        {
            foreach (var c in cells.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.Object))
                wanted.Add(ShopName(units.GetProperty(c.GetProperty("u").GetString()!).GetProperty("n").GetString()!));
        }
        Add(Current.GetProperty("cells"));
        Add(pinned.GetProperty("cells"));
        if (pinned.GetProperty("steps").GetArrayLength() > 1 && library.TryGetValue(comp, out var guide))
            Add(guide.GetProperty("cells"));
        var rowHits = FindShopNames(lines, shopNames);
        shopNamesOnScreen = rowHits.Length;
        var hits = rowHits.Where(hit => wanted.Contains(hit.Name) && !CompletedShopName(hit.Name)).ToArray();
        if (hits.Length == 0)
        {
            if (rowHits.Length > 0 || Environment.TickCount64 >= shopMarkUntil) shopMarks.Hide();
            return;
        }
        double sx = frame.Width / pixelWidth, sy = frame.Height / pixelHeight;
        double top = hits.Min(hit => hit.Location.Top) * sy - 61;
        var geometry = string.Join("|", hits.Select(hit => (hit.Name, X: Math.Round((hit.Location.Left + hit.Location.Width / 2) * sx / 6))));
        string layout = $"{frame.Width:0}:{top / 5:0}:{geometry}";
        shopMarks.Left = frame.Left;
        shopMarks.Top = frame.Top + top;
        shopMarkUntil = Environment.TickCount64 + 1150;
        if (layout == shopLayout && shopMarks.IsVisible) return;
        shopLayout = layout;
        var canvas = new Canvas { Height = 73, IsHitTestVisible = false };
        double plateWidth = Math.Clamp(frame.Height * .116, 90, 130);
        foreach (var hit in hits)
        {
            var plate = new Grid { Width = plateWidth, Height = 65 };
            var rim = Tile(new Border(), "#152AEDBA", Gold, 7);
            rim.BorderThickness = new Thickness(2, 3, 2, 2);
            plate.Children.Add(rim);
            var mark = Tile(Center("CẦN", 12, "#132921"), Gold, "#C7FFE9", 4, 1);
            mark.Margin = new Thickness(5, 5, 0, 0);
            mark.VerticalAlignment = VerticalAlignment.Top;
            mark.HorizontalAlignment = HorizontalAlignment.Left;
            plate.Children.Add(mark);
            Canvas.SetLeft(plate, Math.Max(0, (hit.Location.Left + hit.Location.Width / 2) * sx - plateWidth / 2));
            canvas.Children.Add(plate);
        }
        shopMarks.Width = frame.Width;
        shopMarks.Content = canvas;
        Through(shopMarks, true);
        if (!shopMarks.IsVisible) shopMarks.Show();
    }
}
