using System.Text.Json;
using J=System.Text.Json.JsonElement;
using Microsoft.Data.Sqlite;

namespace TftDesk;
sealed partial class OverlayManager
{
    readonly Scan goldScan=new();
    int goldRound;
    int? priorGold;
    long roundStarted,lastDecision;
    string liveDecision="";

    void ResetGold()
    {
        goldRound=0;
        goldScan.Next=0;
        priorGold=null;
        roundStarted=lastDecision=0;
        ResetSkillSignals();
    }

    static int? ReadGold(LevelReader.HudWord[][] words)
    {
        int? gold=null;
        foreach(var line in words)
            foreach(var word in line)
            {
                if(word.Text.Length is <1 or >3 || !word.Text.All(char.IsAsciiDigit))continue;
                if(gold!=null || !int.TryParse(word.Text,out int value) || value>250)return null;
                gold=value;
            }
        return gold;
    }
    static (int X,int Y,int W,int H) GoldBox(int w,int h)=>
        (w/2-h*45/1200,h*978/1200,h*94/1200,h*36/1200);

    void PollMatchReview(int w,int h)
    {
        long now=Environment.TickCount64;
        if(Archive.Current is not {} game || !InMatch || now<nextSample)return;
        nextSample=now+1450;
        int round=detectedRound;
        var row=game.At(round);
        if(row!=null && !carouselOpen && !augmentTracker.Active && !labelMode && !progressMenu.IsVisible)
        {
            if(goldRound!=round){goldRound=round;priorGold=null;roundStarted=now;goldScan.Next=0;}
            // Prefer settled observations near the start of the round. Combat and
            // unit deaths must not replace a better view of the planning board.
            int age=(int)((now-roundStarted)/1000);
            if(!tightMemory && age<=27 && w>=h && h>=560)
            {
                var box=GoldBox(w,h);
                StartScan(goldScan,w,h,1500,async (window,ocr)=>
                    ReadGold(await ocr.ReadRegion(window,box.X,box.Y,box.W,box.H,h<900?4:3)),gold=>
                {
                    if(Archive.Current!=game || detectedRound!=round || carouselOpen || augmentTracker.Active)return;
                    if(gold is int wallet && gold==priorGold)
                    {
                        row.Gold=wallet;
                        row.GoldPeak=Math.Max(row.GoldPeak??0,wallet);
                    }
                    priorGold=gold;
                });
            }
            if(age<=26 || row.Board==null)RecordRound(game,row,now);
            if(age>=2 && now-lastDecision>=3800)
            {
                string text=Decision(game,row);
                if(text!=liveDecision)
                {
                    liveDecision=text;
                    lastDecision=now;
                    if(visible && Ready){tipLayout=default;DrawTips();}
                    else if(Scouting)UpdateWatchCards();
                }
            }
        }
        if(now>=nextSave || lastRecordedRound!=round)
        {
            nextSave=now+20000;
            lastRecordedRound=round;
            try{Archive.Save();}
            catch(Exception e) when(e is SqliteException or System.IO.IOException){Program.Log(e);}
        }
    }

    void RecordRound(GameReview game,ReviewRound row,long now)
    {
        bool tracking=Ready && !Scouting && library.ContainsKey(comp);
        row.Samples++;
        int? observedLevel=automatic && levels.Level>0?levels.Level:null;
        if(row.Level!=observedLevel || row.Guide!=(tracking?comp:""))
        {
            row.Target=row.Matched=row.Needed=null;
            row.Missing=[];
            row.Guide="";
        }
        row.Level=observedLevel;
        if(tracking)
        {
            row.Guide=game.Guide=comp;
            if(!tockers && hasRoute)
            {
                var step=Steps.EnumerateArray().LastOrDefault(s=>s.GetArrayLength()>2 && RoundCode(s[0].GetString()!)<=row.Round);
                if(step.ValueKind==JsonValueKind.Array && step[2].GetInt32()>0)row.Target=step[2].GetInt32();
            }
        }
        if(lastReadAt==0 || now-lastReadAt>1800)return;
        var fieldUnits=field.Visible.Where(t=>!t.Position.Bench).ToArray();
        if(fieldUnits.Length==0 || fieldUnits.Length>12 || row.Level is {} lv && fieldUnits.Length>lv+1)return;
        int count=fieldUnits.Count(t=>t.Unit!=null);
        if(row.Board!=null && (fieldUnits.Length<row.Board || count<row.Units.Length))return;
        row.Board=fieldUnits.Length;
        row.Bench=field.Visible.Count(t=>t.Position.Bench);
        ReviewUnit Snapshot(FieldTracker.Track t)=>new(t.Unit!,
            confirmedStars.GetValueOrDefault(t.Unit!),t.Gear,!t.Verified);
        row.Units=fieldUnits.Where(t=>t.Unit!=null).OrderBy(t=>t.Position.X).Select(Snapshot).ToArray();
        row.Waiting=field.Visible.Where(t=>t.Position.Bench && t.Unit!=null)
            .OrderBy(t=>t.Position.X).Take(9).Select(Snapshot).ToArray();
        row.Inferred=row.Units.Count(u=>u.Inferred);
        var units=data.GetProperty("units");
        row.Front=row.Units.Count(u=>
        {
            string role=units.GetProperty(u.Id).GetProperty("role").GetString()??"";
            return role.Contains("Tank") || role.Contains("Fighter");
        });
        row.DamageUnits=row.Units.Count(u=>!units.GetProperty(u.Id).GetProperty("role").GetString()!.Contains("Tank"));
        row.GearFit=row.GearChecked=0;
        var items=data.GetProperty("items");
        var template=tracking?Boards.EnumerateArray().FirstOrDefault(b=>b.GetProperty("lv").GetInt32()==row.Level):default;
        foreach(var owner in row.Units)
        {
            foreach(string id in owner.Items)
            {
                if(!items.TryGetProperty(id,out var item) || item.GetProperty("group").GetString()!="Trang bị hoàn chỉnh")continue;
                var champion=units.GetProperty(owner.Id);
                var cell=template.ValueKind==JsonValueKind.Object?template.GetProperty("cells").EnumerateArray()
                    .FirstOrDefault(c=>c.ValueKind==JsonValueKind.Object && UnitId(c)==owner.Id):default;
                if(!champion.TryGetProperty("popular",out var popular) || popular.GetArrayLength()==0)continue;
                row.GearChecked++;
                if(popular.EnumerateArray().Any(k=>k.GetString()==id) ||
                   cell.ValueKind==JsonValueKind.Object && cell.GetProperty("items").EnumerateArray().Any(k=>k.GetString()==id) ||
                   champion.TryGetProperty("flex",out var choices) && choices.ValueKind==JsonValueKind.Object &&
                   choices.TryGetProperty("normal",out var opts) && opts.EnumerateArray().Any(k=>k.GetProperty("id").GetString()==id))
                    row.GearFit++;
            }
        }
        row.Upgraded=row.Units.Count(u=>u.Stars>=2);
        row.Parts=rack.Where(s=>s.StartsWith("DA_Component_")).Take(10).ToArray();
        row.Worn=fieldUnits.Sum(t=>t.Gear.Count(s=>!s.StartsWith("DA_Component_")));
        row.Matched=row.Needed=null;
        row.Missing=[];
        if(tracking && row.Level is {} level)
        {
            var board=template;
            if(board.ValueKind==JsonValueKind.Object)
            {
                var planned=board.GetProperty("cells").EnumerateArray().Where(c=>c.ValueKind==JsonValueKind.Object).Select(UnitId).ToHashSet();
                row.Missing=planned.Except(row.Units.Select(u=>u.Id)).ToArray();
                row.Matched=planned.Count-row.Missing.Length;
                row.Needed=planned.Count;
            }
        }
        foreach(var unit in row.Units)game.Stars[unit.Id]=Math.Max(unit.Stars,game.Stars.GetValueOrDefault(unit.Id));
    }

    static bool Reliable(ReviewRound row)=>row.Board>=3 && row.Level>=3 &&
        row.Board>=row.Level-1 && row.Units.Length>=Math.Ceiling(row.Board.Value*.8);

    string Decision(GameReview game,ReviewRound row)
    {
        row.Pivot=null;
        row.Advice="";
        var previous=game.Rounds.LastOrDefault(r=>r.Round<row.Round && r.Round>=row.Round-6 && r.Samples>=2 &&
            (game.Trial || r.Round%10 is not (4 or 7)));
        string Choose(string text){row.Advice=text;return text;}
        if(row.Round<21 || !game.Trial && row.Round%10 is 4 or 7)return "";
        int? loss=previous?.HpPercent-row.HpPercent;
        bool danger=!game.Trial && previous!=null && (row.Round==previous.Round+1 ||
            row.Round%10==5 && row.Round==previous.Round+2) && loss<=35 &&
            loss>=(row.Round<30?6:row.Round<40?8:row.Round<50?10:12);
        if(Reliable(row) && row.Front==0)
        {
            var tank=row.Waiting.Select(u=>u.Id)
                .FirstOrDefault(id=>data.GetProperty("units").GetProperty(id).GetProperty("role").GetString()!.Contains("Tank"));
            return Choose(tank!=null?$"Đưa {UnitName(tank)} từ hàng chờ lên tuyến trước.":"Chưa thấy tướng đỡ đòn. Ưu tiên một Đỡ Đòn hoặc Đấu Sĩ.");
        }
        if(row.Parts.Length>=4 && previous?.Parts.Length>=4)
        {
            string[] parts=row.Parts;
            var items=data.GetProperty("items");
            if(Ready && !Scouting && LiveGear() is {ValueKind:JsonValueKind.Array} craft &&
                craft[4].GetProperty("ready").GetBoolean())
                return Choose($"Tồn {parts.Length} mảnh. Ghép {items.GetProperty(craft[2].GetString()!).GetProperty("n").GetString()} cho {UnitName(craft[3].GetString()!)}.");
            return Choose($"Còn {parts.Length} mảnh qua hai vòng. Kiểm tra đồ dùng được cho tuyến trước.");
        }
        if(danger)
        {
            if(Reliable(row) && row.Level>row.Board && row.Bench>0)
                return Choose($"Vừa mất khoảng {loss}% máu. Kiểm tra ô trống và đưa quân dự bị mạnh nhất lên sân.");
            if(Reliable(row) && row.Waiting.FirstOrDefault(u=>u.Stars>=2 && row.Units.All(t=>t.Id!=u.Id)) is {} sub)
                return Choose($"Vừa mất khoảng {loss}% máu. Thử dùng {UnitName(sub.Id)} {sub.Stars}★ đang chờ để giữ máu.");
            return Choose($"Vừa mất khoảng {loss}% máu. So lại vị trí chủ lực và ưu tiên nâng sân trước khi tích tiếp.");
        }
        if(row.Target is {} target && row.Level is {} level && level<target)
        {
            string money=row.Gold is {} g?$" · {g} vàng":"";
            return Choose($"Cấp {level}/{target}{money}. Nếu sân ổn, ưu tiên kinh nghiệm trước khi roll.");
        }
        if(Reliable(row) && row.Matched<row.Needed && row.Waiting.FirstOrDefault(u=>row.Missing.Contains(u.Id)) is {} held)
            return Choose($"{UnitName(held.Id)} đang ở hàng chờ và khớp khung cấp {row.Level}. So sao và trang bị trước khi thay quân.");
        if(Reliable(row) && previous!=null && Reliable(previous) && row.Guide.Length>0 &&
            row.Guide==previous.Guide && row.Matched*2<row.Needed && previous.Matched*2<previous.Needed &&
            row.Level is {} current && current>=5)
        {
            var actual=row.Units.Select(u=>u.Id).ToHashSet();
            var options=routes.Where(r=>!r.Conditional && r.Hero==null && RankPoints(r.Tier)>=3 &&
                r.Id!=row.Guide && r.Boards.ContainsKey(current))
                .Select(r=>(Route:r,Keep:r.Boards[current].Distinct().Count(actual.Contains)))
                .Where(x=>x.Keep>=row.Matched+2 && x.Keep>=current*.6)
                .OrderByDescending(x=>x.Keep).ThenByDescending(x=>RankPoints(x.Route.Tier)).ToArray();
            if(options.Length>0)
            {
                var alternative=options[0];
                row.Pivot=alternative.Route.Id;
                return Choose($"Hai vòng thiếu khung. Xem hướng {UnitName(alternative.Route.Carry)} ({alternative.Route.Tier}), giữ {alternative.Keep}/{current} tướng.");
            }
        }
        if(!game.Trial && row.HpPercent is not <35 && row.Gold is >=18 and <50 && row.Gold%10>=8)
        {
            int gold=row.Gold.Value,limit=gold/10*10+10;
            return Choose($"{gold} vàng · Thiếu {limit-gold} để chạm {limit}. Nếu sân ổn, hoãn roll một vòng.");
        }
        string goal=game.Focus switch
        {
            "economy" when !game.Trial && row.Round<=41 && row.HpPercent is not <35 && row.Gold is {} wallet=>
                $"Mốc luyện { (row.Round<25?10:row.Round<32?20:row.Round<35?30:40) } vàng · Đang có {wallet}. Chừa tiền lãi nếu sân ổn.",
            "def" when !game.Trial && row.HpPercent is {} hp=>
                $"Còn khoảng {hp}% máu. Tập trung sát thương để hạ sớm một mục tiêu, nhất là khi đánh chuỗi thua.",
            "items" when row.Round>=25 && row.Parts.Length>2=>$"Còn {row.Parts.Length} mảnh. Thử ghép sớm một món phòng thủ.",
            "board" or "front" when Reliable(row) && row.Level>=6 && row.Front<2=>"Xây sân · Tìm thêm một tướng chống chịu.",
            "flex" or "plan" when Reliable(row) && row.Upgraded>0=>$"Flex · Giữ {row.Upgraded} quân đã nâng sao đến khi có tướng thay và người nhận đồ.",
            "tempo" or "stars" when row.GoldPeak-row.Gold>=10=>$"Vừa giảm {row.GoldPeak-row.Gold} vàng. Kiểm tra nâng cấp có thể đưa lên sân trước khi roll tiếp.",
            _=>""
        };
        if(goal.Length>0)return Choose(goal);
        if(Ready && !Scouting && hasRoute && !game.Trial)
        {
            var next=Steps.EnumerateArray().FirstOrDefault(s=>s.GetArrayLength()>2 && RoundCode(s[0].GetString()!)>row.Round && s[2].GetInt32()>row.Level);
            if(next.ValueKind==JsonValueKind.Array)return Choose($"Mốc {next[0].GetString()} · Lên cấp {next[2].GetInt32()} theo giáo án.");
        }
        return "";
    }
}
