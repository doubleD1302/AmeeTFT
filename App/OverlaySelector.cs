using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using J = System.Text.Json.JsonElement;

namespace TftDesk;
sealed partial class OverlayManager
{
    readonly Window selector = Float(164);
    bool menuOpen, previewFlex;
    string filterTier = "", previewId = "";
    int previewPage, resultPage;
    static string TierColor(string tier) => tier switch
    {
        "S" => "#FF656B", "A" => "#FF8C1F", "B" => Gold, "C" => "#9DF52E",
        "D" => "#10E9DC", _ => "#CCC9DA"
    };
    static Border Tag(string tier, double size)
    {
        var label = Center(tier, size < 15 ? 9 : size < 19 ? 11 : 13, Ink);
        label.Margin = new Thickness(0);
        label.FontWeight = FontWeights.Bold;
        var box = Tile(label, TierColor(tier), Ink, Math.Min(size / 4, 6));
        box.Width = box.Height = size;
        return box;
    }
    Grid PreviewIcon(string id, J entry, int size)
    {
        var title = entry.GetProperty("n").GetString();
        if (Recipe(entry) is { Length: 2 } recipe)
        {
            var items = data.GetProperty("items");
            title += "\n" + string.Join(" + ", recipe.Select(k => items.TryGetProperty(k, out var part)
                ? part.GetProperty("n").GetString() : k));
        }
        var grid = new Grid { Width = size + 4, Height = size + 4, ToolTip = title };
        var image = Icon(id, size);
        image.Clip = new RectangleGeometry(new Rect(0,0,size,size), 4,4);
        grid.Children.Add(image);
        return grid;
    }
    void PositionSelector()
    {
        if (Scouting && !menuOpen)
        {
            // Keep the vertical item rack in view even with a long watch list.
            selector.Left = frame.Left + Math.Max(10,Math.Ceiling(frame.Height*0.055));
            selector.Top = frame.Top + 10;
            return;
        }
        if (visible && !menuOpen)
        {
            var left = double.IsFinite(panel.Left) ? panel.Left : frame.Left + x;
            var top = double.IsFinite(panel.Top) ? panel.Top : frame.Top + y;
            selector.Left = Math.Max(frame.Left, left + panel.Width - selector.Width - 7);
            selector.Top = top + 5;
        }
        else
        {
            selector.Left = Math.Max(frame.Left, frame.Right - selector.Width - 10);
            selector.Top = frame.Top + 10;
        }
    }
    public void OpenMainComps()
    {
        CloseSelector();
        selector.Hide();
        panel.Hide();
        tips.Hide();
        shopMarks.Hide();
        ResetAugmentHud();
        inspector.Hide();
        CloseProgress();
        CloseLabels();
        shell.OpenCompositions();
    }
    void ToggleSelector()
    {
        if (!active) return;
        if (menuOpen) { CloseSelector(); return; }
        menuOpen = true;
        ResetAugmentHud();
        DrawSelector();
    }
    void CloseSelector()
    {
        menuOpen = false;
        previewId = filterTier = "";
        resultPage = 0;
        DrawSelector();
    }
    void PreviewComp(string id)
    {
        previewFlex = false;
        previewId = id;
        previewPage = library[id].GetProperty("page").GetInt32();
        if (automatic && levels.Level>0)
            previewPage=Math.Min(levels.Level,library[id].GetProperty("boards").GetArrayLength())-1;
        DrawSelector();
    }
    void ChooseComp(string id, int? levelIndex = null)
    {
        if (!active || !library.TryGetValue(id, out var pin)) return;
        Pin(pin,true);
        if (levelIndex is int index && index != page) ChangeLevel(index - page);
    }
    void DrawSelector()
    {
        var handle = new WindowInteropHelper(selector).EnsureHandle();
        SetWindowLong(handle, -20, (GetWindowLong(handle, -20) | 0x08000000) & ~0x20);
        if (!menuOpen && Scouting)
        {
            var next=SuggestionPanel();
            if(!ReferenceEquals(selector.Content,next))selector.Content=next;
            PositionSelector();
            return;
        }
        selector.Width = menuOpen ? 403 : visible ? ActionsWidth : 163;
        if (!menuOpen)
        {
            var launch = ButtonText(visible ? "Thư viện" : "Tất cả đội hình ↗", "Mở thư viện đội hình trong AmeeTFT", OpenMainComps, true);
            launch.Height = 30;
            if (visible)
            {
                // The controls have their own clickable window so the board can pass clicks through.
                var actions = new Grid();
                actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(53) });
                actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) });
                actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
                var level = ButtonText("Cấp " + Current.GetProperty("lv").GetInt32(), "Đổi cấp hoặc bật theo dõi", EditLevel);
                level.Margin = new Thickness(0, 0, 4, 0);
                var expand = ButtonText(compact ? "Sơ đồ" : "Gọn", "Mở hoặc thu sơ đồ vị trí · Alt + M", Compact);
                var closePanel = ButtonText("×", "Ẩn bảng trong trận · Alt + Q", Toggle);
                expand.Margin = new Thickness(0, 0, 4, 0);
                launch.Margin = new Thickness(0, 0, 4, 0);
                Grid.SetColumn(expand, 1);
                Grid.SetColumn(launch, 2);
                Grid.SetColumn(closePanel, 3);
                actions.Children.Add(level);
                actions.Children.Add(expand);
                actions.Children.Add(launch);
                actions.Children.Add(closePanel);
                selector.Content = actions;
            }
            else if (Ready)
            {
                selector.Width=233;
                var barActions=new DockPanel();
                var explore=ButtonText("Gợi ý bài","Xem hướng chơi khác mà vẫn giữ bài đã ghim",Explore);
                explore.Width=79;
                explore.Margin=new Thickness(0,0,5,0);
                barActions.Children.Add(explore);
                barActions.Children.Add(launch);
                selector.Content=barActions;
            }
            else selector.Content = launch;
            PositionSelector();
            return;
        }
        var col = new StackPanel();
        var bar = new DockPanel();
        var close = ButtonText("  ×  ", "Đóng", CloseSelector);
        DockPanel.SetDock(close,Dock.Right);
        bar.Children.Add(close);
        if (Ready)
        {
            var unpin = ButtonText("Bỏ ghim", "Bỏ ghim đội hình hiện tại", Unpin);
            unpin.Margin = new Thickness(0,0,6,0);
            DockPanel.SetDock(unpin,Dock.Right);
            bar.Children.Add(unpin);
        }
        bar.Children.Add(ShortText("Chọn bài nhanh",17,Gold,true));
        col.Children.Add(bar);
        col.Children.Add(ShortText(Ready ? "Đang ghim · " + pinned.GetProperty("name").GetString() : "Chưa ghim đội hình",12,Secondary));
        if (previewId.Length != 0) DrawPreview(col);
        else DrawCompList(col);
        selector.Content = Tile(col,Ink,"#46464D",12,10);
        PositionSelector();
    }
    void DrawCompList(StackPanel col)
    {
        var filters = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0,6,0,6) };
        foreach (string tier in new[]{"","S","A","B","C","D","–"})
        {
            var btn = ButtonText(tier == "" ? "Tất cả" : tier, tier == "–" ? "Chưa xếp hạng" : "Lọc bài theo hạng",
                () => { filterTier = tier; resultPage = 0; DrawSelector(); }, tier == filterTier);
            btn.Margin = new Thickness(1);
            filters.Children.Add(btn);
        }
        col.Children.Add(filters);
        var list = new StackPanel();
        var matches = data.GetProperty("comps").EnumerateArray()
            .Where(c => (filterTier == "" || c.GetProperty("tier").GetString() == filterTier)
                && library.ContainsKey(c.GetProperty("id").GetString()!)).ToArray();
        int capacity = Math.Clamp((int)((frame.Height - 204) / 55), 2, 8);
        int pages = Math.Max(1,(matches.Length + capacity - 1) / capacity);
        resultPage = Math.Clamp(resultPage, 0, pages - 1);
        foreach (var c in matches.Skip(resultPage*capacity).Take(capacity))
        {
            string tier = c.GetProperty("tier").GetString()!, id = c.GetProperty("id").GetString()!;
            string uid = c.GetProperty("ids")[0].GetString()!;
            string style = c.GetProperty("style").GetString()!.Replace("lvl ", "Reroll ");
            var line = new DockPanel();
            var pin = ButtonText(id == comp && Ready ? "Mở" : "Ghim", "Ghim ngay", () => {
                if (id == comp && Ready) { OpenPinned(); CloseSelector(); }
                else ChooseComp(id);
            }, true);
            pin.Width = 52;
            pin.Margin = new Thickness(6,5,0,5);
            DockPanel.SetDock(pin, Dock.Right);
            line.Children.Add(pin);
            var info = new DockPanel();
            var rank = Tag(tier,24);
            rank.Margin = new Thickness(3,0,6,0);
            info.Children.Add(rank);
            info.Children.Add(PreviewIcon(uid,data.GetProperty("units").GetProperty(uid),35));
            var text = new StackPanel { Margin = new Thickness(6,0,0,0) };
            text.Children.Add(ShortText(c.GetProperty("n").GetString()!,13,"#FAFAFA",true));
            text.Children.Add(ShortText(style + "   ·   " + c.GetProperty("ids").GetArrayLength() + " tướng   ›",11,Secondary));
            info.Children.Add(text);
            line.Children.Add(Control(info,"Xem tướng, đồ và lộ trình",()=>PreviewComp(id)));
            line.Margin = new Thickness(0,2,4,2);
            list.Children.Add(line);
        }
        col.Children.Add(list);
        var footer = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0,5,0,4) };
        footer.Children.Add(ButtonText("‹ Trước","Trang trước",()=> { resultPage=(resultPage+pages-1)%pages; DrawSelector(); }));
        footer.Children.Add(Center($"{resultPage+1} / {pages}  ·  {matches.Length} bài",12,Secondary));
        footer.Children.Add(ButtonText("Tiếp ›","Trang sau",()=> { resultPage=(resultPage+1)%pages; DrawSelector(); }));
        if (pages > 1) col.Children.Add(footer);
        list.MouseWheel += (_,e) =>
        {
            int next = Math.Clamp(resultPage + (e.Delta > 0 ? -1 : 1),0,pages-1);
            if (next != resultPage) { resultPage=next; DrawSelector(); }
            e.Handled=true;
        };
        col.Children.Add(Txt(tockers ? "Hạng tham khảo từ chế độ đối kháng" : "Chọn tên bài để xem trước hoặc bấm Ghim.",11,Secondary));
    }
    void DrawPreview(StackPanel col)
    {
        string id = previewId;
        var entry = library[id];
        var boards = entry.GetProperty("boards");
        var b = boards[previewPage];
        int lv = b.GetProperty("lv").GetInt32();
        var body = new StackPanel();
        body.Children.Add(Txt(entry.GetProperty("name").GetString()!,17,"#FFFFFF",true));
        var nav = new System.Windows.Controls.Primitives.UniformGrid { Rows=1, Margin=new Thickness(0,4,0,6) };
        for (int i=0;i<boards.GetArrayLength();i++)
        {
            int index = i;
            var button = ButtonText(boards[i].GetProperty("lv").GetInt32().ToString(),"Xem cấp",()=>{ previewPage=index; DrawSelector(); }, i==previewPage);
            button.Margin = new Thickness(1);
            nav.Children.Add(button);
        }
        body.Children.Add(nav);
        body.Children.Add(ButtonText(previewFlex ? "‹  Sơ đồ & lộ trình" : "Flex   ·   Đồ, tạo tác và tướng thay thế","Đổi nội dung xem trước",()=>{previewFlex=!previewFlex;DrawSelector();},previewFlex));
        if (previewFlex) DrawFlex(body,b,id);
        else DrawRoster(body,b,entry,lv);
        col.Children.Add(new ScrollViewer { Content=body, MaxHeight=Math.Clamp(frame.Height-165,120,505), VerticalScrollBarVisibility=ScrollBarVisibility.Auto });
        var actions = new System.Windows.Controls.Primitives.UniformGrid { Rows=1, Margin=new Thickness(0,7,0,0) };
        actions.Children.Add(ButtonText("‹  Danh sách","Quay lại",()=>{previewId="";DrawSelector();}));
        actions.Children.Add(ButtonText("Ghim cấp " + lv,"Thay bài đang ghim",()=>ChooseComp(id,previewPage),true));
        col.Children.Add(actions);
    }
    void DrawFlex(StackPanel body,J b,string id)
    {
        var units = data.GetProperty("units");
        var flex = data.GetProperty("comps").EnumerateArray().First(c=>c.GetProperty("id").GetString()==id).GetProperty("flex");
        body.Children.Add(Txt("ĐỒ FLEX                         TẠO TÁC",12,Gold,true));
        foreach (var cell in b.GetProperty("cells").EnumerateArray().Where(c=>c.ValueKind==System.Text.Json.JsonValueKind.Object && c.GetProperty("items").GetArrayLength()>0))
        {
            string uid = cell.GetProperty("u").GetString()!;
            var u = units.GetProperty(uid);
            var opts = flex.TryGetProperty(uid,out var gear) ? gear : u.GetProperty("flex");
            var row = new StackPanel { Orientation=Orientation.Horizontal, Margin=new Thickness(0,3,0,3) };
            row.Children.Add(PreviewIcon(uid,u,34));
            row.Children.Add(new TextBlock {Text=u.GetProperty("n").GetString(), Width=82, TextTrimming=TextTrimming.CharacterEllipsis, VerticalAlignment=VerticalAlignment.Center,Foreground=Brushes.White});
            foreach(string group in new[]{"normal","artifacts"})
            {
                row.Children.Add(new Border { Width=1, Margin=new Thickness(4,3,4,3), Background=ColorOf(group=="normal"?Gold:"#C3A2FF") });
                foreach(var v in opts.GetProperty(group).EnumerateArray().Take(3))
                {
                    var items=data.GetProperty("items");
                    string key=v.GetProperty("id").GetString()!;
                    var icon=PreviewIcon(key,items.GetProperty(key),30);
                    icon.ToolTip += " · " + (v.TryGetProperty("old",out var old) ? "Thay "+items.GetProperty(old.GetString()!).GetProperty("n").GetString() :
                        v.GetProperty("source").GetString() switch { "unit"=>"Theo tướng", "pair"=>"Theo bài", _=>"Theo vai trò" });
                    row.Children.Add(icon);
                }
            }
            body.Children.Add(row);
        }
        body.Children.Add(Txt("TƯỚNG THAY THẾ",12,Gold,true));
        foreach(var v in b.GetProperty("swaps").EnumerateArray())
        {
            var row = new StackPanel {Orientation=Orientation.Horizontal,Margin=new Thickness(0,3,0,3)};
            foreach(var k in new[]{"out","add"})
            {
                string key=v.GetProperty(k).GetString()!;
                var u=units.GetProperty(key);
                row.Children.Add(PreviewIcon(key,u,31));
                var name=Txt((k=="out"?"Rút ":"Thêm ")+u.GetProperty("n").GetString(),13,k=="out"?"#FFA8AA":"#91E4C3",true);
                name.Width=124;
                row.Children.Add(name);
            }
            body.Children.Add(row);
            body.Children.Add(Txt(v.TryGetProperty("count",out var samples) ? $"Biến thể cùng cấp · {samples.GetInt32():N0} mẫu" : "Gợi ý theo vai trò",11,Secondary));
        }
    }
    void DrawRoster(StackPanel body,J b,J entry,int lv)
    {
        var wrap = new WrapPanel();
        foreach (var cell in b.GetProperty("cells").EnumerateArray().Where(c=>c.ValueKind==System.Text.Json.JsonValueKind.Object)
            .OrderByDescending(c=>c.GetProperty("items").GetArrayLength()))
        {
            string uid = cell.GetProperty("u").GetString()!;
            var u = data.GetProperty("units").GetProperty(uid);
            var row = new DockPanel { Width=174, Margin=new Thickness(0,3,2,3) };
            row.Children.Add(PreviewIcon(uid,u,43));
            var info = new StackPanel();
            bool triple = entry.GetProperty("targets").EnumerateArray().Any(t=>t.GetString()==uid);
            info.Children.Add(ShortText((triple ? "★★★ " : "") + u.GetProperty("n").GetString(),12,triple ? Gold : "#F4F4F4",true));
            var gear = new StackPanel { Orientation=Orientation.Horizontal };
            foreach(var item in cell.GetProperty("items").EnumerateArray())
            {
                string key=item.GetString()!;
                gear.Children.Add(PreviewIcon(key,data.GetProperty("items").GetProperty(key),25));
            }
            info.Children.Add(gear);
            row.Children.Add(info);
            wrap.Children.Add(row);
        }
        body.Children.Add(wrap);
        var route = tockers ? trialSteps[StageFor(lv)] : entry.GetProperty("steps").EnumerateArray()
            .OrderBy(t=>Math.Abs(t[2].GetInt32()-lv)).First();
        body.Children.Add(Txt(route[0].GetString()+"   ·   "+b.GetProperty("source").GetString(),13,Gold,true));
        body.Children.Add(Txt(route[1].GetString()!,13));
    }
}
