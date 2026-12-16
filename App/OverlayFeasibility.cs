namespace TftDesk;

sealed partial class OverlayManager
{
    // A shop slot is a possible purchase. Never count it as a second owned champion.
    enum Source { Missing, Shop, Purchased, Bench, Field }
    sealed record Evidence(string Id,Source Where,int Stars,bool Current,bool Core,int Credit,bool Unverified);
    sealed record Assessment(Route Route,int Percent,int Priority,int Level,Evidence[] Units,string[] Buys,
        int Now,int Final,bool NeedsAugment)
    {
        public int Count(Source source)=>Units.Count(u=>u.Where==source);
    }

    readonly List<string> watchList=[];
    Assessment[] suggestions=[];
    string bestRoute="";
    readonly Dictionary<string,string> shopKeys=[];
    string ShopKey(string id)
    {
        if(!shopKeys.TryGetValue(id,out var name))shopKeys[id]=name=ShopName(UnitName(id));
        return name;
    }

    Assessment Assess(Route route,Dictionary<string,int> stock,Dictionary<string,FieldTracker.Track> seen)
    {
        int level=levels.Level>0 && route.Boards.Count>0
            ?route.Boards.Keys.MinBy(l=>Math.Abs(l-levels.Level)):0;
        var current=level>0?route.Boards[level]:route.Core;
        if(current.Length==0){current=route.Core;level=0;}
        int Weight(string id)=>id==route.Carry?2:1;
        var candidates=new List<(string Id,int Priority)>();
        var units=current.Union(route.Core).Select(id=>
        {
            bool now=current.Contains(id),core=route.Core.Contains(id);
            bool owned=HasUnit(id);
            int stars=owned?Math.Max(1,confirmedStars.GetValueOrDefault(id)):0;
            int quantity=stock.GetValueOrDefault(ShopKey(id));
            seen.TryGetValue(id,out var track);
            var source=!owned ? (quantity>0?Source.Shop:Source.Missing) :
                track==null?Source.Purchased:track.Position.Bench?Source.Bench:Source.Field;
            int target=route.Triples.Contains(id)?3:2;
            int credit=source switch
            {
                Source.Field=>100, Source.Bench=>90, Source.Purchased=>75, Source.Shop=>40,_=>0
            };
            // Only the strongest evidence for each distinct unit contributes to coverage.
            if(owned && stars<target)credit-=stars==1?10:5;
            if(quantity>0 && stars<target)
            {
                int value=(id==route.Carry?12:0)+(now?8:0)+(core?4:0)+(owned?0:6)+Math.Min(2,quantity-1);
                candidates.Add((id,value));
            }
            return new Evidence(id,source,stars,now,core,credit,track is {Verified:false});
        }).ToArray();

        double Coverage(IEnumerable<Evidence> group)
        {
            int weight=0,total=0;
            foreach(var unit in group)
            {
                weight+=Weight(unit.Id);
                total+=Weight(unit.Id)*unit.Credit;
            }
            return weight==0?0:(double)total/weight;
        }
        double nowScore=Coverage(units.Where(u=>u.Current));
        double finalScore=Coverage(units.Where(u=>u.Core));
        int percent=(int)Math.Round(.70*nowScore+.30*finalScore,MidpointRounding.AwayFromZero);
        int priority=percent+3*RankPoints(route.Tier);
        bool conditional=route.Hero!=null || route.Conditional;
        var buys=candidates.OrderByDescending(c=>c.Priority).Select(c=>c.Id).Take(2).ToArray();
        return new(route,percent,priority,level,units,buys,(int)Math.Round(nowScore),(int)Math.Round(finalScore),conditional);
    }

    void UpdateWatchList()
    {
        var stock=offers.CountBy(n=>n).ToDictionary();
        var seen=field.Known.Where(t=>HasUnit(t.Unit!)).GroupBy(t=>t.Unit!)
            .ToDictionary(g=>g.Key,g=>g.OrderBy(x=>x.Position.Bench).ThenByDescending(x=>x.Verified).First());
        bool choosing=preferredAugment.Length>0;
        var eligible=routes.Where(r=>RankPoints(r.Tier)>=3 &&
            (watchList.Contains(r.Id) || r.Hero==null&&!r.Conditional ||
             choosing && r.Hero==preferredAugment)).Select(r=>Assess(r,stock,seen)).ToArray();
        int Fit(Assessment a)=>a.Route.Affinity.GetValueOrDefault(preferredAugment);
        var ranked=eligible.Where(a=>!a.NeedsAugment || choosing && a.Route.Hero==preferredAugment)
            .OrderByDescending(a=>choosing && a.Route.Hero==preferredAugment)
            .ThenByDescending(a=>choosing && Fit(a)>0)
            .ThenByDescending(a=>a.Percent>0)
            .ThenByDescending(a=>a.Priority+(choosing?Fit(a)*3:0))
            .ThenByDescending(a=>RankPoints(a.Route.Tier)).ThenByDescending(a=>a.Percent)
            .ThenByDescending(a=>a.Buys.Length).DistinctBy(a=>a.Route.Carry).ToArray();

        // Append recommendations in discovery order. The score and actions can change
        // while the card, its variant and its place in the list remain accessible.
        var byId=eligible.ToDictionary(a=>a.Route.Id);
        watchList.RemoveAll(id=>!byId.ContainsKey(id));
        bool initial=watchList.Count==0;
        foreach(var a in ranked.Take(2))
        {
            if(!initial && !choosing && a.Percent==0 && a.Buys.Length==0)continue;
            if(!watchList.Contains(a.Route.Id))watchList.Add(a.Route.Id);
        }
        suggestions=watchList.Select(id=>byId[id]).ToArray();
        bestRoute=ranked.FirstOrDefault()?.Route.Id??"";
        suggestedBuys.Clear();
        if(!choosing)
        {
            foreach(var key in suggestions.Where(s=>!s.NeedsAugment).OrderByDescending(s=>s.Priority)
                .SelectMany(s=>s.Buys).Select(ShopKey).Distinct().Take(3))suggestedBuys.Add(key);
        }
    }
}
