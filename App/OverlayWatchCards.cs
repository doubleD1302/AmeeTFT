using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TftDesk;

sealed partial class OverlayManager
{
    double scoutingOffset;
    Border? watchPanel;
    string watchShape="";
    StackPanel? watchRows;
    StackPanel? liveFaces;
    string faceKey="";
    TextBlock? watchDecision;
    TextBlock? rosterSummary,watchLegend,rosterCaption;
    sealed record CardView(Border Card,TextBlock Score,TextBlock Counts,TextBlock Action,Grid Meter,TextBlock Detail);
    readonly Dictionary<string,CardView> cardViews=[];
    static string SourceLabel(Source s)=>s switch
    {
        Source.Field=>"Sân", Source.Bench=>"Chờ", Source.Shop=>"Shop",
        Source.Purchased=>"Đã mua", _=>"Thiếu"
    };

    string Explain(Assessment a)
    {
        var lines=new List<string>{a.Route.Name, a.Level>0?
            $"Khung cấp {a.Level} đạt {a.Now}% · Bài hoàn chỉnh đạt {a.Final}%":
            $"Chưa đọc được cấp · Khung hoàn chỉnh đạt {a.Final}%"};
        foreach(var source in new[]{Source.Field,Source.Bench,Source.Purchased,Source.Shop,Source.Missing})
        {
            var names=a.Units.Where(u=>u.Where==source).Select(u=>UnitName(u.Id)+
                (u.Stars>1?$" {u.Stars}★":"")+(u.Unverified?" ?":"")).ToArray();
            if(names.Length>0)lines.Add(SourceLabel(source)+"  ·  "+string.Join(", ",names));
        }
        if(a.NeedsAugment)lines.Add(Condition(a));
        if(a.Count(Source.Purchased)>0)lines.Add("Đã mua · Chưa xác định vị trí, có thể đã bán.");
        if(a.Units.Any(u=>u.Unverified))lines.Add("? · Tên dự đoán từ lượt mua, shop hoặc ngoại hình.");
        if(a.Route.Id==bestRoute)lines.Add("Ưu tiên có xét hạng bài và lõi phù hợp.");
        lines.Add("Điểm khớp đội hình, không dự báo kết quả trận.");
        lines.Add("Bấm để xem sơ đồ và trang bị.");
        return string.Join("\n",lines);
    }
    string Condition(Assessment a)=>a.Route.Hero is {} hero && data.GetProperty("augs").TryGetProperty(hero,out var aug)
        ?"Cần lõi "+aug.GetProperty("n").GetString():"Cần kiểm tra điều kiện mở bài";

    string NextMove(Assessment a)
    {
        if(a.NeedsAugment)return Condition(a);
        if(preferredAugment.Length>0 && a.Route.Affinity.GetValueOrDefault(preferredAugment)>0)
            return "Hợp lõi "+data.GetProperty("augs").GetProperty(preferredAugment).GetProperty("n").GetString();
        var offer=preferredAugment.Length==0?a.Buys.FirstOrDefault():null;
        if(offer!=null)
        {
            var unit=a.Units.First(u=>u.Id==offer);
            var cost=data.GetProperty("units").GetProperty(offer).GetProperty("cost").GetInt32();
            int need=a.Units.Count(u=>u.Current);
            int have=a.Units.Count(u=>u.Current && u.Stars>0);
            string why=unit.Stars>0?$"Nâng {unit.Stars+1}★":!unit.Current?"Giữ cho cuối trận":
                a.Level>0?$"Khung {have}/{need} → {have+1}/{need}":offer==a.Route.Carry?"Chủ lực":"Khung chính";
            return (unit.Stars>0?"Mua thêm ":"Mua ")+UnitName(offer)+$" · {cost} vàng · {why}";
        }
        var bench=a.Units.Where(u=>u.Where==Source.Bench&&u.Current)
            .OrderByDescending(u=>u.Id==a.Route.Carry).ThenByDescending(u=>u.Stars).FirstOrDefault();
        if(bench!=null)return $"Cân nhắc đưa {UnitName(bench.Id)} {bench.Stars}★ từ hàng chờ lên sân";
        var keep=a.Units.FirstOrDefault(u=>u.Where==Source.Purchased&&u.Current);
        if(keep!=null)return $"Giữ {UnitName(keep.Id)} · Alt + D để xác nhận vị trí";
        var missing=a.Units.Where(u=>u.Where==Source.Missing && u.Current)
            .OrderByDescending(u=>u.Id==a.Route.Carry)
            .ThenBy(u=>data.GetProperty("units").GetProperty(u.Id).GetProperty("cost").GetInt32()).FirstOrDefault();
        if(missing!=null)
        {
            int cost=data.GetProperty("units").GetProperty(missing.Id).GetProperty("cost").GetInt32();
            return $"Còn thiếu {UnitName(missing.Id)} · {cost} vàng";
        }
        var upgrade=a.Units.Where(u=>u.Current && u.Stars>0 && u.Stars<(a.Route.Triples.Contains(u.Id)?3:2))
            .OrderByDescending(u=>u.Id==a.Route.Carry).FirstOrDefault();
        if(upgrade!=null)return $"Ưu tiên nâng {UnitName(upgrade.Id)} lên {upgrade.Stars+1}★";
        var next=a.Units.FirstOrDefault(u=>u.Core&&u.Where==Source.Missing);
        return next!=null?$"Đủ khung cấp {a.Level} · Tìm thêm {UnitName(next.Id)}":"Đủ khung · Xem vị trí và trang bị";
    }

    Border WatchCard(Assessment a,bool evidence)
    {
        var route=a.Route;
        bool best=route.Id==bestRoute && (a.Percent>0||preferredAugment.Length>0);
        var body=new StackPanel();
        var line=new DockPanel();
        var pin=ButtonText("Ghim","Theo dõi "+route.Name,()=>{CloseProgress();ChooseComp(route.Id);});
        pin.Width=49;
        pin.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(pin,Dock.Right);
        line.Children.Add(pin);
        var score=GuideLine(evidence?a.Percent+"%":"—",17,best?Gold:White,true);
        score.Margin=new Thickness(4,0,10,0);
        score.MinWidth=44;
        score.TextAlignment=TextAlignment.Right;
        DockPanel.SetDock(score,Dock.Right);
        line.Children.Add(score);
        var portrait=PreviewIcon(route.Carry,data.GetProperty("units").GetProperty(route.Carry),32);
        line.Children.Add(portrait);
        var text=new StackPanel{Margin=new Thickness(6,0,0,0)};
        var title=new DockPanel();
        var tier=Tag(route.Tier,16);
        tier.Margin=new Thickness(0,0,5,0);
        title.Children.Add(tier);
        title.Children.Add(GuideLine(UnitName(route.Carry)+"  ·  "+route.Style.Replace("lvl ","Roll "),13,White,true));
        text.Children.Add(title);
        var counts=GuideLine("",11.5,Muted);
        text.Children.Add(counts);
        line.Children.Add(text);
        body.Children.Add(line);
        var bar=new Grid{Height=3,Margin=new Thickness(2,4,2,3),Background=ColorOf("#334658")};
        bar.ColumnDefinitions.Add(new(){Width=new GridLength(a.Percent,GridUnitType.Star)});
        bar.ColumnDefinitions.Add(new(){Width=new GridLength(100-a.Percent,GridUnitType.Star)});
        bar.Children.Add(new Border{Background=ColorOf(best?Gold:"#80ADEF"),CornerRadius=new CornerRadius(2)});
        body.Children.Add(bar);
        var action=GuideLine("",12,Muted,true);
        action.Margin=new Thickness(2,0,1,0);
        body.Children.Add(action);
        var card=Tile(body,best?"#1A3439":"#192736",best?"#3D897D":"#293B4D",7,6);
        card.Cursor=Cursors.Hand;
        card.Margin=new Thickness(0,5,2,0);
        var detail=new TextBlock{MaxWidth=300,TextWrapping=TextWrapping.Wrap};
        card.ToolTip=detail;
        cardViews[route.Id]=new(card,score,counts,action,bar,detail);
        card.MouseLeftButtonDown+=(_,e)=>
        {
            e.Handled=true;
            CloseProgress();
            menuOpen=true;
            ResetAugmentHud();
            PreviewComp(route.Id);
        };
        return card;
    }

    void UpdateRosterSummary()
    {
        if(rosterSummary==null)return;
        var stable=field.Stable.ToArray();
        int bench=stable.Count(t=>t.Position.Bench), board=stable.Length-bench;
        int unknown=stable.Count(t=>t.Unit==null), inferred=stable.Count(t=>t.Unit!=null && !t.Verified);
        string summary=stable.Length==0?"Đang dò thanh máu · Alt + D để gán tên":
            $"Sân {board}    Chờ {bench}    "+(unknown>0?$"{unknown} chưa rõ · Chọn Quân":
            inferred>0?$"{inferred} tên dự đoán · Alt + D để sửa":"Đã xác nhận · Alt + D để sửa");
        if(rosterSummary.Text!=summary)rosterSummary.Text=summary;
        if(liveFaces==null)return;
        var named=stable.Where(t=>t.Unit!=null).OrderBy(t=>t.Position.Bench).ThenBy(t=>t.Unit).ToArray();
        string key=string.Join("|",named.Select(t=>$"{t.Unit}/{t.Position.Bench}/{t.Verified}"));
        if(key==faceKey)return;
        faceKey=key;
        liveFaces.Children.Clear();
        if(named.Length==0)
        {
            liveFaces.Children.Add(GuideLine("Chưa xác định được tên tướng",11,Muted));
            return;
        }
        int size=Math.Clamp(259/named.Length-4,10,19);
        foreach(bool waiting in new[]{false,true})
        {
            var group=named.Where(t=>t.Position.Bench==waiting).ToArray();
            if(group.Length==0)continue;
            var legend=GuideLine(waiting?"Chờ":"Sân",11,waiting?Amber:Gold,true);
            legend.Margin=new Thickness(waiting?7:0,0,3,0);
            liveFaces.Children.Add(legend);
            foreach(var t in group)
            {
                var face=PreviewIcon(t.Unit!,data.GetProperty("units").GetProperty(t.Unit!),size);
                face.ToolTip=UnitName(t.Unit!)+(t.Verified?" · Đã xác nhận":" · Dự đoán");
                liveFaces.Children.Add(face);
            }
        }
    }

    void UpdateWatchCards()
    {
        if(watchRows==null)return;
        if(watchDecision!=null)
        {
            watchDecision.Text=liveDecision;
            watchDecision.Visibility=liveDecision.Length>0?Visibility.Visible:Visibility.Collapsed;
        }
        int owned=OwnedRoster().Length;
        bool evidence=owned>0 || offers.Length>0;
        UpdateRosterSummary();
        watchLegend!.Text=$"{suggestions.Length} hướng  ·  % khả thi";
        rosterCaption!.Text=$"Quân · {owned}";
        foreach(var a in suggestions)
        {
            if(!cardViews.ContainsKey(a.Route.Id))watchRows.Children.Add(WatchCard(a,evidence));
            var view=cardViews[a.Route.Id];
            bool best=a.Route.Id==bestRoute && (a.Percent>0||preferredAugment.Length>0);
            view.Card.Background=ColorOf(best?"#1A3439":"#192736");
            view.Card.BorderBrush=ColorOf(best?"#3D897D":"#293B4D");
            view.Score.Text=evidence?a.Percent+"%":"—";
            view.Score.Foreground=ColorOf(best?Gold:White);
            view.Counts.Text=$"Sân {a.Count(Source.Field)}   Chờ {a.Count(Source.Bench)}   Shop {a.Count(Source.Shop)}"+
                (a.Count(Source.Purchased)>0?$"   ? {a.Count(Source.Purchased)}":"");
            view.Meter.ColumnDefinitions[0].Width=new GridLength(a.Percent,GridUnitType.Star);
            view.Meter.ColumnDefinitions[1].Width=new GridLength(100-a.Percent,GridUnitType.Star);
            ((Border)view.Meter.Children[0]).Background=ColorOf(best?Gold:"#80ADEF");
            view.Action.Text=evidence||preferredAugment.Length>0||a.NeedsAugment?NextMove(a):"Chờ dữ liệu sân, hàng chờ và shop";
            view.Action.Foreground=ColorOf(a.NeedsAugment||a.Buys.Length>0?Amber:best?Gold:Muted);
            view.Detail.Text=Explain(a);
        }
    }

    void AddWatchCards(StackPanel column)
    {
        watchRows=new StackPanel();
        var scroll=new ScrollViewer { Content=watchRows, HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto, MaxHeight=frame.Height is >0 and <900?246:328 };
        scroll.ScrollChanged+=(_,_)=>{if(scroll.IsLoaded)scoutingOffset=scroll.VerticalOffset;};
        scroll.ScrollToVerticalOffset(scoutingOffset);
        var controls=new DockPanel{Margin=new Thickness(1,5,0,0)};
        rosterCaption=Center("",12,White);
        var roster=Control(rosterCaption,"Sửa sao hoặc báo đã bán · Alt + D để gán tướng",ShowScoutRoster);
        DockPanel.SetDock(roster,Dock.Right);
        controls.Children.Add(roster);
        var best=ButtonText("Ưu tiên","Đến bài đang được ưu tiên",()=>cardViews.GetValueOrDefault(bestRoute)?.Card.BringIntoView());
        best.Margin=new Thickness(0,0,4,0);
        DockPanel.SetDock(best,Dock.Right);
        controls.Children.Add(best);
        var legend=watchLegend=GuideLine("",12,Muted,true);
        legend.ToolTip="70% khung hiện tại + 30% bài hoàn chỉnh.\nSân 100 · Chờ 90 · Đã mua chưa rõ vị trí 75 · Shop 40.\nChủ lực tính gấp đôi. Còn thiếu sao trừ 5–10 điểm mỗi tướng.\nƯu tiên có xét thêm tier và lõi. Khi chọn lõi, dùng shop gần nhất.";
        controls.Children.Add(legend);
        column.Children.Add(controls);
        rosterSummary=GuideLine("",12,Gold);
        rosterSummary.Cursor=Cursors.Hand;
        rosterSummary.MouseLeftButtonDown+=(_,e)=>{e.Handled=true;ShowScoutRoster();};
        column.Children.Add(rosterSummary);
        faceKey="-";
        liveFaces=new StackPanel{Orientation=Orientation.Horizontal,Cursor=Cursors.Hand,ClipToBounds=true,Height=23};
        liveFaces.MouseLeftButtonDown+=(_,e)=>{e.Handled=true;ShowScoutRoster();};
        column.Children.Add(liveFaces);
        watchDecision=BodyText(liveDecision,12);
        watchDecision.Foreground=ColorOf(Amber);
        column.Children.Add(watchDecision);
        column.Children.Add(scroll);
        UpdateWatchCards();
    }

    void ShowScoutRoster()
    {
        if(progressMenu.IsVisible){CloseProgress();return;}
        var body=new StackPanel();
        body.Children.Add(Txt("Tướng đã ghi nhận",14,Gold,true));
        body.Children.Add(BodyText("Alt + D trên thanh máu để sửa tên. Dấu ? là tên tự suy ra. Các vị trí dưới đây đếm theo chiều từ trái sang.",12));
        var list=new StackPanel();
        foreach(bool bench in new[]{false,true})
        {
            int i=0;
            foreach(var t in field.Visible.Where(t=>t.Position.Bench==bench).OrderBy(t=>t.Position.X))
            {
                i++;
                if(t.Unit!=null)continue;
                string label=(bench?"Chờ ":"Sân ")+i+" · Gán tên";
                list.Children.Add(ButtonText(label,"Chọn tướng tại vị trí này",()=>OpenWearer(t,progressMenu.Left,progressMenu.Top)));
            }
        }
        foreach(string id in OwnedRoster())
        {
            var t=field.Known.Where(t=>t.Unit==id).OrderBy(t=>t.Position.Bench).FirstOrDefault();
            var row=new DockPanel{Margin=new Thickness(0,3,0,0)};
            var controls=new StackPanel{Orientation=Orientation.Horizontal};
            for(int n=1;n<=3;n++)
            {
                int stars=n;
                var pick=ButtonText($"{n}★","Sửa sao",()=>SetUnitStars(id,stars),confirmedStars.GetValueOrDefault(id)==n);
                pick.Padding=new Thickness(1,3,1,3);
                pick.Width=30;
                controls.Children.Add(pick);
            }
            controls.Children.Add(ButtonText("Đã bán","Bỏ khỏi danh sách nếu đã bán hết",()=>SetUnitStars(id,0)));
            DockPanel.SetDock(controls,Dock.Right);row.Children.Add(controls);
            var left=new StackPanel();
            left.Children.Add(GuideLine(UnitName(id),12,White,true));
            left.Children.Add(GuideLine(t==null?"Chưa rõ vị trí":(t.Position.Bench?"Chờ":"Sân")+(t.Verified?"":" ?"),11,Muted));
            row.Children.Add(left);
            list.Children.Add(row);
        }
        body.Children.Add(new ScrollViewer{Content=list,MaxHeight=290,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        body.Children.Add(ButtonText("Đóng","Quay lại",CloseProgress));
        ShowProgress(body,selector.Left+selector.Width+5,selector.Top);
    }
}
