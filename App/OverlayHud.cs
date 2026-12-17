using System.Text.RegularExpressions;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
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
    long shopMarkUntil;
    int shopNamesOnScreen;
    int detectedRound, roundCandidate, roundReads, followedStep = -1;
    static readonly Regex roundPattern = new(@"(?<![0-9])([1-9])[ ]*[-–−][ ]*([1-9])(?![0-9])", RegexOptions.CultureInvariant);
    double roundHudRight;
    readonly List<(string Name, Rect Box, long Seen)> markedSlots = [];
    (int X, int Y, int Width, int Height, double Dpi) shopLayout;
    BitmapImage? shopLogo;

    static int RoundCode(string text)
    {
        var match = roundPattern.Match(text);
        return match.Success ? (match.Groups[1].Value[0] - '0') * 10 + match.Groups[2].Value[0] - '0' : 0;
    }

    void AcceptRound(int value)
    {
        if (carouselOpen && value == detectedRound && value != 0) lastCarouselSeen = Environment.TickCount64;
        if (value == 0 || value == detectedRound || (!tockers && (value % 10 > 7 || value > 87)))
        {
            roundCandidate = roundReads = 0;
            return;
        }
        if (value != roundCandidate) { roundCandidate = value; roundReads = 0; }
        int required = value < detectedRound ? 5 : detectedRound > 0 && value > detectedRound + 10 ? 3 : 2;
        if (++roundReads < required) return;
        roundCandidate = roundReads = 0;
        detectedRound = value;
        if (Scouting || !Ready) { RefreshSuggestions(); return; }
        if (!visible) return;
        SetCarousel(CarouselRound);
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
                    if (roundCode == 0 || bounds.X < width * .28 || bounds.X > width * .58 ||
                        bounds.Top > height * .058 || bounds.Width > height * .1) continue;
                    matches.Add((roundCode, bounds));
                    break;
                }
            }
        }
        if (matches.Select(r => r.Round).Distinct().Count() != 1) { AcceptRound(0); return; }
        var match = matches.OrderBy(v => v.Rect.Y).First();
        var edge = (match.Rect.Right + height * .59) / width;
        roundHudRight = Math.Clamp(edge, .76, .91);
        AcceptRound(match.Round);
    }

    void ResetHud()
    {
        detectedRound = roundCandidate = roundReads = 0;
        SetCarousel(false);
        followedStep = -1;
        roundHudRight = 0;
        roundScan.Next = shopScan.Next = shopMarkUntil = 0;
        shopNamesOnScreen = 0;
        ClearSuggestions();
        ResetAugmentHud();
        shopMarks.Hide();
        markedSlots.Clear();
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

    Grid ShopFrame(double width, double height)
    {
        shopLogo ??= new BitmapImage(new Uri(System.IO.Path.Combine(Program.Www, "brand", "amee.png")));
        var plate = new Grid { Width = width, Height = height, SnapsToDevicePixels = true };
        var rim = new Border { BorderBrush = ColorOf(Gold), BorderThickness = new Thickness(Math.Clamp(width * .014, 2, 4)) };
        plate.Children.Add(rim);
        double size = Math.Clamp(width * .155, 17, 34);
        var logo = new Image { Source = shopLogo, Width = size, Height = size, Margin = new Thickness(0, 4, 4, 0),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
        RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
        plate.Children.Add(logo);
        return plate;
    }

    string[] stableOffers=[],pendingOffers=[];
    int offerReads;
    long lastPurchase;
    bool pendingShop;
    void ResetOfferFilter()
    {
        stableOffers=pendingOffers=[];
        offerReads=0;
        pendingShop=false;
        lastPurchase=0;
    }

    bool AcceptOffers(string[] names,long now)
    {
        if(!names.SequenceEqual(pendingOffers)){pendingOffers=names;offerReads=0;}
        // A single partial OCR row is often caused by a hovered card.
        pendingShop=!stableOffers.SequenceEqual(names) && ++offerReads<(names.Length switch {5 when stableOffers.Length==0=>1,0=>3,_=>2});
        if(pendingShop)return false;
        if(names.Length>=2 && stableOffers.Length==names.Length+1 && now-lastPurchase>1800)
        {
            for(int i=0;i<stableOffers.Length;i++)
            {
                if(!stableOffers.Where((_,index)=>index!=i).SequenceEqual(names))continue;
                var removed=stableOffers[i];
                var ids=data.GetProperty("units").EnumerateObject().Where(u=>ShopKey(u.Name)==removed).Take(2).ToArray();
                if(ids.Length==1)field.MissingOffer(ids[0].Name,now);
                break;
            }
        }
        stableOffers=names;
        return true;
    }

    void ShowShopMarks(HudWord[][] lines, ShopCapture capture)
    {
        shopNames ??= ShopNames();
        var units = data.GetProperty("units");
        var rowHits = FindShopNames(lines, shopNames);
        shopNamesOnScreen = rowHits.Length;
        // A dimmed store can remain readable behind the choice cards.
        if (augmentTracker.Active || labelMode) { shopMarks.Hide(); return; }
        var names=rowHits.OrderBy(r=>r.Location.X).Select(r=>r.Name).ToArray();
        if(!AcceptOffers(names,Environment.TickCount64))return;
        if(Archive.Current is {Trial:false} game && names.Length==5 && !carouselOpen)
            CountShop(game,detectedRound,names);
        var wanted = new HashSet<string>();
        void Add(J cells)
        {
            foreach (var c in cells.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.Object))
                wanted.Add(ShopName(units.GetProperty(c.GetProperty("u").GetString()!).GetProperty("n").GetString()!));
        }
        if (Scouting)
        {
            ObserveOffers(names);
            wanted.UnionWith(suggestedBuys);
        }
        else
        {
            Add(Current.GetProperty("cells"));
            Add(pinned.GetProperty("cells"));
            if (pinned.GetProperty("steps").GetArrayLength() > 1 && library.TryGetValue(comp, out var guide))
                Add(guide.GetProperty("cells"));
        }
        var now = Environment.TickCount64;
        var pitch = ShopCapture.Pitch(rowHits.Select(r => r.Location).ToArray());
        var origin = new Pt { X = capture.X, Y = capture.Y };
        if (!ClientToScreen(gameWindow, ref origin)) return;
        Through(shopMarks, true);
        var hwnd = new WindowInteropHelper(shopMarks).Handle;
        // Position the layered window in physical pixels, including on a monitor
        // whose scale differs from the desktop app's monitor.
        if (!shopMarks.IsVisible || origin.X != shopLayout.X || origin.Y != shopLayout.Y)
            SetWindowPos(hwnd, new IntPtr(-1), origin.X, origin.Y, 0, 0, 0x0011);
        var dpi = VisualTreeHelper.GetDpi(shopMarks).DpiScaleX;
        var layout = (origin.X, origin.Y, capture.Width, capture.Height, dpi);
        bool changed = layout != shopLayout || !shopMarks.IsVisible;
        if (changed) markedSlots.Clear();
        shopLayout = layout;
        foreach (var hit in rowHits)
        {
            int index = markedSlots.FindIndex(s => Math.Abs(s.Box.Left + s.Box.Width * .043 - hit.Location.Left) < s.Box.Width * .12);
            if (index >= 0 && markedSlots[index].Name == hit.Name && !CompletedShopName(hit.Name) && wanted.Contains(hit.Name))
            {
                // Repeated reads, including slight OCR jitter, leave the visual untouched.
                markedSlots[index] = (hit.Name, markedSlots[index].Box, now);
                continue;
            }
            if (index >= 0) { markedSlots.RemoveAt(index); changed = true; }
            if (!wanted.Contains(hit.Name) || CompletedShopName(hit.Name)) continue;
            var box = capture.Locate(hit.Location, pitch);
            if (box.IsEmpty && pitch > 0) box = capture.Locate(hit.Location, 0);
            if (box.IsEmpty) continue;
            markedSlots.Add((hit.Name, box, now));
            changed = true;
        }
        // A missed OCR sample is common while hovering or buying a neighbour.
        changed |= markedSlots.RemoveAll(s => now - s.Seen > 600 || !wanted.Contains(s.Name) || CompletedShopName(s.Name)) > 0;
        if (markedSlots.Count == 0) { shopMarks.Hide(); return; }
        shopMarkUntil = now + (tightMemory?2900:1750);
        if (!changed) return;
        var canvas = new Canvas { Height = capture.Height / dpi, IsHitTestVisible = false };
        foreach (var (_, box, _) in markedSlots)
        {
            var plate = ShopFrame(box.Width / dpi, box.Height / dpi);
            Canvas.SetLeft(plate, (box.Left - capture.X) / dpi);
            Canvas.SetTop(plate, (box.Top - capture.Y) / dpi);
            canvas.Children.Add(plate);
        }
        shopMarks.Width = capture.Width / dpi;
        shopMarks.Content = canvas;
        if (!shopMarks.IsVisible)
        {
            shopMarks.Show();
            SetWindowPos(hwnd, new IntPtr(-1), origin.X, origin.Y, 0, 0, 0x0011);
        }
    }
}
