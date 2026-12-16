using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TftDesk;

sealed partial class OverlayManager
{
    double scoutingOffset;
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
        if(a.Units.Any(u=>u.Unverified))lines.Add("? · Vị trí suy từ lượt mua.");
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
            return (unit.Stars>0?"Mua thêm ":"Mua ")+UnitName(offer)+$" · {cost} vàng"+
                (offer==a.Route.Carry?" · Chủ lực":unit.Current?" · Khung hiện tại":" · Giữ cho cuối trận");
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
        var pin=ButtonText("Ghim","Theo dõi "+route.Name,()=>{CloseProgress();ChooseComp(route.Id);},best);
        pin.Width=49;
        pin.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(pin,Dock.Right);
        line.Children.Add(pin);
        var score=GuideLine(evidence?a.Percent+"%":"—",17,best?Gold:White,true);
        score.Margin=new Thickness(4,0,10,0);
        score.ToolTip=Explain(a);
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
        string counts=$"Sân {a.Count(Source.Field)}   Chờ {a.Count(Source.Bench)}   Shop {a.Count(Source.Shop)}";
        if(a.Count(Source.Purchased)>0)counts+=$"   Đã mua {a.Count(Source.Purchased)}";
        text.Children.Add(GuideLine(counts,11.5,Muted));
        line.Children.Add(text);
        body.Children.Add(line);
        var bar=new Grid{Height=3,Margin=new Thickness(2,4,2,3),Background=ColorOf("#334658")};
        bar.ColumnDefinitions.Add(new(){Width=new GridLength(a.Percent,GridUnitType.Star)});
        bar.ColumnDefinitions.Add(new(){Width=new GridLength(100-a.Percent,GridUnitType.Star)});
        bar.Children.Add(new Border{Background=ColorOf(best?Gold:"#80ADEF"),CornerRadius=new CornerRadius(2)});
        body.Children.Add(bar);
        var action=GuideLine(evidence||preferredAugment.Length>0||a.NeedsAugment?NextMove(a):"Chờ dữ liệu sân, hàng chờ và shop",12,
            a.NeedsAugment||a.Buys.Length>0?Amber:best?Gold:Muted,true);
        action.Margin=new Thickness(2,0,1,0);
        body.Children.Add(action);
        var card=Tile(body,best?"#1A3439":"#192736",best?"#3D897D":"#293B4D",7,6);
        card.Cursor=Cursors.Hand;
        card.Margin=new Thickness(0,5,2,0);
        card.ToolTip=new TextBlock{Text=Explain(a),MaxWidth=300,TextWrapping=TextWrapping.Wrap};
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

    void AddWatchCards(StackPanel column)
    {
        var known=OwnedRoster();
        bool evidence=known.Length>0 || offers.Length>0;
        var rows=new StackPanel();
        var scroll=new ScrollViewer { Content=rows, HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto, MaxHeight=frame.Height is >0 and <900?246:328 };
        Border? top=null;
        foreach(var pick in suggestions)
        {
            var card=WatchCard(pick,evidence);
            if(pick.Route.Id==bestRoute)top=card;
            rows.Children.Add(card);
        }
        scroll.ScrollChanged+=(_,_)=>{if(scroll.IsLoaded)scoutingOffset=scroll.VerticalOffset;};
        scroll.ScrollToVerticalOffset(scoutingOffset);
        var controls=new DockPanel{Margin=new Thickness(1,5,0,0)};
        var roster=ButtonText($"Quân · {known.Length}","Sửa sao hoặc báo đã bán · Alt + D để gán tướng",ShowScoutRoster);
        DockPanel.SetDock(roster,Dock.Right);
        controls.Children.Add(roster);
        if(top!=null && (evidence||preferredAugment.Length>0) && suggestions.Length>2)
        {
            var best=ButtonText("Ưu tiên","Đến bài đang được ưu tiên",()=>top.BringIntoView());
            best.Margin=new Thickness(0,0,4,0);
            DockPanel.SetDock(best,Dock.Right);
            controls.Children.Add(best);
        }
        var legend=GuideLine($"{suggestions.Length} hướng  ·  % khả thi",12,Muted,true);
        legend.ToolTip="70% khung hiện tại + 30% bài hoàn chỉnh.\nSân 100 · Chờ 90 · Đã mua chưa rõ vị trí 75 · Shop 40.\nChủ lực tính gấp đôi. Còn thiếu sao trừ 5–10 điểm mỗi tướng.\nƯu tiên có xét thêm tier và lõi. Khi chọn lõi, dùng shop gần nhất.";
        controls.Children.Add(legend);
        column.Children.Add(controls);
        column.Children.Add(scroll);
    }

    void ShowScoutRoster()
    {
        if(progressMenu.IsVisible){CloseProgress();return;}
        var body=new StackPanel();
        body.Children.Add(Txt("Tướng đã ghi nhận",14,Gold,true));
        body.Children.Add(BodyText("Trỏ thanh máu xanh và nhấn Alt + D để xác nhận tướng. Dấu ? là vị trí suy từ lượt mua.",12));
        var list=new StackPanel();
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
