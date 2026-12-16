using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using J = System.Text.Json.JsonElement;

namespace TftDesk;

sealed partial class OverlayManager
{
    bool carouselOpen, fullItems;
    string heldPart = "";
    long lastCarouselSeen;

    bool CarouselRound => !tockers && detectedRound >= 24 && detectedRound % 10 == 4;

    void SetCarousel(bool open)
    {
        carouselOpen = open && !tockers;
        heldPart = "";
        fullItems = detectedRound >= 54;
        lastCarouselSeen = Environment.TickCount64;
        tipLayout = default;
    }

    void ToggleCarousel()
    {
        if (tockers) return;
        SetCarousel(!carouselOpen);
        DrawTips();
    }

    sealed record CarouselPick(string Take, string Partner, string Result, string Owner, int Weight);

    // The shortlist uses the last stable rack before the carousel opens.
    (CarouselPick[] Items, J[] Champions) CarouselOptions()
    {
        var items = data.GetProperty("items");
        var units = data.GetProperty("units");
        var board = pinned.GetProperty("boards")[pinned.GetProperty("page").GetInt32()];
        bool draft = board.GetProperty("source").GetString() == "Bản nháp";
        var plan = !draft && library.TryGetValue(comp, out var guide) ? guide : pinned;
        var goals = plan.GetProperty("cells").EnumerateArray().Where(IsCell).ToArray();
        var current = Current.GetProperty("cells").EnumerateArray().Where(IsCell).ToArray();
        static bool IsCell(J cell) => cell.ValueKind == JsonValueKind.Object;
        int Cost(J cell) => units.GetProperty(UnitId(cell)).GetProperty("cost").GetInt32();
        bool Tank(J cell) => units.GetProperty(UnitId(cell)).GetProperty("role").GetString()!.Contains("Tank");
        var carry = !draft && plan.TryGetProperty("damage", out var damage) ? damage.GetString() :
            goals.FirstOrDefault(c => !Tank(c) && c.GetProperty("items").GetArrayLength() > 0) is { ValueKind: JsonValueKind.Object } first
                ? UnitId(first) : "";
        var weights = new Dictionary<string, int>();
        var build = data.GetProperty("comps").EnumerateArray().FirstOrDefault(c => c.GetProperty("id").GetString() == comp);
        if (!draft && build.ValueKind == JsonValueKind.Object && build.TryGetProperty("priority", out var priority))
            foreach (var part in priority.EnumerateArray())
                weights[part[0].GetString()!] = part[1].GetInt32();

        var possible = new List<CarouselPick>();
        var wornTargets = SeenSlots(goals);
        foreach (var cell in goals)
        {
            string owner = UnitId(cell);
            var equipped=Equipped(owner);
            string? attached=equipped.FirstOrDefault(id=>id.StartsWith("DA_Component_"));
            if(equipped.Length>=3 && (attached==null || fullItems))continue;
            int slot = 0;
            foreach (var gear in cell.GetProperty("items").EnumerateArray())
            {
                var result = gear.GetString()!;
                int index = slot++;
                var target=ItemSlot(cell,result,index);
                if (confirmedItems.ContainsKey(target) || wornTargets.Contains(target) || rack.Contains(result)) continue;
                var item = items.GetProperty(result);
                var recipe = Recipe(item);
                if (recipe.Length != 2) continue;
                int weight = (owner == carry ? 24 : Tank(cell) ? 15 : 9) - index * 2 + confirmedStars.GetValueOrDefault(owner)*3;
                if(attached!=null)
                {
                    if(!recipe.Contains(attached) || fullItems)continue;
                    var other=recipe[0]==attached?recipe[1]:recipe[0];
                    if(rack.Contains(other))continue;
                }
                else if (heldPart.Length==0 && InRack(rack,recipe[0],recipe[1])) continue;
                if (fullItems) possible.Add(new(result, "", result, owner, weight));
                else
                {
                    foreach (var part in recipe.Distinct())
                    {
                        var partner = recipe[0] == part ? recipe[1] : recipe[0];
                        if(attached!=null && partner!=attached)continue;
                        if (heldPart.Length > 0 && partner != heldPart) continue;
                        int bonus = attached==partner ? 50 : heldPart.Length==0 && rack.Contains(partner) ? 40 : 0;
                        possible.Add(new(part, partner, result, owner, weight + weights.GetValueOrDefault(part) + bonus));
                    }
                }
            }
        }
        var ranked = possible.GroupBy(p => p.Take)
            .Select(group => {
                var best = group.MaxBy(p => p.Weight)!;
                // Favour a component that also completes other outstanding builds.
                return best with { Weight = best.Weight + Math.Min(group.Count() - 1, 4) * 2 };
            }).OrderByDescending(p => p.Weight).ToArray();
        // Two opposite halves of one recipe are the same plan. Prefer a
        // different completed item for the fallback when one is available.
        var picks = ranked.DistinctBy(p => p.Result).Take(2).ToArray();

        int stage = detectedRound / 10;
        int maxCost = stage switch { 2 => 3, 3 => 4, _ => 5 };
        var onBoard = current.Select(UnitId).ToHashSet();
        var longTerm = goals.Select(UnitId).ToHashSet();
        var targets = Targets();
        var champions = goals.Concat(draft ? [] : current).DistinctBy(UnitId)
            .Where(c => Cost(c) > 0 && Cost(c) <= maxCost && !CompletedUnit(c) &&
                (targets.Contains(UnitId(c)) || confirmedStars.GetValueOrDefault(UnitId(c)) > 0 ||
                 units.GetProperty(UnitId(c)).GetProperty("unlock").GetString() == ""))
            .OrderByDescending(c => targets.Contains(UnitId(c)) && confirmedStars.GetValueOrDefault(UnitId(c)) > 0)
            .ThenByDescending(c => UnitId(c) == carry)
            .ThenByDescending(c => targets.Contains(UnitId(c)))
            .ThenByDescending(c => longTerm.Contains(UnitId(c)))
            .ThenByDescending(c => c.GetProperty("items").GetArrayLength())
            .ThenByDescending(c => onBoard.Contains(UnitId(c)))
            .ThenByDescending(Cost).Take(2).ToArray();
        return (picks, champions);
    }

    FrameworkElement CarouselCard()
    {
        var items = data.GetProperty("items");
        var units = data.GetProperty("units");
        string ItemName(string key) => items.GetProperty(key).GetProperty("n").GetString()!;
        string UnitName(string key) => units.GetProperty(key).GetProperty("n").GetString()!;
        var stack = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(9, 6, 7, 5) };
        var close = ButtonText("×", "Đóng đi chợ · Alt + G", ToggleCarousel);
        close.Width = 26;
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        var mode = ButtonText(fullItems ? "Xem mảnh" : "Xem đồ ghép", "Đổi loại trang bị cần tìm", () =>
        {
            fullItems = !fullItems;
            DrawTips();
        });
        mode.Margin = new Thickness(0,0,5,0);
        DockPanel.SetDock(mode, Dock.Right);
        header.Children.Add(mode);
        var label = Txt(CarouselRound ? $"Đi chợ  ·  {detectedRound/10}-4" : "Đi chợ  ·  Xem trước", 14, Gold, true);
        label.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(label);
        stack.Children.Add(header);
        if (!fullItems)
        {
            var parts = new StackPanel();
            parts.Children.Add(Txt(heldPart == "" ? rack.Any(s=>s.StartsWith("DA_Component_")) ?
                "Mảnh trong kho · Chọn để lọc" : "Chọn mảnh bạn đang có" : $"Đang có {ItemName(heldPart)}  ·  Bấm lại để bỏ", 12, Muted));
            var choices = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
            foreach (var entry in items.EnumerateObject().Where(i => i.Value.GetProperty("group").GetString() == "Mảnh trang bị"))
            {
                string key = entry.Name;
                var icon = Control(Icon(key, 21), ItemName(key), () =>
                {
                    heldPart = heldPart == key ? "" : key;
                    DrawTips();
                }, heldPart == key);
                icon.Padding = new Thickness(2);
                if (heldPart=="" && rack.Contains(key)) icon.BorderBrush=ColorOf(Gold);
                icon.Margin = new Thickness(1);
                choices.Children.Add(icon);
            }
            parts.Children.Add(choices);
            stack.Children.Add(Detail(parts, 4));
        }
        var (picks, champions) = CarouselOptions();
        for (int i = 0; i < picks.Length; i++)
        {
            var pick = picks[i];
            var row = new DockPanel();
            row.Children.Add(PreviewIcon(pick.Take, items.GetProperty(pick.Take), 32));
            var owner = PreviewIcon(pick.Owner, units.GetProperty(pick.Owner), 26);
            DockPanel.SetDock(owner, Dock.Right);
            row.Children.Add(owner);
            var copy = new StackPanel { Margin = new Thickness(5,0,3,0) };
            copy.Children.Add(Txt((i == 0 ? "Ưu tiên  ·  " : "Dự phòng  ·  ") + ItemName(pick.Take), 13, i == 0 ? Amber : White, true));
            string path = fullItems ? $"Trang bị cho {UnitName(pick.Owner)}" :
                (heldPart.Length == 0 ? $"+ {ItemName(pick.Partner)} → " : "Ghép ") + $"{ItemName(pick.Result)} cho {UnitName(pick.Owner)}";
            copy.Children.Add(Txt(path, 12, "#D9E6EF"));
            row.Children.Add(copy);
            stack.Children.Add(Detail(row));
        }
        if (picks.Length == 0)
            stack.Children.Add(Detail(BodyText(!fullItems && heldPart.Length > 0
                ? "Các món còn thiếu không dùng mảnh này. Chọn mảnh khác để so sánh."
                : "Không còn công thức cần ghép trong bài đã ghim.", 12)));
        if (champions.Length > 0)
        {
            var section = new StackPanel();
            section.Children.Add(Txt(picks.Length > 0 ? "Nếu cùng món, ưu tiên các tướng này" : "Tướng còn thiếu trong đội hình", 12, Muted));
            var row = new WrapPanel();
            foreach (var cell in champions)
            {
                string id = UnitId(cell);
                var group = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 10, 0) };
                group.Children.Add(PreviewIcon(id, units.GetProperty(id), 25));
                group.Children.Add(Center(UnitName(id), 12, White));
                row.Children.Add(group);
            }
            section.Children.Add(row);
            stack.Children.Add(Detail(section));
        }
        return Glass(stack);
    }
}
