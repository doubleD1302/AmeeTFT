using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using J = System.Text.Json.JsonElement;
using Slot = (string Unit, string Target, int Copy);

namespace TftDesk;

sealed partial class OverlayManager
{
    ItemVision? itemVision;
    readonly Scan itemScan = new();
    readonly FieldTracker field=new();
    string[] rack = [], pendingRack = [];
    Dictionary<Slot,string> readGear=[];
    HashSet<Slot> observedGear = [];
    readonly HashSet<Slot> ignoredGear = [];
    long lastReadAt;

    void ClearEquipment()
    {
        rack = pendingRack = [];
        observedGear.Clear();
        readGear.Clear();
        ignoredGear.Clear();
        field.Clear();
        rosterFingerprint=null;
        gearView=false;
        lastReadAt=itemScan.Next=0;
    }

    void PollEquipment(int w,int h)
    {
        if (!(Scouting || visible && Ready || Archive.Current!=null) || labelMode || carouselOpen || augmentTracker.Active ||
            itemVision is not {} vision || w<h || w>5120 || h>2880 || progressMenu.IsVisible) return;
        int top=h/6, width=w*9/10, height=h*77/100-top;
        int round=detectedRound;
        bool health=NeedHealth(round);
        StartScan<ItemVision.Reading?>(itemScan,w,h,420,(window,reader) =>
        {
            var pixels=reader.CaptureVisible(window,0,top,width,height);
            return Task.FromResult(pixels==null?null:vision.Read(pixels,width,top,h,health));
        }, sample =>
        {
            if (sample!=null && (Scouting || visible && Ready || Archive.Current!=null) && !labelMode && !carouselOpen &&
                !augmentTracker.Active && !progressMenu.IsVisible)
            {
                ObserveEquipment(sample);
                if(health && detectedRound==round)ObserveHealth(round,sample.HpPercent);
            }
        });
    }

    void ObserveEquipment(ItemVision.Reading sample)
    {
        lastReadAt=Environment.TickCount64;
        bool changed=field.Observe(sample.Bars,lastReadAt);
        if(!sample.Rack.SequenceEqual(rack) && sample.Rack.SequenceEqual(pendingRack))
        {
            rack=sample.Rack;
            changed=true;
        }
        pendingRack=sample.Rack;
        if(!changed)return;
        var known=field.Known.OrderBy(t=>t.Unit).ThenBy(t=>t.Position.Bench)
            .Select(t=>$"{t.Unit}:{t.Position.Bench}:{t.Verified}:"+string.Join(",",t.Gear));
        string fingerprint=string.Join("|",known);
        if(!Scouting)fingerprint+="/"+string.Join(",",rack)+"/"+string.Join("|",field.Visible
            .Where(t=>t.Unit==null && t.Gear.Length>0).Select(t=>string.Join(",",t.Gear)));
        if(fingerprint==rosterFingerprint)
        {
            if(Scouting)UpdateRosterSummary();
            return;
        }
        rosterFingerprint=fingerprint;
        ignoredGear.RemoveWhere(slot=>!field.GearFor(slot.Unit).Contains(slot.Target));
        tipLayout=default;
        if(visible && Ready)DrawPanel();
        else if(Scouting){suggestionKey="";RefreshSuggestions();}
    }
    string? rosterFingerprint;

    string[] Equipped(string id)
    {
        var items=field.GearFor(id).ToList();
        var manual=confirmedItems.Where(x=>x.Key.Unit==id).Select(x=>x.Value).ToArray();
        foreach(string gear in manual)items.Remove(gear);
        return manual.Concat(items).Take(3).ToArray();
    }

    bool HasUnit(string id)=>confirmedStars.TryGetValue(id,out var stars)?stars>0:
        field.Known.Any(t=>t.Unit==id)||confirmedItems.Keys.Any(k=>k.Unit==id);

    // Reserve exact matches first, including duplicate copies, then compatible substitutions.
    // Never mark a slot complete on the strength of an unrelated health bar.
    Dictionary<Slot,string> MatchGear(IEnumerable<J> cells)
    {
        var result=new Dictionary<Slot,string>();
        foreach(var cell in cells.Where(c=>c.ValueKind==JsonValueKind.Object).DistinctBy(UnitId))
        {
            var id=UnitId(cell);
            var remaining=field.GearFor(id).ToList();
            if(remaining.Count==0)continue;
            foreach(var pair in confirmedItems.Where(x=>x.Key.Unit==id))remaining.Remove(pair.Value);
            var targets=cell.GetProperty("items").EnumerateArray().Select((x,i)=>ItemSlot(cell,x.GetString()!,i)).ToArray();
            foreach(bool exact in new[]{true,false})
                foreach(var slot in targets)
                {
                    if(remaining.Count==0)break;
                    if(confirmedItems.ContainsKey(slot)||result.ContainsKey(slot))continue;
                    if(ignoredGear.Contains(slot)){if(exact)remaining.Remove(slot.Target);continue;}
                    var item=exact?slot.Target:EquippableOptions(new HoverTarget(cell,slot.Target)).Skip(1).FirstOrDefault(remaining.Contains);
                    if(item!=null&&remaining.Remove(item))result[slot]=item;
                }
        }
        return result;
    }
    HashSet<Slot> SeenSlots(IEnumerable<J> cells)=>MatchGear(cells).Keys.ToHashSet();

    string ItemStatus(HoverTarget target)
    {
        var slot=ItemSlot(target.Cell,target.Item!,target.Slot);
        return confirmedItems.ContainsKey(slot)?"Đã xác nhận · "+UnitName(slot.Unit):
            observedGear.Contains(slot)?"Đang cầm · "+UnitName(slot.Unit):
            rack.Contains(slot.Target)?"Có trong kho":"Theo giáo án";
    }

    static bool InRack(string[] pieces,string a,string b) =>
        pieces.Contains(a) && (a==b ? pieces.Count(x=>x==a)>=2 : pieces.Contains(b));

    void BindWearer()
    {
        if(progressMenu.IsVisible){CloseProgress();return;}
        if(!GetCursorPos(out var pt)||!ScreenToClient(gameWindow,ref pt)||!GetClientRect(gameWindow,out var rect)||rect.B<1)return;
        var x=pt.X*1200.0/rect.B;
        var y=pt.Y*1200.0/rect.B;
        var hit=field.Visible.Where(t=>Math.Abs(t.Position.X-x)<=65 && y>=t.Position.Y-18 && y<=t.Position.Y+122)
            .OrderBy(t=>Math.Abs(t.Position.X-x)+Math.Abs(t.Position.Y+25-y)).FirstOrDefault();
        if(hit==null||Environment.TickCount64-lastReadAt>2500)
        {
            var note=new StackPanel();
            note.Children.Add(Txt("Chưa thấy thanh máu",14,Amber,true));
            note.Children.Add(Txt("Trỏ vào thanh máu xanh, đợi một nhịp rồi nhấn Alt + D.",12,Secondary));
            note.Children.Add(ButtonText("Đóng","Alt + D",CloseProgress));
            ShowProgress(note,frame.Left+frame.Width*pt.X/rect.R,frame.Top+frame.Height*pt.Y/rect.B);
            return;
        }
        OpenWearer(hit,frame.Left+frame.Width*pt.X/rect.R+12,frame.Top+frame.Height*pt.Y/rect.B-50);
    }

    void OpenWearer(FieldTracker.Track hit,double left,double top)
    {
        var at=hit.Position;
        var body=new StackPanel();
        body.Children.Add(Txt(at.Bench?"Hàng chờ · Chọn tướng":"Trên sân · Chọn tướng",14,Gold,true));
        if(hit.Gear.Length>0)AddItemRow(body,"Đã đọc",hit.Gear);
        else body.Children.Add(Txt("Chưa thấy biểu tượng đồ.",12,Secondary));
        var units=data.GetProperty("units");
        var preferred=Scouting?suggestions.SelectMany(s=>s.Units.Select(u=>u.Id)):
            Current.GetProperty("cells").EnumerateArray().Where(c=>c.ValueKind==JsonValueKind.Object).Select(UnitId);
        var names=confirmedStars.Where(x=>x.Value>0).Select(x=>x.Key)
            .Concat(preferred)
            .Concat(units.EnumerateObject().Select(p=>p.Name).OrderBy(UnitName)).Distinct().ToArray();
        var choices=new WrapPanel();
        void Pick(string? unit)
        {
            field.Assign(hit,unit,Environment.TickCount64);
            if(unit!=null && confirmedStars.GetValueOrDefault(unit)<1)confirmedStars[unit]=1;
            RefreshProgress();
        }
        foreach(string id in names)
        {
            var face=Control(PreviewIcon(id,units.GetProperty(id),30),UnitName(id),()=>Pick(id),id==hit.Unit);
            face.Margin=new Thickness(1);face.Padding=new Thickness(3);
            choices.Children.Add(face);
        }
        body.Children.Add(new ScrollViewer{Content=choices,Height=176,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        body.Children.Add(ButtonText("Bỏ liên kết","Giữ nhóm đồ chưa rõ chủ",()=>Pick(null)));
        body.Children.Add(ButtonText("Đóng","Alt + D",CloseProgress));
        ShowProgress(body,left,top);
    }

    J LiveGear(Formation? plan=null)
    {
        var items=data.GetProperty("items");
        var units=data.GetProperty("units");
        string Name(string id)=>items.GetProperty(id).GetProperty("n").GetString()!;
        var cells=Current.GetProperty("cells").EnumerateArray().Where(c=>c.ValueKind==JsonValueKind.Object).ToList();
        string? carry=pinned.TryGetProperty("damage",out var damage)?damage.GetString():null;
        plan??=ArrangeRoster();
        if(plan.Template)return default;
        var owned=plan.Places.Keys;
        // Include temporary holders outside the level template.
        foreach(var id in owned.Where(id=>!cells.Any(c=>UnitId(c)==id)))
            cells.Add(JsonSerializer.SerializeToElement(new {u=id,items=units.GetProperty(id).GetProperty("popular")}));
        var matches=MatchGear(cells);
        int best=int.MinValue;
        J chosen=default;
        foreach(var cell in cells)
        {
            string owner=UnitId(cell);
            if(!owned.Contains(owner))continue;
            bool tank=IsFront(owner);
            var slots=cell.GetProperty("items").EnumerateArray().Select((v,i)=>ItemSlot(cell,v.GetString()!,i)).ToArray();
            var equipped=Equipped(owner);
            var held=equipped.Where(id=>id.StartsWith("DA_Component_")).ToArray();
            for(int i=0;i<slots.Length;i++)
            {
                var slot=slots[i];
                if(confirmedItems.ContainsKey(slot)||matches.ContainsKey(slot))continue;
                foreach(var key in EquippableOptions(new HoverTarget(cell,slot.Target,i)).Distinct())
                {
                    if(!items.TryGetProperty(key,out var item))continue;
                    if(field.Visible.Any(t=>t.Unit==null&&t.Gear.Contains(key)))continue;
                    bool substitute=key!=slot.Target;
                    if(substitute&&equipped.Contains(key))continue;
                    bool available=rack.Contains(key);
                    var recipe=Recipe(item);
                    string? missing=null,attached=null,partner=null;
                    bool ready=false;
                    if(recipe is [var a,var b])
                    {
                        attached=held.FirstOrDefault(part=>part==a||part==b);
                        if(attached!=null)
                        {
                            partner=attached==a?b:a;
                            ready=rack.Contains(partner);
                            if(!ready)missing=partner;
                        }
                        else
                        {
                            ready=InRack(rack,a,b);
                            if(!ready)missing=rack.Contains(a)?b:rack.Contains(b)?a:null;
                        }
                    }
                    if(equipped.Length>=3 || held.Length>0)
                    {
                        if(attached==null)continue;
                        available=false;
                    }
                    if(substitute&&!available&&!ready||!available&&!ready&&missing==null)continue;
                    int score=(available?120:ready?100:32)+(attached!=null?14:0)+
                        (owner==carry?17:tank?10:5)+confirmedStars.GetValueOrDefault(owner)*3-
                        i*2-equipped.Length*4-(substitute?9:0);
                    if(score<=best)continue;
                    best=score;
                    string who=UnitName(owner),what=Name(key);
                    string brief=available?$"Trong kho · {who}":ready?$"Ghép ngay · {who}":$"Thiếu {Name(missing!)}";
                    string text=available?$"{who} còn {3-equipped.Length} ô. Kho có sẵn {what}.":
                        attached!=null?$"{who} đã cầm {Name(attached)}. {(ready?"Trong kho có":"Còn thiếu")} {Name(partner!)} để hoàn tất {what}.":
                        ready?$"{Name(recipe[0])} + {Name(recipe[1])} → {what} cho {who}.":
                        $"Kho có {Name(missing==recipe[0]?recipe[1]:recipe[0])}. Thêm {Name(missing!)} để ghép {what} cho {who}.";
                    if(substitute)text+=$" Thay {Name(slot.Target)} trong mẫu.";
                    chosen=JsonSerializer.SerializeToElement(new object[]{"Trang bị",text,key,owner,new{brief,available,ready,attached,partner,missing,substitute}});
                }
            }
        }
        return chosen;
    }
}
