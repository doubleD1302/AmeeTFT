using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using J = System.Text.Json.JsonElement;

namespace TftDesk;

sealed partial class OverlayManager
{
    // Shop offers are opportunities, never evidence that the player bought a unit.
    sealed record Route(string Id, string Name, string Tier, string Carry, string? Hero,
        bool Conditional, string Style, string[] Core, Dictionary<int,string[]> Boards,
        Dictionary<string,int> Affinity);
    sealed record Suggestion(Route Route, string[] Buys, int Score);
    Route[] routes = [];
    Suggestion[] suggestions = [];
    string[] offers = [];
    readonly HashSet<string> suggestedBuys = [];
    string suggestionKey = "", preferredAugment = "";
    int emptyShops;
    bool suggestionsFolded, exploring;
    bool Scouting => (!Ready || exploring) && routes.Length != 0;
    void Explore()
    {
        if (!Ready || visible) return;
        generation++;
        ClearSuggestions();
        previewUntil=0;
        exploring=true;
        shopScan.Next=levelScan.Next=roundScan.Next=0;
        DrawSelector();
    }
    static int RankPoints(string tier) => tier switch { "S"=>5, "A"=>4, "B"=>3, "C"=>2, "D"=>1, _=>0 };
    string UnitName(string id) => data.GetProperty("units").GetProperty(id).GetProperty("n").GetString()!;

    void BuildRoutes()
    {
        var items = data.GetProperty("items").EnumerateObject()
            .Where(i => Recipe(i.Value) is {Length:2}).Select(i => (i.Name, Label:i.Value.GetProperty("n").GetString()!)).ToArray();
        var augments = data.GetProperty("augs").EnumerateObject().Select(a =>
        {
            var desc = a.Value.GetProperty("desc").GetString()!;
            var gifts = items.Where(i => desc.Contains(i.Label,StringComparison.OrdinalIgnoreCase)).Select(i=>i.Name).ToArray();
            bool economy = a.Value.GetProperty("tags").EnumerateArray().Any(t=>t.GetString()=="econ");
            return (a.Name,gifts,Roll:economy && desc.Contains("lượt đổi",StringComparison.OrdinalIgnoreCase),
                Level:economy && (desc.Contains(" XP") || desc.Contains("kinh nghiệm",StringComparison.OrdinalIgnoreCase)));
        }).ToArray();
        routes = data.GetProperty("comps").EnumerateArray().Where(c=>library.ContainsKey(c.GetProperty("id").GetString()!)).Select(c =>
        {
            string id = c.GetProperty("id").GetString()!, style = c.GetProperty("style").GetString()!;
            var guide = library[id];
            var core = c.GetProperty("ids").EnumerateArray().Select(u=>u.GetString()!).ToArray();
            var boards = guide.GetProperty("boards").EnumerateArray().ToDictionary(b=>b.GetProperty("lv").GetInt32(),
                b=>b.GetProperty("cells").EnumerateArray().Where(cell=>cell.ValueKind==JsonValueKind.Object).Select(UnitId).ToArray());
            var gear = c.GetProperty("gear").EnumerateObject().SelectMany(row=>row.Value.EnumerateArray()).Select(v=>v.GetString()!).ToHashSet();
            var affinity = c.GetProperty("links").EnumerateObject().ToDictionary(l=>l.Name,l=>l.Value.GetString()!.StartsWith("Giáo án") ? 3 : 6);
            foreach (var a in augments)
            {
                if (a.gifts.Any(gear.Contains)) affinity.TryAdd(a.Name,5);
                if (a.Roll && style.StartsWith("lvl") || a.Level && style.StartsWith("Fast")) affinity.TryAdd(a.Name,2);
            }
            return new Route(id,c.GetProperty("n").GetString()!,c.GetProperty("tier").GetString()!,
                guide.TryGetProperty("carry",out var carry) ? carry.GetString()! : core[0],
                c.GetProperty("hero").GetString(),c.GetProperty("situational").GetBoolean(),style,core,boards,affinity);
        }).ToArray();
    }

    void ClearSuggestions()
    {
        offers = [];
        suggestions = [];
        emptyShops = 0;
        suggestedBuys.Clear();
        suggestionKey = preferredAugment = "";
        exploring = suggestionsFolded = false;
    }

    void ObserveOffers(string[] names)
    {
        if (augmentTracker.Active || labelMode) return;
        if (names.Length == 0 && ++emptyShops < 3) return;
        if (names.Length != 0) emptyShops = 0;
        if (offers.SequenceEqual(names)) return;
        offers = names;
        RefreshSuggestions();
    }

    IEnumerable<Suggestion> RankRoutes(string augment)
    {
        var stock = offers.CountBy(n=>n).ToDictionary();
        foreach (var route in routes)
        {
            bool unlock = route.Hero == augment;
            if (!unlock && (route.Hero!=null || route.Conditional || RankPoints(route.Tier)<3)) continue;
            var weights = new Dictionary<string,(string Id,int Points)>();
            void Add(string unit,int points)
            {
                var key = ShopName(UnitName(unit));
                if (!stock.ContainsKey(key)) return;
                if (weights.TryGetValue(key,out var old)) points += old.Points;
                weights[key]=(unit,points);
            }
            foreach (var unit in route.Core) Add(unit,unit==route.Carry ? 6 : 3);
            if (levels.Level>0 && route.Boards.TryGetValue(levels.Level,out var current))
                foreach (var unit in current) Add(unit,4);
            int fit = route.Affinity.GetValueOrDefault(augment);
            var buys = weights.OrderByDescending(x=>x.Value.Points+stock[x.Key]-1).Take(2).ToArray();
            int score = RankPoints(route.Tier)*2 + buys.Sum(u=>u.Value.Points+Math.Min(stock[u.Key]-1,2))
                + fit*3 + (unlock ? 12 : 0);
            yield return new(route,buys.Select(u=>u.Value.Id).ToArray(),score);
        }
    }

    string? BestAugment(IEnumerable<string?> choices)
    {
        return choices.OfType<string>().Select(id =>
        {
            var tier = data.GetProperty("augs").GetProperty(id).GetProperty("tier").GetString()!;
            int fit = RankRoutes(id).Select(s=>s.Score).DefaultIfEmpty().Max();
            return (id,score:RankPoints(tier)*12+fit);
        }).OrderByDescending(v=>v.score).Select(v=>v.id).FirstOrDefault();
    }

    void RefreshSuggestions()
    {
        if (Scouting && !menuOpen) DrawSelector();
    }

    void TestSuggestions()
    {
        if (!Scouting || suggestions.Length!=2) throw new Exception("Missing unpinned suggestions");
        AcceptLevel(3); AcceptLevel(3);
        AcceptRound(14); AcceptRound(14);
        ObserveOffers(["varus","gnar","katarina","lux","annie"]);
        if (Ready || levels.Level!=3 || detectedRound!=14 || suggestedBuys.Count is 0 or >3 ||
            !suggestedBuys.IsSubsetOf(offers) || suggestions.Any(s=>s.Route.Conditional))
            throw new Exception("Shop advice before pinning");
        Snapshot(selector,"scouting.png");
        var previous=offers;
        ObserveOffers(["ashe","ashe","annie"]);
        if (!suggestedBuys.Contains("ashe") || !suggestedBuys.IsSubsetOf(offers))
            throw new Exception("Shop refresh kept stale suggestions");
        ObserveOffers(previous);
        var hits = new AugmentHit[] { new(0,"DA_IonicSpark19_ForeverBurningBrighter",480,608),
            new(1,"DA_SeraphimsStaff",960,608), new(2,"DA_GoldDestiny",1440,608) };
        augmentTracker.Observe(hits,1920);
        RefreshSuggestions();
        if (preferredAugment.Length==0 || !augmentTracker.Names.Contains(preferredAugment) ||
            suggestedBuys.Count!=0 || AugmentCarries("DA_SeraphimsStaff").Length==0 || Ready)
            throw new Exception("Augment suggestions before pinning");
        Snapshot(selector,"scouting-augs.png");
        ResetAugmentHud();
        if (preferredAugment.Length!=0 || suggestedBuys.Count==0) throw new Exception("Lost shop after augments");
        ResetTracking();
        ResetHud();
        DrawSelector();
    }

    Border SuggestionPanel()
    {
        var choices = labelMode ? options : augmentTracker.Names;
        string key = $"{levels.Level}/{detectedRound}/{string.Join(",",offers)}/{string.Join(",",choices)}";
        if (key!=suggestionKey)
        {
            suggestionKey = key;
            preferredAugment = BestAugment(choices) ?? "";
            var ordered = RankRoutes(preferredAugment).OrderByDescending(s=>s.Score).ToArray();
            suggestions = ordered.DistinctBy(s=>UnitName(s.Route.Carry)).Take(2).ToArray();
            suggestedBuys.Clear();
            if (preferredAugment.Length==0)
                foreach (var unit in suggestions.SelectMany(s=>s.Buys).Select(id=>ShopName(UnitName(id))).Distinct().Take(3))
                    suggestedBuys.Add(unit);
        }
        selector.Width = suggestionsFolded ? 150 : 292;
        var column = new StackPanel();
        var header = new DockPanel();
        var fold = ButtonText(suggestionsFolded ? "+" : "−","Thu gọn hoặc mở gợi ý",()=>{suggestionsFolded=!suggestionsFolded; DrawSelector();});
        fold.Width=25;
        DockPanel.SetDock(fold,Dock.Right);
        header.Children.Add(fold);
        if (!suggestionsFolded)
        {
            var all = ButtonText("Tất cả ↗","Mở thư viện đội hình",OpenMainComps);
            all.Margin = new Thickness(0,0,5,0);
            DockPanel.SetDock(all,Dock.Right);
            header.Children.Add(all);
            if (exploring)
            {
                var resume=ButtonText("Bài ghim","Quay lại đội hình đã ghim · Alt + Q",Toggle);
                resume.Margin=new Thickness(0,0,4,0);
                DockPanel.SetDock(resume,Dock.Right);
                header.Children.Add(resume);
            }
        }
        string level = levels.Level>0 && !suggestionsFolded && !exploring ? $"  ·  Cấp {levels.Level}" : "";
        var title=ShortText("Gợi ý đội hình"+level,13,Gold,true);
        title.VerticalAlignment=VerticalAlignment.Center;
        header.Children.Add(title);
        column.Children.Add(header);
        if (!suggestionsFolded)
        {
            if (preferredAugment.Length>0)
            {
                var aug = data.GetProperty("augs").GetProperty(preferredAugment);
                var line = new DockPanel { Margin=new Thickness(0,5,0,0) };
                line.Children.Add(PreviewIcon(preferredAugment,aug,23));
                var choice=ShortText("Ưu tiên "+aug.GetProperty("n").GetString(),12,Amber,true);
                choice.VerticalAlignment=VerticalAlignment.Center;
                choice.ToolTip=choice.Text;
                line.Children.Add(choice);
                column.Children.Add(line);
            }
            foreach (var pick in suggestions)
            {
                var route = pick.Route;
                var row = new DockPanel { Margin=new Thickness(0,6,0,0) };
                var pin = ButtonText("Ghim","Theo dõi "+route.Name,()=>ChooseComp(route.Id));
                pin.Width=53;
                pin.VerticalAlignment=VerticalAlignment.Center;
                DockPanel.SetDock(pin,Dock.Right);
                row.Children.Add(pin);
                var tier = Tag(route.Tier,19);
                tier.Margin=new Thickness(0,0,4,0);
                row.Children.Add(tier);
                row.Children.Add(PreviewIcon(route.Carry,data.GetProperty("units").GetProperty(route.Carry),29));
                var text=new StackPanel { Margin=new Thickness(4,0,3,0) };
                var name = ShortText(route.Name,12.5,White,true);
                name.ToolTip=route.Name;
                text.Children.Add(name);
                var names=pick.Buys.Select(UnitName).Where(n=>suggestedBuys.Contains(ShopName(n))).Distinct().ToArray();
                string detail = names.Length>0 ? "Bắt "+string.Join(", ",names) :
                    route.Style.Replace("lvl ","Reroll cấp ").Replace("Fast ","Lên cấp ");
                var note=ShortText(detail,11.5,names.Length>0 ? Amber : Muted);
                note.ToolTip=detail;
                text.Children.Add(note);
                text.Cursor=System.Windows.Input.Cursors.Hand;
                text.MouseLeftButtonDown+=(_,e)=>{e.Handled=true;menuOpen=true;ResetAugmentHud();PreviewComp(route.Id);};
                row.Children.Add(text);
                column.Children.Add(row);
            }
        }
        return Tile(column,"#EC101923","#405363",9,8);
    }
}
