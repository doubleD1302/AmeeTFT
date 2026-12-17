using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using J = System.Text.Json.JsonElement;

namespace TftDesk;

sealed partial class OverlayManager
{
    readonly Window progressMenu = Float(257);
    readonly Dictionary<string, int> confirmedStars = [];
    readonly Dictionary<(string Unit, string Target, int Copy), string> confirmedItems = [];

    static string UnitId(J cell) => cell.GetProperty("u").GetString()!;
    int RequiredStars(J cell) => Math.Max(2, Targets().Contains(UnitId(cell)) ? 3 : cell.GetProperty("stars").GetInt32());
    bool CompletedUnit(J cell) => confirmedStars.GetValueOrDefault(UnitId(cell)) >= RequiredStars(cell);

    bool CompletedShopName(string name)
    {
        if (Scouting || !Ready) return false;
        var units = data.GetProperty("units");
        var matching = Current.GetProperty("cells").EnumerateArray()
            .Concat(pinned.GetProperty("cells").EnumerateArray())
            .Where(c => c.ValueKind == JsonValueKind.Object && ShopName(units.GetProperty(UnitId(c)).GetProperty("n").GetString()!) == name)
            .ToArray();
        return matching.Length > 0 && matching.All(CompletedUnit);
    }

    static (string Unit, string Target, int Copy) ItemSlot(J cell, string item, int slot)
    {
        int copy = cell.GetProperty("items").EnumerateArray().Take(slot).Count(v => v.GetString() == item);
        return (UnitId(cell), item, copy);
    }

    void ResetProgress()
    {
        confirmedStars.Clear();
        confirmedItems.Clear();
        ClearEquipment();
        tipLayout = default;
        progressMenu.Hide();
    }

    void ObserveUnits(Dictionary<string,int> updates)
    {
        if (data.ValueKind != JsonValueKind.Object) return;
        var units = data.GetProperty("units");
        bool changed = false;
        var purchases=updates.Where(x=>x.Value==1 && units.TryGetProperty(x.Key,out _)).Select(x=>x.Key).ToArray();
        field.Purchase(purchases,Environment.TickCount64);
        if(purchases.Length>0)lastPurchase=Environment.TickCount64;
        if(Scouting && purchases.Length>0)
        {
            var remaining=offers.ToList();
            foreach(var id in purchases)changed|=remaining.Remove(ShopKey(id));
            offers=remaining.ToArray();
        }
        foreach (var (id, stars) in updates)
        {
            if (!units.TryGetProperty(id,out _) || confirmedStars.GetValueOrDefault(id) >= stars) continue;
            confirmedStars[id] = stars;
            if(Archive.Current is {} game)
            {
                game.Stars[id]=Math.Max(game.Stars.GetValueOrDefault(id),stars);
                if(stars>1 && game.At(detectedRound) is {} row && !row.Upgrades.Contains(id))row.Upgrades.Add(id);
            }
            changed = true;
        }
        if (!changed) return;
        shopScan.Next = 0;
        tipLayout = default;
        if (visible && Ready) DrawPanel();
        else if (Scouting) { suggestionKey = ""; RefreshSuggestions(); }
    }

    IEnumerable<string> EquippableOptions(HoverTarget target)
    {
        yield return target.Item!;
        foreach (string kind in new[] { "normal", "artifacts" })
            foreach (var option in GearOptions(target.Cell, kind, target.Item))
                yield return option.GetProperty("id").GetString()!;
    }

    void CloseProgress()
    {
        progressMenu.Hide();
    }

    void RefreshProgress()
    {
        rosterFingerprint=null;
        CloseProgress();
        tipLayout = default;
        shopMarks.Hide();
        shopScan.Next = 0;
        if(Scouting){suggestionKey="";RefreshSuggestions();}
        else if(Ready)DrawPanel();
    }

    void SetUnitStars(string id,int value)
    {
        confirmedStars[id]=value;
        if(value==0)
        {
            field.Forget(id);
            foreach(var key in confirmedItems.Keys.Where(k=>k.Unit==id).ToArray())confirmedItems.Remove(key);
            ignoredGear.RemoveWhere(k=>k.Unit==id);
        }
        RefreshProgress();
    }

    void EditLevel()
    {
        if (progressMenu.IsVisible) { CloseProgress(); return; }
        ShowProgress(LevelChooser(), panel.Left + panel.Width - progressMenu.Width - 7, panel.Top + 38);
    }

    StackPanel LevelChooser()
    {
        var guide = library.GetValueOrDefault(comp, pinned);
        int mainLevel = guide.GetProperty("boards")[guide.GetProperty("page").GetInt32()].GetProperty("lv").GetInt32();
        var body = new StackPanel();
        var top = new DockPanel();
        var close = ButtonText("×", "Đóng bộ chọn cấp", CloseProgress);
        close.Width = 24;
        DockPanel.SetDock(close, Dock.Right);
        top.Children.Add(close);
        top.Children.Add(Txt("Đội hình theo cấp", 14, "#F4FFFA", true));
        body.Children.Add(top);
        body.Children.Add(Txt(automatic
            ? "Chưa đọc đúng cấp? Trỏ vào số cấp trong game rồi nhấn Alt + L."
            : "Đang chọn cấp thủ công.", 12, Secondary));
        var choices = new System.Windows.Controls.Primitives.UniformGrid { Columns = 6, Margin = new Thickness(0, 3, 0, 3) };
        for (int i = 0; i < Boards.GetArrayLength(); i++)
        {
            int index = i;
            int level = Boards[i].GetProperty("lv").GetInt32();
            bool main = level == mainLevel;
            var number = Center(level.ToString(), main ? 14 : 12, main ? Amber : i == page ? Ink : "#F1F1F3");
            var option = Control(number, "Xem sơ đồ cấp này", () =>
            {
                ChangeLevel(index - page);
                CloseProgress();
            }, i == page && !main);
            if (main)
            {
                option.BorderBrush = ColorOf(i == page ? Gold : "#B48B4D");
                if (i == page) option.BorderThickness = new Thickness(2);
            }
            option.Margin = new Thickness(1);
            choices.Children.Add(option);
        }
        body.Children.Add(choices);
        if (Multiple) body.Children.Add(ButtonText(automatic ? "Tắt theo dõi tự động" : "Bật theo dõi tự động", "Alt + T", () =>
        {
            ToggleTracking();
            CloseProgress();
        }));
        return body;
    }

    void EditProgress(HoverTarget target)
    {
        if (progressMenu.IsVisible) { CloseProgress(); return; }
        if (locked || !GetCursorPos(out var cursor)) return;
        var cell = target.Cell;
        string id = UnitId(cell);
        var unit = data.GetProperty("units").GetProperty(id);
        var body = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        var close = ButtonText("×", "Đóng tiến độ", CloseProgress);
        close.Width = 24;
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        header.Children.Add(Txt(unit.GetProperty("n").GetString()!, 14, "#F4FFFA", true));
        body.Children.Add(header);
        if (target.Item is { } item)
        {
            var slot = ItemSlot(cell, item, target.Slot);
            string? currentItem = confirmedItems.GetValueOrDefault(slot);
            var items = data.GetProperty("items");
            body.Children.Add(Txt("Chọn món đang mang", 12, Secondary));
            foreach (var choice in EquippableOptions(target).Distinct())
            {
                var entry = items.GetProperty(choice);
                var content = new DockPanel();
                content.Children.Add(PreviewIcon(choice, entry, 22));
                content.Children.Add(Txt(entry.GetProperty("n").GetString()!, 12,
                    choice == currentItem ? Ink : "#F4FFFA", true));
                var option = Control(content, "Xác nhận đã mang món này", () =>
                {
                    confirmedItems[slot] = choice;
                    ignoredGear.Remove(slot);
                    RefreshProgress();
                }, choice == currentItem);
                option.Margin = new Thickness(0, 2, 0, 0);
                body.Children.Add(option);
            }
            body.Children.Add(ButtonText("Chưa có đồ", "Bỏ xác nhận ô này", () =>
            {
                confirmedItems.Remove(slot);
                if (field.GearFor(id).Contains(item)) ignoredGear.Add(slot);
                RefreshProgress();
            }));
            if (ignoredGear.Contains(slot) || currentItem != null)
                body.Children.Add(ButtonText("Theo dõi tự động", "Dùng lại nhận diện trên sân", () =>
                {
                    confirmedItems.Remove(slot);
                    ignoredGear.Remove(slot);
                    RefreshProgress();
                }));
        }
        else
        {
            int current = confirmedStars.GetValueOrDefault(id);
            body.Children.Add(Txt($"Sao đang có · Mục tiêu {RequiredStars(cell)}★", 12, Secondary));
            var options = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
            for (int stars = 0; stars <= RequiredStars(cell); stars++)
            {
                int value = stars;
                var option = ButtonText(value == 0 ? "Chưa có" : $"{value}★", "Xác nhận số sao",
                    ()=>SetUnitStars(id,value), value == current);
                option.Margin = new Thickness(2);
                options.Children.Add(option);
            }
            body.Children.Add(options);
        }
        var point = panel.PointFromScreen(new Point(cursor.X, cursor.Y));
        ShowProgress(body, panel.Left + point.X + 9, panel.Top + point.Y + 9);
    }

    void ShowProgress(StackPanel body, double x, double y)
    {
        progressMenu.Content = Tile(body, "#F2141D22", "#51716A", 9, 8);
        var root = (FrameworkElement)progressMenu.Content;
        root.Measure(new Size(progressMenu.Width, double.PositiveInfinity));
        progressMenu.Left = Math.Clamp(x, frame.Left, Math.Max(frame.Left, frame.Right - progressMenu.Width));
        progressMenu.Top = Math.Clamp(y, frame.Top, Math.Max(frame.Top, frame.Bottom - root.DesiredSize.Height));
        var handle = new WindowInteropHelper(progressMenu).EnsureHandle();
        SetWindowLong(handle, -20, (GetWindowLong(handle, -20) | 0x08000000) & ~0x20);
        inspector.Hide();
        progressMenu.Show();
        RaiseWithoutFocus(progressMenu);
    }
}
