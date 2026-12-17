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
        lastReadAt=600;
        RecordRound(game,row,700);
        if(row.Board!=4 || row.Bench!=1 || row.Waiting.Single().Id!=ids[4] || row.Upgraded!=1 ||
            row.Worn!=1 || !Reliable(row) || !Decision(game,row).Contains("Amumu"))
            throw new Exception("Field and bench snapshot or defensive substitution failed");
        row.Front=1;
        row.Gold=23;
        if(!Decision(game,row).Contains("30 vàng"))throw new Exception("Missing practice goal");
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

    // --smoke uses a separate database and a scripted game, never the real log.
    internal GameReview TestMatchReports()
    {
        TestRoundSignals();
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
        if(!probe.InGame || probe.UnitUpdates.GetValueOrDefault("DA_Yorick19")!=2)throw new Exception("Game or actor missed");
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
            row.Gold=code<25?10:code==32?8:code<36?23:36;
            row.Parts=Enumerable.Repeat("DA_Component_NeedlesslyLargeRod",code>=25 && code<42?5:1).ToArray();
            row.Worn=1;
            row.Units=team.Take(level).Select((id,i)=>new ReviewUnit(id,i<level-3?2:1,
                i==0?["DA_JeweledGauntlet"]:[],false)).ToArray();
            foreach(var u in row.Units)game.Stars[u.Id]=u.Stars;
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
        archive.Edit(key,4,false);
        archive.Edit(key,9,false);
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
