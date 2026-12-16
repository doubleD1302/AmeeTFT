using System.Windows;
using System.Windows.Controls;
using HudWord = TftDesk.LevelReader.HudWord;

namespace TftDesk;

sealed partial class OverlayManager
{
    readonly Window augmentMarks = Float(1);
    AugmentVision? augmentVision;
    string AugmentStage => detectedRound>0 ? $"{detectedRound/10}-{detectedRound%10}" : "";
    Dictionary<string, List<string>>? augmentNames;
    readonly AugmentTracker augmentTracker = new();
    string augmentLayout = "";

    static string AugmentKey(string text)
    {
        var key=string.Concat(Norm(text).Where(c => char.IsAsciiLetterOrDigit(c) || c == '+'));
        int end=key.TrimEnd('+').Length;
        // Windows OCR often reads the roman numeral in "II+" as "11+".
        int start=end;
        while (start>0 && key[start-1] is '1' or 'i' or 'l') start--;
        if (end-start is 2 or 3 && key.AsSpan(start,end-start).Contains('1'))
            return key[..start]+new string('i',end-start)+key[end..];
        return key;
    }

    Dictionary<string, List<string>> AugmentNames()
    {
        var names = new Dictionary<string, List<string>>();
        foreach (var row in data.GetProperty("augs").EnumerateObject())
            foreach (var field in new[] { "n", "en" })
            {
                var key = AugmentKey(row.Value.GetProperty(field).GetString()!);
                if (key.Length == 0) continue;
                if (!names.TryGetValue(key, out var ids)) names[key] = ids = [];
                if (!ids.Contains(row.Name)) ids.Add(row.Name);
            }
        return names;
    }

    void ResetAugmentHud()
    {
        bool wasActive=augmentTracker.Active;
        augmentMarks.Hide();
        augmentTracker.Clear();
        augmentLayout = "";
        augmentScan.Next = 0;
        if (wasActive) RefreshSuggestions();
    }

    const int AugmentIconSize = 22, AugmentGap = 3, AugmentPadding = 3;
    const int AugmentHeight = AugmentIconSize + 2 * (AugmentPadding + 1);

    string[] AugmentCarries(string augment) => RankedAugmentRoutes(augment)
        .Select(s=>s.Route.Carry).ToArray();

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
        if (Scouting && preferredAugment==id) card.BorderBrush=ColorOf(Amber);
        card.Height = AugmentHeight;
        card.Width = AugmentHeight + (row.Children.Count - 1) * (AugmentIconSize + AugmentGap);
        card.IsHitTestVisible = false;
        return card;
    }

    // Compare complete titles only. A partial match on a shared word can give the wrong tier.
    static int TitleDistance(string a, string b)
    {
        Span<int> row = stackalloc int[b.Length + 1];
        for (int j = 0; j < row.Length; j++) row[j] = j;
        for (int i = 0; i < a.Length; i++)
        {
            int diagonal = row[0]++;
            for (int j = 1; j < row.Length; j++)
            {
                int up = row[j];
                row[j] = Math.Min(Math.Min(up, row[j-1]) + 1, diagonal + (a[i] == b[j-1] ? 0 : 1));
                diagonal = up;
            }
        }
        return row[^1];
    }

    (string Key, int Errors) MatchTitle(string key)
    {
        augmentNames ??= AugmentNames();
        if (augmentNames.ContainsKey(key)) return (key, 0);
        if (key.Length is < 5 or > 64) return ("", 0);
        int limit = key.Length < 10 ? key.Length / 5 : key.Length * 3 / 8;
        int best = limit + 2, next = best;
        string match = "";
        int suffix = key.Length - key.TrimEnd('+').Length;
        foreach (var name in augmentNames.Keys)
        {
            if (Math.Abs(name.Length - key.Length) > limit + 1 ||
                name.Length - name.TrimEnd('+').Length != suffix) continue;
            int errors = TitleDistance(key, name);
            if (errors < best) { next = best; best = errors; match = name; }
            else if (errors < next) next = errors;
        }
        return best <= limit && next - best >= (best > 1 ? 2 : 1) ? (match, best) : ("", 0);
    }

    readonly record struct AugmentHit(int Slot, string Name, double X, double Y, bool Exact=false);
    AugmentHit[] FindAugmentCards(HudWord[][] words, int pixelWidth)
    {
        augmentNames ??= AugmentNames();
        var rows = new List<(int Slot, string Key, Rect Box, int Errors)>();
        // OCR can merge all three titles into a single line or split one into several runs.
        var runs = words.SelectMany(line => line).Where(w => w.Bounds.Height >= pixelWidth * .004)
            .GroupBy(w => (int)Math.Round((w.Bounds.Left + w.Bounds.Width / 2) * 4 / pixelWidth) - 1);
        foreach (var run in runs.Where(g => g.Key is >= 0 and < 3))
        {
            var pending = run.OrderBy(w => w.Bounds.Top + w.Bounds.Height / 2).ToList();
            string previous = "";
            Rect last = Rect.Empty;
            while (pending.Count > 0)
            {
                var first = pending[0].Bounds;
                var line = pending.TakeWhile(w => w.Bounds.Top + w.Bounds.Height / 2 <= first.Top + first.Height * 1.15)
                    .OrderBy(w => w.Bounds.Left).ToArray();
                pending.RemoveRange(0, line.Length);
                var box = line.Aggregate(Rect.Empty,(bounds,word) => Rect.Union(bounds,word.Bounds));
                double center = (box.Left + box.Width / 2) / pixelWidth;
                if (Math.Abs(center - (run.Key + 1) * .25) > .075) continue;
                string key = AugmentKey(string.Concat(line.Select(w => w.Text)));
                var title = MatchTitle(key);
                if (title.Key.Length > 0) rows.Add((run.Key, title.Key, box, title.Errors));
                if (!last.IsEmpty && box.Top - last.Bottom < box.Height && previous.Length + key.Length >= 15)
                {
                    var wrapped = MatchTitle(previous + key);
                    if (wrapped.Key.Length > 0 && wrapped.Errors <= (previous.Length + key.Length) / 5)
                        rows.Add((run.Key, wrapped.Key, Rect.Union(last,box), wrapped.Errors));
                }
                previous = key;
                last = box;
            }
        }
        if (rows.Count == 0) return [];
        var aligned = rows.Select(r => rows.Where(other => Math.Abs(other.Box.Bottom - r.Box.Bottom) <= Math.Min(r.Box.Height,other.Box.Height) * .9)
            .GroupBy(m => m.Slot).Select(g => g.OrderBy(m => m.Errors).ThenByDescending(m => m.Key.Length).First()).ToArray())
            .OrderByDescending(r => r.Length).ThenBy(r => r.Sum(m => m.Errors)).First();
        if (aligned.Length < 3 && aligned.All(m => m.Errors > 1)) return [];
        var augs = data.GetProperty("augs");
        var rarities = aligned.Select(m => augmentNames[m.Key]).Where(ids => ids.Count == 1)
            .Select(ids => augs.GetProperty(ids[0]).GetProperty("rarity").GetString()).Distinct().ToArray();
        string stage = AugmentStage;
        var hits = new List<AugmentHit>();
        foreach (var m in aligned.OrderBy(m => m.Slot))
        {
            var ids = augmentNames[m.Key];
            if (ids.Count > 1)
            {
                var atStage = ids.Where(id => augs.GetProperty(id).GetProperty("rounds").EnumerateArray()
                    .Any(r => r.GetString() == stage)).ToList();
                if (atStage.Count > 0) ids = atStage;
                if (ids.Count > 1 && rarities.Length == 1)
                    ids = ids.Where(id => augs.GetProperty(id).GetProperty("rarity").GetString() == rarities[0]).ToList();
                if (ids.Count != 1) continue;
            }
            hits.Add(new(m.Slot, ids[0], m.Box.Left + m.Box.Width / 2, m.Box.Top + m.Box.Height / 2, m.Errors==0));
        }
        return hits.ToArray();
    }

    sealed class AugmentTracker
    {
        public readonly string?[] Names = new string?[3];
        readonly int[] misses = new int[3];
        AugmentHit pending;
        public bool NeedsRetry => Active && (Names.Contains(null) || misses.Any(n=>n>0));
        public double Pitch, TitleY, Center;
        public bool Active => Pitch > 0;
        public void Clear()
        {
            Array.Clear(Names);
            Array.Clear(misses);
            pending=default;
            Pitch = 0;
        }

        public void Observe(AugmentHit[] hits, int width, double confirmedPitch = 0, double expectedPitch = 0)
        {
            // A single title needs either corroborating artwork or two stable observations.
            if (!Active && hits.Length==1 && confirmedPitch==0)
            {
                var hit=hits[0];
                bool same=hit.Slot==pending.Slot && hit.Name==pending.Name &&
                    Math.Abs(hit.X-pending.X)<width*.01 && Math.Abs(hit.Y-pending.Y)<width*.01;
                pending=hit;
                double spacing=expectedPitch>0 ? expectedPitch : width*.25;
                if (!same || Math.Abs(hit.X-width*.5-(hit.Slot-1)*spacing)>spacing*.14) return;
                confirmedPitch=spacing;
            }
            else pending=default;
            if (!Active && hits.Length==1 && confirmedPitch>0)
            {
                Pitch = confirmedPitch;
                Center = width*.5;
                TitleY = hits[0].Y;
            }
            if (hits.Length >= 2)
            {
                double pitch = (hits[^1].X - hits[0].X) / (hits[^1].Slot - hits[0].Slot);
                if (pitch < width * .16 || pitch > width * .31) hits = [];
                else if (!Active)
                {
                    Pitch = pitch;
                    TitleY = hits.Average(m => m.Y);
                    Center = hits.Average(m => m.X + (1 - m.Slot) * pitch);
                }
            }
            if (!Active) return;
            // Age slots by completed scans, so a slow OCR call never hides a visible badge.
            for (int i = 0; i < 3; i++)
            {
                var hit = hits.FirstOrDefault(m => m.Slot == i && Math.Abs(m.Y - TitleY) < Pitch * .08);
                if (hit.Name != null)
                {
                    Names[i] = hit.Name;
                    misses[i] = 0;
                }
                else if (++misses[i] >= 3) Names[i] = null;
            }
            if (Names.All(id => id == null)) Clear();
        }
    }

    // The bottom rim sits about 0.55 card spacings below the title, above the reroll controls.
    static double BadgeTop(AugmentTracker state, double scale) =>
        Math.Round((state.TitleY + state.Pitch * .55) * scale - AugmentHeight / 2);

    Canvas AugmentCanvas(AugmentTracker state, double scale)
    {
        var canvas = new Canvas { Height = AugmentHeight, IsHitTestVisible = false };
        for (int i = 0; i < 3; i++)
        {
            if (state.Names[i] is not string id) continue;
            var card = AugmentCard(id);
            Canvas.SetLeft(card, Math.Round((state.Center + (i-1) * state.Pitch) * scale - card.Width / 2));
            canvas.Children.Add(card);
        }
        return canvas;
    }

    void TestAugmentReader()
    {
        foreach (var aug in data.GetProperty("augs").EnumerateObject())
        {
            foreach (var field in new[] { "n", "en" })
            {
                var title = MatchTitle(AugmentKey(aug.Value.GetProperty(field).GetString()!));
                if (!augmentNames![title.Key].Contains(aug.Name)) throw new Exception($"Lost augment {aug.Name}");
            }
        }
        HudWord Word(string text,int x) => new(text,new Rect(x-90,598,180,20));
        var hits = FindAugmentCards([[Word("Mäi Mäi Chåy Sång",480),Word("Tnrqng Doi Thién Sir",960),Word("van Menh Vång",1440)]],1920);
        if (hits.Length != 3 || hits[1].Name != "DA_SeraphimsStaff" || hits[2].Name != "DA_GoldDestiny")
            throw new Exception("OCR title recovery: " + string.Join(", ",hits.Select(h => h.Name)));
        var wrapped = FindAugmentCards([[new("Tibbers! Tôi Không Thể",new Rect(390,574,180,20))],
            [Word("Nhìn Thấy Sân Khấu",480),Word("Trượng Đại Thiên Sứ",960),Word("Vận Mệnh Vàng",1440)]],1920);
        if (wrapped.Length != 3 || !data.GetProperty("augs").GetProperty(wrapped[0].Name).GetProperty("n").GetString()!.StartsWith("Tibbers"))
            throw new Exception("Wrapped augment title");
        if (MatchTitle("vanmenhvang+").Key != "vanmenhvang+" || MatchTitle("xxxxxzzzzz").Key != "")
            throw new Exception("Incorrect augment variant");
        var tracker = new AugmentTracker();
        tracker.Observe([hits[0]],1920);
        if (tracker.Active) throw new Exception("Single title triggered overlay");
        tracker.Observe([hits[0]],1920);
        if (!tracker.Active || tracker.Names[0]!=hits[0].Name) throw new Exception("Stable single title lost");
        tracker.Clear();
        tracker.Observe(hits,1920);
        tracker.Observe([hits[0],hits[2]],1920);
        tracker.Observe([],1920);
        if (!tracker.Names.SequenceEqual(hits.Select(h => h.Name))) throw new Exception("Lost labels on dropped OCR");
        hits[1] = hits[1] with { Name = "DA_EpicRolldown" };
        tracker.Observe(hits,1920);
        if (!tracker.Names.SequenceEqual(hits.Select(h => h.Name))) throw new Exception("Reroll not reflected");
        for (int i = 0; i < 3; i++) tracker.Observe([],1920);
        if (tracker.Active) throw new Exception("Stale labels after leaving augment selection");
    }

    readonly record struct CardRead(HudWord[][] Words, AugmentHit[] Icons);

    static AugmentHit[] ReadIcons(AugmentVision vision,byte[] pixels,int width,int x,int y,int w,int h,string stage)
    {
        var hits = new List<AugmentHit>();
        double pitch = Math.Min(w*.25,h*.398);
        for (int slot=0;slot<3;slot++)
        {
            double center = w*.5+(slot-1)*pitch;
            var id = vision.Identify(pixels,width,center-x,h*.389-y,pitch,stage);
            if (id!=null) hits.Add(new(slot,id,center,h*.506));
        }
        return hits.ToArray();
    }

    static async Task<CardRead> ReadAugmentHud(IntPtr window,LevelReader ocr,AugmentVision vision,int w,int h,string stage,bool retry)
    {
        int x=w/8, y=h/4, width=w*3/4, height=h*54/100-y;
        var pixels=LevelReader.CaptureVisible(window,x,y,width,height);
        if (pixels==null) return new([],[]);
        return await ReadCardPixels(ocr,vision,pixels,x,y,width,w,h,stage,retry);
    }

    static async Task<CardRead> ReadCardPixels(LevelReader ocr,AugmentVision vision,byte[] pixels,
        int x,int y,int width,int w,int h,string stage,bool retry)
    {
        int top=h*(retry ? 46 : 43)/100, height=h*54/100-y;
        var icons=ReadIcons(vision,pixels,width,x,y,w,h,stage);
        HudWord[][] words=[];
        if (!ocr.Unavailable)
        {
            try
            {
                if (!retry)
                    words = await ocr.ReadRegionPixels(pixels[((top-y)*width*4)..],x,top,width,
                        height-(top-y),w<=1750 ? 2 : 1);
                else
                {
                    // Isolate each title so neighbouring words cannot merge across the gutters.
                    double pitch=Math.Min(w*.25,h*.398);
                    int strip=(int)(pitch*.78), rows=height-(top-y);
                    var region=new byte[strip*rows*4];
                    var lines=new List<HudWord[]>();
                    for (int slot=0;slot<3;slot++)
                    {
                        int left=(int)(w*.5+(slot-1)*pitch)-strip/2;
                        if (left<x || left+strip>x+width) continue;
                        for (int row=0;row<rows;row++)
                            Buffer.BlockCopy(pixels,((row+top-y)*width+left-x)*4,region,row*strip*4,strip*4);
                        lines.AddRange(await ocr.ReadRegionPixels(region,left,top,strip,rows,h<1000 ? 3 : 2));
                    }
                    words=lines.ToArray();
                }
            }
            catch (System.Runtime.InteropServices.COMException) { /* Keep the independent icon results. */ }
        }
        return new(words,icons);
    }

    AugmentHit[] ResolveCards(CardRead read,int pixelWidth,out bool corroborated)
    {
        var titles=FindAugmentCards(read.Words,pixelWidth);
        corroborated=titles.Any(t=>read.Icons.Any(icon=>icon.Slot==t.Slot && icon.Name==t.Name));
        var result=new List<AugmentHit>();
        bool FitsRound(string id) => data.GetProperty("augs").GetProperty(id).GetProperty("rounds")
            .EnumerateArray().Any(r=>r.GetString()==AugmentStage);
        for (int slot=0;slot<3;slot++)
        {
            var text=titles.FirstOrDefault(t=>t.Slot==slot);
            var icon=read.Icons.FirstOrDefault(t=>t.Slot==slot);
            if (text.Name==null && icon.Name==null) continue;
            if (icon.Name!=null && (text.Name==null || !text.Exact ||
                text.Name!=icon.Name && !FitsRound(text.Name) && FitsRound(icon.Name)))
                result.Add(icon);
            else result.Add(text);
        }
        return result.ToArray();
    }

    void ShowAugmentMarks(CardRead read, int pixelWidth)
    {
        if (labelMode || menuOpen) return;
        var before = string.Join("|", augmentTracker.Names);
        var hits=ResolveCards(read,pixelWidth,out bool confirmed);
        double pitch=Math.Min(pixelWidth*.25,frame.Height/frame.Width*pixelWidth*.398);
        if (hits.Length==1 && !confirmed && Math.Abs(hits[0].Y*frame.Width/pixelWidth/frame.Height-.506)>.037)
            hits=[];
        augmentTracker.Observe(hits,pixelWidth,confirmed ? pitch : 0,pitch);
        if (before != string.Join("|",augmentTracker.Names))
        {
            if (augmentTracker.Active) shopMarks.Hide();
            RefreshSuggestions();
        }
        if (!augmentTracker.Active) { augmentMarks.Hide(); return; }
        double scale = frame.Width / pixelWidth;
        augmentMarks.Left = frame.Left;
        augmentMarks.Top = frame.Top + BadgeTop(augmentTracker, scale);
        string layout = $"{frame.Width:0}:{comp}:{preferredAugment}:{string.Join("|", augmentTracker.Names)}";
        if (augmentMarks.IsVisible && layout == augmentLayout) return;
        augmentLayout = layout;
        augmentMarks.Width = frame.Width;
        augmentMarks.Content = AugmentCanvas(augmentTracker, scale);
        Through(augmentMarks, true);
        if (!augmentMarks.IsVisible) augmentMarks.Show();
    }
}
