using Bar = TftDesk.ItemVision.Bar;
using Reading = TftDesk.ItemVision.Reading;

namespace TftDesk;

sealed partial class OverlayManager
{
    void TestWatchList()
    {
        var original=offers;
        var start=watchList.ToArray();
        var pick=suggestions.First(s=>s.Buys.Length>0 && s.Units.Any(u=>u.Current&&u.Where==Source.Shop));
        var initialCard=cardViews[pick.Route.Id].Card;
        var initialRoot=selector.Content;
        string id=pick.Units.First(u=>u.Current&&u.Where==Source.Shop).Id;
        string key=ShopKey(id);
        Assessment Card()=>suggestions.Single(a=>a.Route.Id==pick.Route.Id);
        Evidence Match()=>Card().Units.Single(u=>u.Id==id);
        void CheckKept()
        {
            if(!start.SequenceEqual(watchList.Take(start.Length)) || watchList.Count!=watchList.Distinct().Count() ||
                suggestions.Any(s=>RankPoints(s.Route.Tier)<3 || s.Percent is <0 or >100))
                throw new Exception("A suggested route disappeared, moved, or was duplicated");
        }
        ObserveOffers([key]);
        int inShop=Card().Percent;
        ObserveOffers([key,key]);
        if(Card().Percent!=inShop || Match().Where!=Source.Shop || HasUnit(id))
            throw new Exception("Duplicate shop copies counted as ownership");
        ObserveOffers([key]);
        ObserveEquipment(new Reading([],[]));
        ObserveUnits(new(){[id]=1});
        int purchased=Card().Percent;
        if(purchased<=inShop || Match().Where!=Source.Purchased || offers.Contains(key) || suggestedBuys.Contains(key))
            throw new Exception("Buying a suggested champion failed to increase readiness");
        Snapshot(selector,"scouting-purchase.png");
        CheckKept();
        var bar=new Bar(471,784,[]);
        ObserveEquipment(new Reading([],[bar]));ObserveEquipment(new Reading([],[bar]));
        int waiting=Card().Percent;
        if(waiting<=purchased || Match().Where!=Source.Bench)throw new Exception("Bench not counted");
        Snapshot(selector,"scouting-bench.png");
        var board=bar with {Y=478};
        ObserveEquipment(new Reading([],[board]));
        if(Card().Percent<=waiting || Match().Where!=Source.Field)
            throw new Exception("Moving a unit to the field did not update readiness");
        int onField=Card().Percent;
        if(!(onField>waiting && waiting>purchased && purchased>inShop))throw new Exception("Invalid credit order");
        System.IO.File.WriteAllText(System.IO.Path.Combine(Program.Root,"scouting-evidence.txt"),
            $"{pick.Route.Name} / {UnitName(id)}: shop {inShop}% -> purchase {purchased}% -> bench {waiting}% -> field {onField}%");
        var second=pick.Units.First(u=>u.Current && u.Id!=id).Id;
        ObserveUnits(new(){[second]=1});
        var extra=bar with {X=776};
        ObserveEquipment(new Reading([],[board,extra]));ObserveEquipment(new Reading([],[board,extra]));
        var third=pick.Units.First(u=>u.Current && u.Id!=id && u.Id!=second).Id;
        ObserveOffers([ShopKey(third)]);
        if(Card().Count(Source.Field)!=1 || Card().Count(Source.Bench)!=1 || Card().Count(Source.Shop)!=1 ||
            !Card().Buys.Contains(third))throw new Exception("Combined field, bench and shop signals were lost");
        Snapshot(selector,"scouting-combined.png");
        if(!ReferenceEquals(initialRoot,selector.Content)||!ReferenceEquals(initialCard,cardViews[pick.Route.Id].Card) ||
            cardViews[pick.Route.Id].Score.Text!=Card().Percent+"%" || !cardViews[pick.Route.Id].Counts.Text.Contains("Chờ 1"))
            throw new Exception("Scouting cards lost in-place updates");
        SetUnitStars(second,0);
        ObserveEquipment(new Reading([],[board]));
        ObserveOffers(original);
        if(Card().Units.Count(u=>u.Id==id)!=1 || Match().Where!=Source.Field)
            throw new Exception("Counted a field unit again in shop");
        ObserveUnits(new(){[id]=3});
        if(Card().Buys.Contains(id))throw new Exception("Recommended buying a completed unit");
        Snapshot(selector,"scouting-bought.png");
        ShowScoutRoster();
        Snapshot(progressMenu,"scouting-roster.png");
        CloseProgress();
        ObserveOffers([]);ObserveOffers([]);ObserveOffers([]);
        if(suggestedBuys.Count!=0 || Match().Where!=Source.Field)throw new Exception("Empty shop removed field evidence");
        suggestionsFolded=true;DrawSelector();
        suggestionsFolded=false;DrawSelector();
        menuOpen=true;PreviewComp(pick.Route.Id);CloseSelector();
        CheckKept();
        SetUnitStars(id,0);
        if(Card().Percent!=0 || HasUnit(id))throw new Exception("Sale still counted");
        CheckKept();
        ResetProgress();
        ObserveEquipment(new Reading([],[]));
        ObserveEquipment(new Reading([],[bar]));
        ObserveUnits(new(){[id]=1});
        ObserveEquipment(new Reading([],[bar]));
        if(Match().Where!=Source.Bench)throw new Exception("Missed delayed purchase");
        SetUnitStars(id,0);
        ResetProgress();
        ObserveOffers(original);
    }
}
