namespace TftDesk;

sealed partial class OverlayManager
{
    int hpRound,hpReads,shopTargetRound;
    int? lastMeter;
    string[] lastFullShop=[];
    readonly Dictionary<string,int> normalCosts=[];
    readonly int[] poolByCost=new int[6],wantedByCost=new int[6];
    readonly HashSet<string> targetNames=[];

    void ResetSkillSignals()
    {
        hpRound=hpReads=shopTargetRound=0;
        lastMeter=null;
        lastFullShop=[];
        normalCosts.Clear();
        Array.Clear(poolByCost);
        targetNames.Clear();
    }
    bool NeedHealth(int round)=>!tightMemory && round>=21 && round==goldRound &&
        Archive.Current is {Trial:false} g && g.Find(round) is {HpPercent:null} &&
        Environment.TickCount64-roundStarted is >=1200 and <=22000;

    void ObserveHealth(int round,int? hp)
    {
        if(Archive.Current is not {Trial:false} game || game.Find(round) is not {HpPercent:null} row)return;
        if(hpRound!=round || !hp.HasValue || !lastMeter.HasValue || Math.Abs(hp.Value-lastMeter.Value)>1)
        {
            hpRound=round;
            hpReads=0;
            lastMeter=hp;
        }
        if(hp!=null && ++hpReads>=3)row.HpPercent=lastMeter;
    }

    // Condition on the observed cost of each slot. We do not know the opponents'
    // holdings, custom shop odds or the size of the actual shared champion pool.
    void LoadCostPools()
    {
        if(normalCosts.Count!=0)return;
        var groups=data.GetProperty("units").EnumerateObject().GroupBy(u=>ShopKey(u.Name));
        foreach(var group in groups)
        {
            if(group.Count()!=1)continue;
            var u=group.First().Value;
            int cost=u.GetProperty("cost").GetInt32();
            if(cost is <1 or >5 || u.TryGetProperty("unlock",out var rule) && !string.IsNullOrEmpty(rule.GetString()))continue;
            normalCosts[group.Key]=cost;
            poolByCost[cost]++;
        }
    }
    void CountShop(GameReview game,int round,string[] names)
    {
        if(game.Trial || round<21 || names.Length!=5 || lastFullShop.SequenceEqual(names))return;
        lastFullShop=names;
        if(round%10==4 || game.At(round) is not {} row || row.Shops>=60)return;
        LoadCostPools();
        if(shopTargetRound!=round)
        {
            shopTargetRound=round;
            targetNames.Clear();
            Array.Clear(wantedByCost);
            // Freeze the target list before counting any offers. A purchase or
            // a pin prompted by this very shop cannot increase its luck score.
            var prior=game.Rounds.LastOrDefault(r=>r.Round<round && r.Round>=round-6 && r.Samples>=2 && r.Round%10!=4);
            if(prior==null)return;
            var route=routes.FirstOrDefault(r=>r.Id==prior.Guide);
            IEnumerable<string> wanted=route!=null && prior.Level is int level && route.Boards.TryGetValue(level,out var board)
                ?board.Where(id=>!prior.Units.Any(u=>u.Id==id && u.Stars>=(route.Triples.Contains(id)?3:2)))
                :prior.Units.Where(u=>u.Stars==1).Select(u=>u.Id);
            if(row.Shops==0)
                row.ShopTargets=wanted.Distinct().Where(id=>normalCosts.ContainsKey(ShopKey(id))).Take(12).ToArray();
            foreach(string id in row.ShopTargets)
            {
                if(!data.GetProperty("units").TryGetProperty(id,out _))continue;
                var key=ShopKey(id);
                if(normalCosts.TryGetValue(key,out int cost) && targetNames.Add(key))wantedByCost[cost]++;
            }
        }
        if(targetNames.Count==0)return;
        row.Shops++;
        foreach(string key in names)
        {
            if(!normalCosts.TryGetValue(key,out int cost) || wantedByCost[cost]==0)continue;
            double p=(double)wantedByCost[cost]/poolByCost[cost];
            if(p>=1)continue;
            row.ShopSlots++;
            if(targetNames.Contains(key))row.ShopHits++;
            row.ShopExpected+=p;
            row.ShopVariance+=p*(1-p);
        }
    }
}
