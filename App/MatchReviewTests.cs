using System.IO;

namespace TftDesk;

sealed partial class OverlayManager
{
    void TestRoundSignals()
    {
        var game=new GameReview{Focus="economy"};
        var row=game.At(32)!;
        ResetProgress();
        ResetTracking();
        automatic=true;
        for(int i=0;i<4;i++)levels.Observe(4);
        ItemVision.Bar[] bars=[new(420,435,["DA_JeweledGauntlet"]),new(540,435,[]),
            new(660,435,[]),new(780,435,[]),new(700,785,[])];
        field.Observe(bars,100);
        field.Observe(bars,600);
        int iUnit=0;
        string[] ids=["DA_Ashe19","DA_Lulu19","DA_Syndra19","DA_Ziggs19","DA_Amumu19"];
        foreach(var t in field.Visible)field.Assign(t,ids[iUnit++]);
        confirmedStars[ids[0]]=2;
        confirmedStars["DA_Syndra19"]=1;
        lastReadAt=600;
        RecordRound(game,row,700);
        if(row.Board!=4 || row.Bench!=1 || row.Waiting.Single().Id!=ids[4] || row.Upgraded!=1 ||
            row.Worn!=1 || !Reliable(row) || !Decision(game,row).Contains("Amumu"))
            throw new Exception("Field and bench snapshot or defensive substitution failed");
        row.Front=1;
        row.Gold=23;
        if(!Decision(game,row).Contains("30 vàng"))throw new Exception("Missing practice goal");
        ResetSkillSignals();
        row.HpPercent=80;
        row.Samples=4;
        var next=game.At(33)!;
        next.HpPercent=70;
        if(!Decision(game,next).Contains("mất khoảng 10%"))throw new Exception("Damage warning");
        var names=new[]{"DA_Syndra19","DA_Annie19","DA_Yorick19","DA_Taric19","DA_Amumu19"}.Select(ShopKey).ToArray();
        CountShop(game,33,names[..4]);
        CountShop(game,33,names);
        CountShop(game,33,names);
        if(next.Shops!=1 || next.ShopTargets.Length==0 || next.ShopExpected<=0 || next.ShopHits!=1)
            throw new Exception($"Shop filter {next.Shops}/{next.ShopHits} {string.Join(',',next.ShopTargets)}");
        CountShop(game,33,names.Reverse().ToArray());
        if(next.Shops!=2 || next.ShopHits!=2)throw new Exception("Changed shop missed");
        var candidate=routes.First(r=>!r.Conditional && r.Hero==null && RankPoints(r.Tier)>=3 && r.Boards.ContainsKey(6));
        foreach(int code in new[]{35,36})
        {
            var r=game.At(code)!;
            r.Guide="other";
            r.Samples=4;
            r.Board=r.Level=r.Needed=6;
            r.Matched=1;
            r.Front=2;
            r.Units=candidate.Boards[6].Select(id=>new ReviewUnit(id,1,[],false)).ToArray();
            Decision(game,r);
            if(code==35 && r.Pivot!=null || code==36 && !routes.Any(x=>x.Id==r.Pivot && RankPoints(x.Tier)>=3 && !x.Conditional))
                throw new Exception("Pivot policy");
        }
        ResetProgress();
        ResetTracking();
    }

    static void TestMeter()
    {
        const int width=360;
        byte[] pixels=new byte[width*90*4];
        void Bar(int left,int n)
        {
            void Pixel(int x,int y,byte b,byte g,byte r)
            {
                int i=4*(y*width+left+x);
                pixels[i]=b;pixels[i+1]=g;pixels[i+2]=r;
            }
            for(int x=0;x<114;x++)
            {
                Pixel(x,26,104,110,112);
                Pixel(x,47,104,110,112);
            }
            for(int y=30;y<44;y++)
            {
                Pixel(117,y,104,110,112);
                for(int x=0;x<n;x++)Pixel(x,y,60,200,80);
            }
        }
        Bar(23,57);
        if(TacticianBar.Read(pixels,width,1200)!=50)throw new Exception("Half HP bar");
        Bar(190,98);
        if(TacticianBar.Read(pixels,width,1200)!=null)throw new Exception("Ambiguous HP meter");
        Array.Clear(pixels);
        if(TacticianBar.Read(pixels,width,1200)!=null)throw new Exception("Missing meter treated as zero");
    }

    static void TestWallet()
    {
        var tracker=new WalletTracker();
        var game=new GameReview();
        var row=game.At(21)!;
        tracker.Observe(row,29,100,0);
        if(row.Gold!=null)throw new Exception("Unstable first reading");
        tracker.Observe(row,29,500,0);
        tracker.Observe(row,89,900,1);
        tracker.Observe(row,89,1300,1);
        if(row.Gold!=29)throw new Exception("Short-lived large spike accepted");
        tracker.Observe(row,21,1700,1);
        tracker.Observe(row,21,2100,2);
        tracker.Observe(row,21,2500,2);
        if(row.Gold!=21 || row.GoldPeak!=29 || row.Balances.Count!=2)throw new Exception("Wallet sequence");
        var next=game.At(22)!;
        tracker.Observe(next,29,3000,0);
        tracker.Observe(next,29,3400,0);
        if(next.CarryGold!=21 || next.Balances[0].Gap)throw new Exception("Lost consecutive round income");
        tracker.Observe(next,15,11000,8);
        tracker.Observe(next,15,11400,8);
        if(!next.Balances[^1].Gap)throw new Exception("An unobserved interval was treated as spending");
        var skipped=game.At(25)!;
        tracker.Observe(skipped,27,12000,0);
        tracker.Observe(skipped,27,12400,0);
        if(skipped.CarryGold!=null)throw new Exception("Bridged missing rounds");
        for(int n=0;n<110;n++)
        {
            tracker.Observe(skipped,26+n%2,13000+800*n,n);
            tracker.Observe(skipped,26+n%2,13400+800*n,n);
        }
        if(skipped.Balances.Count!=96 || !skipped.Balances[^1].Gap)throw new Exception("Trace capacity");
    }

    // --smoke uses a separate database and a scripted game, never the real log.
    internal GameReview TestMatchReports()
    {
        TestRoundSignals();
        TestMeter();
        TestWallet();
        string log=Path.Combine(Program.Root,"end-review.log");
        var started=new DateTime(2026,12,16,15,5,30);
        var probe=new MatchPresence(log);
        void Append(string line)
        {
            File.AppendAllText(log,line+"\r\n");
            probe.Refresh(started);
        }
        File.WriteAllText(log,"Log file open, 12/16/26 15:05:40\r\n");
        Append("TFT: [Client] Entering LobbyState[ETFTLobbyState::InGame]");
        string key=probe.MatchKey;
        Append("TFT: [Client] TFTAudioEventSubsystem: [Audio.Event.VO.Unit.StarUp.2Star] Actor[BP_Yorick {DA_Yorick19}]");
        if(!probe.InGame || probe.UnitUpdates.GetValueOrDefault("DA_Yorick19")!=2 ||
            probe.StarEvents.Single()!=new StarEvent("DA_Yorick19",2))throw new Exception("Game or actor missed");
        store.Save("completedGames","[]");
        store.Save("recording","{}");
        var archive=new MatchArchive(store);
        archive.Start(key,false,"19.2");
        var game=archive.Current!;
        game.Guide=data.GetProperty("comps")[0].GetProperty("id").GetString()!;
        game.Focus="items";
        string[] team=["DA_Ashe19","DA_Yorick19","DA_Annie19","DA_Lulu19","DA_Taric19","DA_Zac19","DA_Ziggs19","DA_Syndra19"];
        foreach(int code in new[]{21,22,23,25,26,31,32,33,35,36,41,42,43,45,46,51,52,53})
        {
            var row=game.At(code)!;
            int level=code<25?4:code<33?5:code<36?6:code<45?7:8;
            row.Samples=5;
            row.Guide=game.Guide;
            row.Board=row.Needed=row.Level=level;
            row.Target=code==32?6:level;
            row.Bench=3;
            row.Waiting=[new ReviewUnit("DA_Amumu19",1,[],true),new ReviewUnit("DA_Alistar19",1,[],true)];
            row.Front=level>=6?2:1;
            row.Matched=level-1;
            row.Upgraded=level-3;
            int index=game.Rounds.Count-1;
            int[] balances=[13,17,22,25,32,37,29,31,38,41,44,25,31,23,30,18,13,6];
            int start=index==0?10:balances[index-1];
            int high=start+(code<25?6:code<30?8:9);
            row.Gold=balances[index];
            row.GoldPeak=high;
            row.WalletChecks=30;
            row.LastWalletSecond=41;
            row.Balances=[new(0,start,false),new(2,high,false),new(7,high-1,false),new(17,balances[index],false)];
            row.HpPercent=new[]{100,100,94,85,85,80,72,60,60,56,55,55,45,45,35,24,24,18}[game.Rounds.Count-1];
            row.ShopTargets=["DA_Syndra19","DA_Ziggs19"];
            row.Shops=2;
            row.ShopSlots=4;
            row.ShopExpected=.44;
            row.ShopVariance=.38;
            row.ShopHits=code%10<=3?1:0;
            row.DamageUnits=2;
            row.Parts=Enumerable.Repeat("DA_Component_NeedlesslyLargeRod",code>=25 && code<42?5:1).ToArray();
            row.Worn=1;
            row.Units=team.Take(level).Select((id,i)=>new ReviewUnit(id,i<level-3?2:1,
                i==0?["DA_JeweledGauntlet"]:[],false)).ToArray();
            foreach(var u in row.Units)game.Stars[u.Id]=u.Stars;
            if(code is 25 or 33 or 36 or 45)
                RecordStarEvents(row,[new(team[level-4],2)]);
            if(code==32)
            {
                row.Waiting[0]=row.Waiting[0] with {Stars=2,Inferred=false};
                RecordStarEvents(row,[new("DA_Amumu19",2)]);
            }
            Decision(game,row);
        }
        if(!game.Find(26)!.Advice.Contains("mảnh") || game.At(11)!=null)throw new Exception("Round decisions");
        archive.Save();
        archive=new MatchArchive(store);
        archive.Start(key,false,"19.2");
        if(archive.Current?.Rounds.Count!=game.Rounds.Count)throw new Exception("Could not resume the game");
        Append("TFT: [Standalone] Exiting LobbyState[ETFTLobbyState::InGame]");
        if(probe.InGame || probe.CompletedKey!=null)throw new Exception("Disconnect is not a result");
        Append("TFT: [Standalone] Entering LobbyState[ETFTLobbyState::EndOfGameInterstitial]");
        if(probe.CompletedKey!=key)throw new Exception("Results marker");
        var result=archive.Complete(key)??throw new Exception("Missing game");
        Append("TFT: [Standalone] Entering LobbyState[ETFTLobbyState::EndOfGameSummary]");
        if(archive.Complete(probe.CompletedKey!)!=null || archive.History().GetArrayLength()!=1)throw new Exception("Duplicate game");
        archive.Edit(key,4,false,System.Text.Json.JsonSerializer.SerializeToElement(new Dictionary<string,int>{{"22",98},{"32",-1}}));
        var saved=archive.History()[0].GetProperty("rounds");
        if(saved[1].GetProperty("hpCorrection").GetInt32()!=98 ||
            saved[6].GetProperty("hpCorrection").ValueKind!=System.Text.Json.JsonValueKind.Null)throw new Exception("HP correction");
        archive.Edit(key,9,false);
        archive.Edit(key,4,false,amendment:System.Text.Json.JsonSerializer.SerializeToElement(new {
            round=32,values=new{opening=37,received=9,spent=17,closing=29,limit=7,paid=3,remaining=60}}));
        archive.Edit(key,4,false,amendment:System.Text.Json.JsonSerializer.SerializeToElement(new {
            round=32,values=new{opening=37,received=9,spent=99,closing=29}}));
        var check=archive.History()[0].GetProperty("rounds")[6];
        if(check.GetProperty("correction").GetProperty("spent").GetInt32()!=17 ||
            check.GetProperty("starEvents")[0].GetProperty("stars").GetInt32()!=2)throw new Exception("Round corrections or promotions");
        archive.Edit(key,4,false,amendment:System.Text.Json.JsonSerializer.SerializeToElement(new {round=32,values=(object?)null}));
        if(archive.History()[0].GetProperty("placement").GetInt32()!=4)throw new Exception("Placement");
        var original=archive.History().GetRawText();
        for(int i=0;i<21;i++)
        {
            archive.Start("test"+i,true,"19.2");
            archive.Complete("test"+i);
        }
        if(archive.History().GetArrayLength()!=20)throw new Exception("History limit");
        archive.Edit("test20",null,true);
        if(archive.History().GetArrayLength()!=19)throw new Exception("Delete failed");
        store.Save("completedGames",original);
        return result;
    }
}
