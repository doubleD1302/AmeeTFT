namespace TftDesk;

// Keep changes, not a screenshot or a string of every frame. Two stable HUD
// readings are required. A lost window or a missed round starts a new segment.
sealed class WalletTracker
{
    int? candidate,previous;
    long lastSample,lastConfirmed;
    int repeats,candidateRound,previousRound;
    internal void Observe(ReviewRound row,int? wallet,long now,int second)
    {
        if(wallet is null or <0 or >250 || now-lastSample>1750 || candidateRound!=row.Round || candidate!=wallet)
            repeats=0;
        candidate=wallet;
        candidateRound=row.Round;
        lastSample=now;
        if(wallet is not int amount || amount is <0 or >250)return;
        bool contiguous=previous!=null && now-lastConfirmed<=4200 &&
            (previousRound==row.Round || previousRound+1==row.Round ||
             previousRound%10==7 && row.Round%10==1 && previousRound+4==row.Round);
        int required=contiguous && Math.Abs(previous!.Value-amount)>20?3:2;
        if(++repeats<required)return;
        var points=row.Balances;
        if(points.Count==0 && contiguous && previousRound!=row.Round)row.CarryGold=previous;
        if(points.Count==0 || !contiguous || points[^1].Gold!=amount)
        {
            var point=new BalanceReading(second,amount,points.Count>0 && !contiguous);
            if(points.Count<96)points.Add(point);
            else points[^1]=point with {Gap=true};
        }
        row.Gold=amount;
        row.GoldPeak=Math.Max(row.GoldPeak??0,amount);
        row.WalletChecks++;
        row.LastWalletSecond=second;
        previous=amount;
        previousRound=row.Round;
        lastConfirmed=now;
    }
}

sealed partial class OverlayManager
{
    WalletTracker walletLog=new();

    void RecordStarEvents(ReviewRound row,IEnumerable<StarEvent> events)
    {
        var units=data.GetProperty("units");
        foreach(var ev in events)
        {
            if(row.StarEvents.Count>=32 || !units.TryGetProperty(ev.Id,out _) || row.StarEvents.Contains(ev))continue;
            row.StarEvents.Add(ev);
            if(!row.Upgrades.Contains(ev.Id))row.Upgrades.Add(ev.Id);
        }
    }

    void PollWallet(GameReview game,ReviewRound row,int w,int h)
    {
        if(tightMemory || w<h || h<560 || roundCandidate!=0)return;
        int round=row.Round;
        var box=GoldBox(w,h);
        // ReadRegion hashes the small digit strip and reuses the OCR result
        // while it is unchanged. Keep the shared scanner free during combat.
        int interval=Environment.TickCount64-roundStarted<30000?360:720;
        StartScan(goldScan,w,h,interval,async (window,ocr)=>
            ReadGold(await ocr.ReadRegion(window,box.X,box.Y,box.W,box.H,h<900?4:3)),gold=>
        {
            if(Archive.Current!=game || detectedRound!=round || roundCandidate!=0 || carouselOpen ||
                augmentTracker.Active || progressMenu.IsVisible || labelMode)return;
            long now=Environment.TickCount64;
            int second=(int)((now-roundStarted)/1000);
            walletLog.Observe(row,gold,now,second);
        });
    }
}
