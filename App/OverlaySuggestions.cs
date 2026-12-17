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
        Dictionary<string,int> Affinity,HashSet<string> Triples);
    sealed record Suggestion(Route Route, string[] Buys, int Score);
    Route[] routes = [];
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
        shopKeys.Clear();
        routes = data.GetProperty("comps").EnumerateArray().Where(c=>library.ContainsKey(c.GetProperty("id").GetString()!)).Select(c =>
        {
            string id = c.GetProperty("id").GetString()!, style = c.GetProperty("style").GetString()!;
            var guide = library[id];
            var core = c.GetProperty("ids").EnumerateArray().Select(u=>u.GetString()!).ToArray();
            var boards = guide.GetProperty("boards").EnumerateArray().ToDictionary(b=>b.GetProperty("lv").GetInt32(),
                b=>b.GetProperty("cells").EnumerateArray().Where(cell=>cell.ValueKind==JsonValueKind.Object).Select(UnitId).ToArray());
            var affinity = guide.GetProperty("affinity").EnumerateObject().ToDictionary(a=>a.Name,a=>a.Value.GetInt32());
            return new Route(id,c.GetProperty("n").GetString()!,c.GetProperty("tier").GetString()!,
                guide.TryGetProperty("carry",out var carry) ? carry.GetString()! : core[0],
                c.GetProperty("hero").GetString(),c.GetProperty("situational").GetBoolean(),style,core,boards,affinity,
                guide.GetProperty("targets").EnumerateArray().Select(t=>t.GetString()!).ToHashSet());
        }).ToArray();
    }

    void ClearSuggestions()
    {
        offers = [];
        suggestions = [];
        watchList.Clear();
        bestRoute="";
        scoutingOffset=0;
        watchPanel=null;
        cardViews.Clear();
        watchRows=null;
        liveFaces=null;
        watchDecision=null;
        rosterSummary=rosterCaption=watchLegend=null;
        ResetOfferFilter();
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
        var stock = Scouting ? offers.CountBy(n=>n).ToDictionary() : [];
        foreach (var route in routes)
        {
            bool unlock = route.Hero == augment;
            int fit = route.Affinity.GetValueOrDefault(augment);
            if (augment.Length==0 ? route.Hero!=null || route.Conditional || RankPoints(route.Tier)<3 : fit==0) continue;
            int score = RankPoints(route.Tier)*2 + fit*3 + (unlock ? 12 : 0);
            if (Scouting) score += route.Core.Sum(unit=>confirmedStars.GetValueOrDefault(unit)*(unit==route.Carry ? 4 : 2));
            if (stock.Count==0) { yield return new(route,[],score); continue; }
            var weights = new Dictionary<string,(string Id,int Points)>();
            void Add(string unit,int points)
            {
                var key = ShopName(UnitName(unit));
                if (!stock.ContainsKey(key) || confirmedStars.GetValueOrDefault(unit)>=3) return;
                if (weights.TryGetValue(key,out var old)) points += old.Points;
                weights[key]=(unit,points);
            }
            foreach (var unit in route.Core) Add(unit,unit==route.Carry ? 6 : 3);
            if (levels.Level>0 && route.Boards.TryGetValue(levels.Level,out var current))
                foreach (var unit in current) Add(unit,4);
            var buys = weights.OrderByDescending(x=>x.Value.Points+stock[x.Key]-1).Take(2).ToArray();
            score += buys.Sum(u=>u.Value.Points+Math.Min(stock[u.Key]-1,2));
            yield return new(route,buys.Select(u=>u.Value.Id).ToArray(),score);
        }
    }

    IEnumerable<Suggestion> RankedAugmentRoutes(string augment) => RankRoutes(augment)
        .OrderByDescending(s=>!Scouting && Ready && s.Route.Id==comp)
        .ThenByDescending(s=>s.Score).DistinctBy(s=>UnitName(s.Route.Carry)).Take(2);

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
        TestAugmentBadges("open");
        AcceptLevel(3); AcceptLevel(3);
        AcceptRound(14); AcceptRound(14);
        ObserveOffers(["varus","gnar","katarina","lux","annie"]);
        if (Ready || levels.Level!=3 || detectedRound!=14 || suggestedBuys.Count is 0 or >3 ||
            !suggestedBuys.IsSubsetOf(offers) || suggestions.Any(s=>s.Route.Conditional))
            throw new Exception("Shop advice before pinning");
        Snapshot(selector,"scouting.png");
        TestWatchList();
        var previous=offers;
        ObserveOffers(["ashe","ashe","annie"]);
        if (!suggestedBuys.Contains("ashe") || !suggestedBuys.IsSubsetOf(offers))
            throw new Exception("Shop refresh kept stale suggestions");
        ObserveOffers(previous);
        var savedRoutes=watchList.ToArray();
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
        if(!savedRoutes.SequenceEqual(watchList.Take(savedRoutes.Length)))throw new Exception("Augments replaced tracked suggestions");
        ResetTracking();
        ResetHud();
        DrawSelector();
        if(suggestions.Length!=2 || suggestions.Any(s=>s.Percent!=0))throw new Exception("Suggestions crossed game boundary");
    }

    Border SuggestionPanel()
    {
        var choices = labelMode ? options : augmentTracker.Names;
        string key = $"{levels.Level}/{detectedRound}/{string.Join(",",offers)}/{string.Join(",",choices)}";
        if (key!=suggestionKey)
        {
            suggestionKey = key;
            preferredAugment = BestAugment(choices) ?? "";
            UpdateWatchList();
        }
        string shape=$"{levels.Level}/{suggestionsFolded}/{exploring}/{preferredAugment}/{frame.Height<900}";
        double width=suggestionsFolded ? 155 : 348;
        if(selector.Width!=width)selector.Width=width;
        if(watchPanel!=null && shape==watchShape)
        {
            if(!suggestionsFolded)UpdateWatchCards();
            return watchPanel;
        }
        watchShape=shape;
        cardViews.Clear();
        watchRows=null;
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
            AddWatchCards(column);
        }
        return watchPanel=Tile(column,"#F5101923","#405363",9,8);
    }
}
