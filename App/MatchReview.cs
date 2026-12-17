using System.Text.Json;
using Microsoft.Data.Sqlite;
using System.Windows;
using J=System.Text.Json.JsonElement;

namespace TftDesk;

// Only aggregate observations from the user's own client. No image, player
// identifier, raw log line, or shop history is written to the review archive.
sealed class GameReview
{
    public string Id {get;set;}="";
    public string Patch {get;set;}="";
    public bool Trial {get;set;}
    public DateTimeOffset Started {get;set;}
    public DateTimeOffset? Ended {get;set;}
    public int? Placement {get;set;}
    public string Guide {get;set;}="";
    public string Focus {get;set;}="";
    public Dictionary<string,int> Stars {get;set;}=[];
    public List<ReviewRound> Rounds {get;set;}=[];
    public ReviewRound? Find(int round)=>Rounds.Find(r=>r.Round==round);
    public ReviewRound? At(int round)
    {
        if(round<11 || round>99 || round%10==0)return null;
        if(Rounds.Count>0 && Rounds[^1].Round>round)return null;
        if(Rounds.Count>0 && Rounds[^1].Round==round)return Rounds[^1];
        if(Rounds.Count>=80)return null;
        var r=new ReviewRound{Round=round};
        Rounds.Add(r);
        return r;
    }
}

sealed class ReviewRound
{
    public int Round {get;set;}
    public int? Level {get;set;}
    public int? Gold {get;set;}
    public int? GoldPeak {get;set;}
    public int? CarryGold {get;set;}
    public List<BalanceReading> Balances {get;set;}=[];
    public int WalletChecks {get;set;}
    public int LastWalletSecond {get;set;}
    public RoundCorrection? Correction {get;set;}
    public int? HpPercent {get;set;}
    public int? HpCorrection {get;set;}
    public int Shops {get;set;}
    public int ShopSlots {get;set;}
    public int ShopHits {get;set;}
    public double ShopExpected {get;set;}
    public double ShopVariance {get;set;}
    public string[] ShopTargets {get;set;}=[];
    public int? Target {get;set;}
    public string Guide {get;set;}="";
    public int Samples {get;set;}
    public int? Board {get;set;}
    public int? Bench {get;set;}
    public ReviewUnit[] Waiting {get;set;}=[];
    public string[] Missing {get;set;}=[];
    public int? Front {get;set;}
    public int? Upgraded {get;set;}
    public int? Matched {get;set;}
    public int? Needed {get;set;}
    public int Inferred {get;set;}
    public int? Worn {get;set;}
    public int? DamageUnits {get;set;}
    public int? GearFit {get;set;}
    public int? GearChecked {get;set;}
    public string[] Parts {get;set;}=[];
    public ReviewUnit[] Units {get;set;}=[];
    public List<string> Upgrades {get;set;}=[];
    public List<StarEvent> StarEvents {get;set;}=[];
    public string Advice {get;set;}="";
    public string? Pivot {get;set;}
}
sealed record ReviewUnit(string Id,int Stars,string[] Items,bool Inferred);
sealed record BalanceReading(int Second,int Gold,bool Gap);
sealed record StarEvent(string Id,int Stars);
sealed record RoundCorrection(int? Opening,int? Received,int? Spent,int? Closing,int? Limit,int? Paid,int? Remaining)
{
    public bool Valid =>
        Limit is null or 0 or 5 or 7 or 10 && Paid is null or >=0 and <=10 &&
        Remaining is null or >=0 and <=100 &&
        (Opening==null && Received==null && Spent==null && Closing==null ||
         Opening is >=0 and <=999 && Received is >=0 and <=999 && Spent is >=0 and <=999 &&
         Closing is >=0 and <=999 && Opening+Received-Spent==Closing);
}

sealed class MatchArchive(Storage store)
{
    static readonly JsonSerializerOptions json=new(JsonSerializerDefaults.Web);
    public GameReview? Current {get;private set;}
    public J History()=>store.Read("completedGames");
    static bool HasId(J value,string id)=>value.ValueKind==JsonValueKind.Object &&
        value.TryGetProperty("id",out var key) && key.GetString()==id;
    public void Start(string key,bool trial,string patch)
    {
        if(Current?.Id==key)return;
        var prior=store.Read("recording");
        Current=HasId(prior,key)?prior.Deserialize<GameReview>(json):null;
        if(Current!=null)return;
        var profile=store.Read("profile");
        string goal=profile.TryGetProperty("reviewFocus",out var focus) && focus.ValueKind==JsonValueKind.String?focus.GetString()!:"";
        Current=new(){Id=key,Trial=trial,Patch=patch,Started=DateTimeOffset.UtcNow,Focus=goal};
    }
    public void Save()
    {
        if(Current!=null)store.Save("recording",JsonSerializer.Serialize(Current,json));
    }
    public GameReview? Complete(string key)
    {
        if(Current?.Id!=key)return null;
        var game=Current;
        var stored=History();
        var list=stored.ValueKind==JsonValueKind.Array?stored.EnumerateArray().ToList():[];
        if(list.Any(g=>HasId(g,key))){Current=null;return null;}
        game.Ended=DateTimeOffset.UtcNow;
        list.Insert(0,JsonSerializer.SerializeToElement(game,json));
        store.Save("completedGames",JsonSerializer.Serialize(list.Take(20)));
        Current=null;
        store.Save("recording","{}");
        return game;
    }
    public void Edit(string id,int? place,bool remove,J health=default,J amendment=default)
    {
        var history=History();
        if(history.ValueKind!=JsonValueKind.Array || place is <1 or >8)return;
        var list=history.EnumerateArray().ToList();
        int index=list.FindIndex(g=>HasId(g,id));
        if(index<0)return;
        if(remove)list.RemoveAt(index);
        else
        {
            var row=list[index].Deserialize<GameReview>(json)!;
            if(!row.Trial)row.Placement=place;
            if(amendment.ValueKind==JsonValueKind.Object && amendment.TryGetProperty("round",out var key) &&
               key.TryGetInt32(out int code) && row.Find(code) is {} entry && amendment.TryGetProperty("values",out var values))
            {
                var edit=values.Deserialize<RoundCorrection>(json);
                if(edit!=null && !edit.Valid)return;
                entry.Correction=edit;
            }
            if(!row.Trial && health.ValueKind==JsonValueKind.Object)
                foreach(var round in row.Rounds)
                    if(health.TryGetProperty(round.Round.ToString(),out var value))
                    {
                        if(value.ValueKind==JsonValueKind.Null)round.HpCorrection=null;
                        else if(value.ValueKind==JsonValueKind.Number && value.TryGetInt32(out int hp) && hp is >=1 and <=100)
                            round.HpCorrection=hp;
                    }
            list[index]=JsonSerializer.SerializeToElement(row,json);
        }
        store.Save("completedGames",JsonSerializer.Serialize(list));
    }
}

sealed partial class Shell
{
    string? pendingReview;
    public void CompletedGame(GameReview game)
    {
        pendingReview=game.Id;
        ShowPendingReview();
    }
    void ShowPendingReview()
    {
        if(!BrowserReady || pendingReview==null || smoke)return;
        var id=pendingReview;
        pendingReview=null;
        var profile=store.Read("profile");
        bool open=!overlays.InMatch && (!profile.TryGetProperty("autoReview",out var flag)||flag.ValueKind!=JsonValueKind.False);
        if(open)
        {
            WindowState=WindowState.Maximized;
            UpdateBrowserMemory(this,EventArgs.Empty);
            if(!Activate()){Topmost=true;Topmost=false;}
        }
        Post(new{type="matchFinished",gameId=id,open,history=overlays.Archive.History()});
    }
}

sealed partial class OverlayManager
{
    internal MatchArchive Archive {get;}
    long nextSample,nextSave,backgroundRead;
    string? writtenKey;
    int lastRecordedRound;
    // A lobby exit alone can be a disconnect. Only a matching results marker
    // can finish a recording started while we observed this match.
    void ReviewLifecycle()
    {
        try
        {
            if(presence.InGame && Archive.Current?.Id!=presence.MatchKey)
            {
                Archive.Start(presence.MatchKey,presence.Tockers,data.GetProperty("meta").GetProperty("patch").GetString()??"");
                nextSample=nextSave=lastRecordedRound=0;
                ResetGold();
                liveDecision="";
            }
            if(!presence.InGame && presence.CompletedKey is {} key && Archive.Current?.Id==key && writtenKey!=key)
            {
                var finished=Archive.Complete(key);
                writtenKey=key;
                if(finished!=null)shell.CompletedGame(finished);
                liveDecision="";
            }
        }
        catch(Exception e) when(e is SqliteException or JsonException or System.IO.IOException)
        {
            Program.Log(e);
        }
    }
}
