using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Text.Json;
using J=System.Text.Json.JsonElement;

namespace TftDesk;

sealed partial class OverlayManager
{
    bool gearView;
    string? DamageId()=>pinned.TryGetProperty("damage",out var value)?value.GetString():null;
    bool IsFront(string id)=>id!=DamageId() &&
        data.GetProperty("units").GetProperty(id).GetProperty("role").GetString()!.Contains("Tank");

    string[] OwnedRoster()=>field.Known.Select(t=>t.Unit!)
        .Concat(confirmedStars.Keys).Concat(confirmedItems.Keys.Select(x=>x.Unit))
        .Distinct().Where(id=>HasUnit(id)&&data.GetProperty("units").TryGetProperty(id,out _)).ToArray();

    int RosterLevel=>levels.Level>0&&automatic?levels.Level:Current.GetProperty("lv").GetInt32();
    sealed record Formation(Dictionary<string,int> Places,string? Guard,string? Lead,bool Template,int Level,string Reason,string Traits="");
    Formation ArrangeRoster()
    {
        var units=data.GetProperty("units");
        var board=Current.GetProperty("cells").EnumerateArray().Select((cell,index)=>(cell,index))
            .Where(x=>x.cell.ValueKind==JsonValueKind.Object).DistinctBy(x=>UnitId(x.cell)).ToDictionary(x=>UnitId(x.cell),x=>x.index);
        int level=RosterLevel;
        var owned=OwnedRoster();
        if(owned.Length==0)return new(board,null,null,true,level,"Chưa xác nhận tướng · Alt + D trên thanh máu");
        var live=field.Known.Where(t=>!t.Position.Bench).Select(t=>t.Unit!).ToHashSet();
        var bench=field.Known.Where(t=>t.Position.Bench).Select(t=>t.Unit!).ToHashSet();
        var carry=DamageId();
        int Range(string id)=>units.GetProperty(id).GetProperty("rng").GetInt32();
        int Stars(string id)=>Math.Max(1,confirmedStars.GetValueOrDefault(id));
        int Strength(string id)=>
            (board.ContainsKey(id)?23:0)+Stars(id)*12+Equipped(id).Length*9+(id==carry?20:0)+
            units.GetProperty(id).GetProperty("cost").GetInt32();
        int Weight(string id)=>Strength(id)+(live.Contains(id)?200:bench.Contains(id)?0:14);
        int Slots(string id)=>id=="DA_BaronNashor19"?2:1;
        var traits=data.GetProperty("traits");
        var links=owned.ToDictionary(id=>id,id=>units.GetProperty(id).GetProperty("traits").EnumerateArray()
            .Select(t=>t.GetString()!).Concat(Equipped(id).Select(key=>data.GetProperty("items").GetProperty(key))
                .Where(it=>it.TryGetProperty("trait",out var trait)&&trait.ValueKind==JsonValueKind.String)
                .Select(it=>it.GetProperty("trait").GetString()!))
            .Distinct().Where(key=>traits.TryGetProperty(key,out var t) &&
                (!t.TryGetProperty("count",out var count)||count.GetString()=="stars")).ToArray());
        var counts=new Dictionary<string,int>();
        int Points(string id,string key)=>traits.GetProperty(key).TryGetProperty("count",out _)?Stars(id):1;
        bool Hits(string key,int before,int after)=>traits.GetProperty(key).GetProperty("steps").EnumerateArray()
            .Any(step=>step.GetInt32()>Math.Max(1,before)&&step.GetInt32()<=after);
        int ScoreUnit(string id)=>Weight(id)+links[id].Count(key=>Hits(key,counts.GetValueOrDefault(key),
            counts.GetValueOrDefault(key)+Points(id,key)))*16;
        var order=owned.OrderByDescending(Weight).ThenBy(id=>id,StringComparer.Ordinal).ToArray();
        var picked=new List<string>();
        int remaining=level;
        void Add(string id)
        {
            if(remaining<Slots(id)||picked.Contains(id))return;
            remaining-=Slots(id);picked.Add(id);
            foreach(var key in links[id])counts[key]=counts.GetValueOrDefault(key)+Points(id,key);
        }
        foreach(var id in order.Where(live.Contains))Add(id);
        // Keep a damage source and a frontline when filling gaps from recorded purchases.
        foreach(var role in new Func<string,bool>[] {id=>!IsFront(id), IsFront})
            if(!picked.Any(role)&&order.Where(role).Where(id=>Slots(id)<=remaining).OrderByDescending(ScoreUnit).FirstOrDefault() is {} extra)Add(extra);
        while(remaining>0 && order.Where(id=>!picked.Contains(id)&&Slots(id)<=remaining).OrderByDescending(ScoreUnit).FirstOrDefault() is {} next)
            Add(next);
        var lead=picked.Where(id=>!IsFront(id)).OrderByDescending(id=>Strength(id)+(Range(id)>2?10:0)).FirstOrDefault();
        var guard=picked.Where(IsFront).OrderByDescending(Strength).FirstOrDefault()
            ??picked.FirstOrDefault(id=>id!=lead&&Range(id)<=2);
        var places=new Dictionary<string,int>();
        int Side(string id)=>board.TryGetValue(id,out int pos)?pos%7:3;
        int Col(string id)=>places[id]%7;
        void Place(string id)
        {
            bool front=IsFront(id)||id==guard;
            bool ranged=Range(id)>2;
            bool primary=id==lead;
            int row=front?0:ranged?3:1;
            int col=Side(id);
            if(primary&&ranged&&col is >=2 and <=4)col=5;
            if(id==guard&&lead!=null&&places.ContainsKey(lead))col=Math.Clamp(Col(lead),2,4);
            double Score(int i)
            {
                int y=i/7,x=i%7;
                double cost=Math.Abs(y-row)*11+Math.Abs(x-col)*2;
                if(board.GetValueOrDefault(id,-1)==i)cost-=4;
                if(front)cost+=Math.Abs(x-3)*1.4;
                if(ranged&&!front&&!primary&&lead!=null&&places.TryGetValue(lead,out int dealer)&&
                    dealer/7==y&&Math.Abs(dealer%7-x)<2)cost+=9;
                return cost;
            }
            places[id]=Enumerable.Range(0,28).Where(i=>!places.ContainsValue(i)).MinBy(Score);
        }
        if(lead!=null)Place(lead);
        if(guard!=null)Place(guard);
        foreach(var id in picked.Where(id=>!places.ContainsKey(id)))Place(id);
        var names=counts.Where(pair=>Hits(pair.Key,0,pair.Value)).OrderByDescending(p=>p.Value).Take(2)
            .Select(pair=>$"{pair.Value} {traits.GetProperty(pair.Key).GetProperty("n").GetString()}");
        string reason=lead==null?"Chưa ghi nhận tướng gây sát thương.":
            guard==null?$"Để trống hàng đầu, {UnitName(lead)} sẽ bị nhắm trước. Ưu tiên thêm tướng chống chịu.":
            $"{UnitName(guard)} nhận đòn ở cột {Col(guard)+1}. "+(Range(lead)>2?
            $"Đặt {UnitName(lead)} ở hàng cuối, tầm đánh {Range(lead)} ô.":
            $"Cho {UnitName(lead)} vào sau một hàng để tránh bị đánh đầu tiên.");
        if(lead!=null && guard!=null && Range(lead)>2 &&
            picked.FirstOrDefault(id=>id!=lead && places[id]/7==3) is {} support)
            reason=$"Để {UnitName(guard)} nhận đòn trước. Tách {UnitName(support)} ở cột {Col(support)+1} và {UnitName(lead)} ở cột {Col(lead)+1} để tránh cùng trúng chiêu.";
        return new(places,guard,lead,false,level,reason,string.Join("  ·  ",names));
    }

    static TextBlock GuideLine(string text,double size,string color,bool bold=false)=>new()
    {
        Text=text,FontSize=size,Foreground=ColorOf(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
        TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap,VerticalAlignment=VerticalAlignment.Center,
        Margin=new Thickness(0,1,0,1)
    };
    static Border GuideBlock(UIElement child)=>new()
    {
        Child=child,Background=ColorOf("#192635"),CornerRadius=new CornerRadius(7),
        Padding=new Thickness(7,6,7,6),Margin=new Thickness(7,3,7,4)
    };

    FrameworkElement PositionCard(Formation plan)
    {
        int size=zoom?30:22;
        var grid=new Canvas {Width=size*7.5,Height=size*4,VerticalAlignment=VerticalAlignment.Center};
        for(int i=0;i<28;i++)
        {
            string? id=plan.Places.FirstOrDefault(k=>k.Value==i).Key;
            int row=i/7;
            string rim=id==plan.Lead&&id!=null?Amber:id==plan.Guard&&id!=null?Gold:"#486178";
            Border dot;
            if(id==null)dot=Tile(new Grid(),"#243445","#31465B",5);
            else
            {
                var pic=Icon(id,size-4);
                pic.Clip=new RectangleGeometry(new Rect(0,0,size-4,size-4),3,3);
                dot=Tile(pic,Surface,rim,5);
                dot.ToolTip=$"{UnitName(id)} · Hàng {row+1}, cột {i%7+1}"+(plan.Template?" · Mẫu":"\nChuột phải để sửa sao hoặc báo đã bán");
                if(!plan.Template)dot.MouseRightButtonDown+=(_,e)=>
                {
                    e.Handled=true;
                    var body=new StackPanel();
                    body.Children.Add(Txt(UnitName(id),15,Gold,true));
                    for(int stars=1;stars<=3;stars++)
                    {
                        int n=stars;
                        body.Children.Add(ButtonText($"{n} sao","Ghi nhận số sao",()=>SetUnitStars(id,n),confirmedStars.GetValueOrDefault(id)==n));
                    }
                    body.Children.Add(ButtonText("Đã bán hết","Bỏ tướng và trang bị đã ghi nhận",()=>SetUnitStars(id,0)));
                    body.Children.Add(ButtonText("Đóng","Giữ nguyên",CloseProgress));
                    ShowProgress(body,tips.Left-260,tips.Top);
                };
            }
            dot.Width=dot.Height=size-1;
            Canvas.SetLeft(dot,(i%7+row%2*.5)*size);Canvas.SetTop(dot,row*size);
            grid.Children.Add(dot);
        }
        var line=new DockPanel();
        line.Children.Add(grid);
        var copy=new StackPanel {Margin=new Thickness(9,0,0,0),VerticalAlignment=VerticalAlignment.Center};
        void Show(string? id,string tag,string color)
        {
            if(id==null)return;
            int pos=plan.Places[id];
            int stars=confirmedStars.GetValueOrDefault(id);
            copy.Children.Add(GuideLine(UnitName(id)+(stars>0?$"  {stars}★":""),zoom?15:13,color,true));
            copy.Children.Add(GuideLine($"{tag} · H{pos/7+1}  C{pos%7+1}",zoom?13:11.5,Muted));
        }
        if(plan.Template)
        {
            copy.Children.Add(GuideLine("Sơ đồ mẫu",14,White,true));
            copy.Children.Add(GuideLine("Chưa ghi nhận",12,Muted));
            copy.Children.Add(GuideLine("tướng của bạn",12,Muted));
        }
        else
        {
            Show(plan.Guard,"Chắn",Gold);
            Show(plan.Lead,"Đánh",Amber);
            if(plan.Guard==null)copy.Children.Add(GuideLine("Thiếu tuyến trước",12,Amber));
            else if(plan.Lead==null)copy.Children.Add(GuideLine("Thiếu sát thương",12,Amber));
        }
        line.Children.Add(copy);
        var root=new StackPanel();
        root.Children.Add(line);
        if(zoom)root.Children.Add(BodyText(plan.Reason,13));
        var box=GuideBlock(root);
        box.ToolTip=plan.Reason+"\nHàng 1 ở trên cùng. Đếm cột từ trái sang.";
        return box;
    }

    FrameworkElement EquipmentCard(J hint,Formation plan)
    {
        var root=new StackPanel();
        var row=new DockPanel();
        var items=data.GetProperty("items");
        string Name(string id)=>items.GetProperty(id).GetProperty("n").GetString()!;
        if(hint.ValueKind==JsonValueKind.Array)
        {
            string key=hint[2].GetString()!,owner=hint[3].GetString()!;
            var meta=hint[4];
            row.Children.Add(PreviewIcon(key,items.GetProperty(key),zoom?39:32));
            var available=meta.GetProperty("available").GetBoolean();
            var missing=meta.GetProperty("missing").GetString();
            var attached=meta.GetProperty("attached").GetString();
            var side=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            if(!available && Recipe(items.GetProperty(key)) is [var a,var b])
            {
                bool used=false;
                foreach(string part in new[]{a,b})
                {
                    if(side.Children.Count>0)side.Children.Add(Center("+",11,Muted));
                    var icon=PreviewIcon(part,items.GetProperty(part),zoom?26:21);
                    if(!used&&part==missing){icon.Opacity=.38;used=true;}
                    icon.ToolTip=Name(part);side.Children.Add(icon);
                }
            }
            else side.Children.Add(PreviewIcon(owner,data.GetProperty("units").GetProperty(owner),26));
            DockPanel.SetDock(side,Dock.Right);row.Children.Add(side);
            var info=new StackPanel {Margin=new Thickness(8,0,4,0)};
            info.Children.Add(GuideLine(Name(key),zoom?15:13,White,true));
            string status=missing!=null?"Thiếu "+Name(missing):available?"Có trong kho":
                attached!=null?"+ "+Name(meta.GetProperty("partner").GetString()!):"Đủ 2 mảnh";
            var action=GuideLine(UnitName(owner)+" · "+status,zoom?14:12,missing!=null?Amber:Gold);
            action.TextWrapping=TextWrapping.Wrap;
            info.Children.Add(action);
            row.Children.Add(info);
            root.Children.Add(row);
            if(zoom)root.Children.Add(BodyText(hint[1].GetString()!,13));
            root.ToolTip=new TextBlock {Text=hint[1].GetString(),MaxWidth=260,TextWrapping=TextWrapping.Wrap};
        }
        else
        {
            int unknown=field.Visible.Count(t=>t.Unit==null&&t.Gear.Length>0);
            string label=unknown>0?$"{unknown} nhóm đồ chưa rõ chủ":plan.Template?"Gán tên cho tướng trên sân":
                rack.Length>0?"Kho chưa khớp món còn thiếu":"Chưa thấy đồ khả dụng trong kho";
            root.Children.Add(GuideLine(label,13,White,true));
            root.Children.Add(GuideLine(unknown>0?"Mở Đồ ? rồi chọn dòng cần gán":plan.Template?"Trỏ thanh máu xanh rồi nhấn Alt + D":"Mở Đồ để kiểm tra từng tướng",12,Muted));
            if(rack.Length>0)AddItemRow(root,"Kho",rack);
        }
        return GuideBlock(root);
    }

    FrameworkElement EquipmentList()
    {
        var stack=new StackPanel();
        var units=data.GetProperty("units");
        var items=data.GetProperty("items");
        void Row(string label,string? owner,string[] gear,bool confirmed,FieldTracker.Track? target=null)
        {
            var row=new DockPanel();
            if(owner!=null)row.Children.Add(PreviewIcon(owner,units.GetProperty(owner),24));
            var icons=new WrapPanel {MaxWidth=owner==null?165:100};
            foreach(var id in gear)
            {
                var icon=PreviewIcon(id,items.GetProperty(id),23);
                icon.ToolTip=items.GetProperty(id).GetProperty("n").GetString();
                icons.Children.Add(icon);
            }
            if(gear.Length==0)icons.Children.Add(GuideLine("—",13,Muted));
            DockPanel.SetDock(icons,Dock.Right);row.Children.Add(icons);
            var name=GuideLine(label,12.5,confirmed?Gold:White,true);
            name.Margin=new Thickness(5,0,4,0);row.Children.Add(name);
            var box=GuideBlock(row);
            if(target!=null)
            {
                box.Cursor=System.Windows.Input.Cursors.Hand;
                box.ToolTip="Chọn người cầm hoặc bỏ liên kết";
                box.MouseLeftButtonDown+=(_,e)=>
                {
                    e.Handled=true;
                    OpenWearer(target,tips.Left-260,tips.Top);
                };
            }
            stack.Children.Add(box);
        }
        Row("Trong kho",null,rack,false);
        var seen=new HashSet<string>();
        foreach(var t in field.Visible.OrderBy(t=>t.Position.Bench).ThenBy(t=>t.Position.X))
        {
            var id=t.Unit;
            bool first=id!=null&&seen.Add(id);
            if(id==null&&t.Gear.Length==0)continue;
            var label=id==null?"Gán tên ↗":UnitName(id);
            Row(label+(t.Position.Bench?" · Chờ":" · Sân")+(id!=null&&!t.Verified?" ?":""),id,
                first&&field.Known.Count(x=>x.Unit==id)==1?Equipped(id!):t.Gear,t.Verified,t);
        }
        foreach(string id in OwnedRoster().Where(id=>!seen.Contains(id)&&Equipped(id).Length>0))
            Row(UnitName(id)+" · Đã ghi",id,Equipped(id),true);
        var help=BodyText("Bấm một dòng để gán tên. Dấu ? là tên suy từ lượt mua. Alt + D trên thanh máu để sửa.",12);
        help.Margin=new Thickness(12,4,12,8);stack.Children.Add(help);
        return stack;
    }
}
