using System.Text.Json;
using J = System.Text.Json.JsonElement;
using Slot = (string Unit, string Target, int Copy);

namespace TftDesk;

sealed partial class OverlayManager
{
    ItemVision? itemVision;
    readonly Scan itemScan = new();
    string[] rack = [], worn = [], pendingRack = [], pendingWorn = [];
    HashSet<Slot> observedGear = [];
    readonly HashSet<Slot> ignoredGear = [];

    void ClearEquipment()
    {
        rack = worn = pendingRack = pendingWorn = [];
        observedGear.Clear();
        ignoredGear.Clear();
        itemScan.Next = 0;
    }

    void PollEquipment(int w, int h)
    {
        if (!visible || !Ready || labelMode || augmentTracker.Active || itemVision is not { } vision ||
            shopNamesOnScreen == 0 || w < h || w > 5120 || h > 2880) return;
        int top = h/6, width = w*9/10, height = h*77/100-top;
        StartScan<ItemVision.Reading?>(itemScan,w,h,720,(window,_) =>
        {
            var pixels = LevelReader.CaptureVisible(window,0,top,width,height);
            return Task.FromResult(pixels == null ? null : vision.Read(pixels,width,top,h));
        }, sample =>
        {
            if (sample != null && visible && Ready && !labelMode && !augmentTracker.Active) ObserveEquipment(sample);
        });
    }

    void ObserveEquipment(ItemVision.Reading sample)
    {
        static bool Stable(string[] sample,ref string[] pending,ref string[] current)
        {
            bool accept = !sample.SequenceEqual(current) && sample.SequenceEqual(pending);
            pending = sample;
            if (accept) current = sample;
            return accept;
        }
        bool changed = Stable(sample.Rack,ref pendingRack,ref rack);
        changed |= Stable(sample.Worn,ref pendingWorn,ref worn);
        if (!changed) return;
        ignoredGear.RemoveWhere(slot=>!worn.Contains(slot.Target));
        tipLayout = default;
        if (visible && Ready) DrawPanel();
    }

    // Consume a visible item once even when the plan calls for repeated copies.
    // Keep this separate from a player's explicit choice of recipient or substitute.
    HashSet<Slot> SeenSlots(IEnumerable<J> cells)
    {
        var result = new HashSet<Slot>();
        if (worn.Length == 0) return result;
        var counts = worn.CountBy(id=>id).ToDictionary();
        foreach (var item in confirmedItems.Values)
            if (counts.ContainsKey(item)) counts[item]--;
        foreach (var cell in cells.Where(c=>c.ValueKind == JsonValueKind.Object)
                     .OrderByDescending(c=>confirmedStars.GetValueOrDefault(UnitId(c))))
        {
            int index = 0;
            foreach (var value in cell.GetProperty("items").EnumerateArray())
            {
                string id = value.GetString()!;
                var slot = ItemSlot(cell,id,index++);
                if (ignoredGear.Contains(slot) || confirmedItems.ContainsKey(slot) || counts.GetValueOrDefault(id) <= 0) continue;
                if (result.Add(slot)) counts[id]--;
            }
        }
        return result;
    }

    string ItemStatus(HoverTarget target)
    {
        var slot = ItemSlot(target.Cell,target.Item!,target.Slot);
        return confirmedItems.ContainsKey(slot) ? "Đã xác nhận người cầm" :
            observedGear.Contains(slot) ? "Đã thấy món này trên sân" :
            rack.Contains(slot.Target) ? "Đang có trong kho" : "Trang bị đề xuất";
    }

    static bool InRack(string[] pieces,string a,string b) =>
        pieces.Contains(a) && (a==b ? pieces.Count(x=>x==a)>=2 : pieces.Contains(b));

    // Use the displayed roster only for live advice. A scheduled checkpoint can
    // describe a future team, so browsing it must keep its original recipe.
    J LiveGear(J original)
    {
        if (rack.Length==0 && worn.Length==0 && confirmedItems.Count==0 && confirmedStars.Count==0) return original;
        var items = data.GetProperty("items");
        var units = data.GetProperty("units");
        string Name(string id) => items.GetProperty(id).GetProperty("n").GetString()!;
        var cells = Current.GetProperty("cells").EnumerateArray().Where(c=>c.ValueKind==JsonValueKind.Object).ToArray();
        string? carry = pinned.TryGetProperty("damage",out var damage) ? damage.GetString() : null;
        var preferred = original.GetArrayLength()>3 ? original[3].GetString() : null;
        int best = int.MinValue;
        J chosen = default;
        foreach (var cell in cells)
        {
            string owner = UnitId(cell);
            int stars = confirmedStars.GetValueOrDefault(owner);
            if (stars==0 && confirmedStars.ContainsKey(owner)) continue;
            bool tank = units.GetProperty(owner).GetProperty("role").GetString()!.Contains("Tank");
            var slots = cell.GetProperty("items").EnumerateArray()
                .Select((v,i)=>ItemSlot(cell,v.GetString()!,i)).ToArray();
            bool Done(Slot slot) => confirmedItems.ContainsKey(slot) || observedGear.Contains(slot);
            int used = slots.Count(Done);
            for (int i=0; i<slots.Length; i++)
            {
                var slot = slots[i];
                if (Done(slot)) continue;
                foreach (string key in EquippableOptions(new HoverTarget(cell,slot.Target,i)).Distinct())
                {
                    bool substitute = key!=slot.Target;
                    bool available = rack.Contains(key);
                    var recipe = Recipe(items.GetProperty(key));
                    string? missing = null;
                    bool ready = false;
                    if (!available && recipe is [var a,var b])
                    {
                        ready = InRack(rack,a,b);
                        if (!ready) missing = rack.Contains(a) ? b : rack.Contains(b) ? a : null;
                    }
                    if (substitute && !available && !ready || !available && recipe.Length!=2) continue;
                    int score = (available ? 115 : ready ? 95 : missing!=null ? 40 : 0) +
                        (stars>0 ? 48+stars*4 : 0) + (owner==carry ? 18 : tank ? 13 : 6) +
                        (owner==preferred ? 5 : 0) - i*2 - used*12 - (substitute ? 10 : 0);
                    if (score<=best) continue;
                    best=score;
                    string who=UnitName(owner), what=Name(key);
                    string brief, text;
                    if (available)
                    {
                        brief=stars>0 ? $"Trong kho · Đưa cho {who}" : $"Giữ cho {who}";
                        text=stars>0 ? $"Trong kho đã có {what}. Hãy đưa cho {who}." : $"Để dành {what} trong kho cho {who} khi có tướng này.";
                    }
                    else if (ready)
                    {
                        brief=stars>0 ? $"Ghép ngay cho {who}" : $"Đủ mảnh · Chờ {who}";
                        text=$"Kho đã đủ {Name(recipe[0])} và {Name(recipe[1])}. " +
                            (stars>0 ? $"Ghép {what} cho {who}." : $"Chờ có {who} rồi ghép {what}.");
                    }
                    else if (missing!=null)
                    {
                        brief=$"{who} · Cần {Name(missing)}";
                        text=$"Tìm thêm {Name(missing)} để ghép {what} cho {who}.";
                    }
                    else
                    {
                        brief=$"Ưu tiên cho {who}";
                        text=$"Ưu tiên {what} cho {who} khi có đủ {Name(recipe[0])} và {Name(recipe[1])}.";
                    }
                    if (substitute) text+=$" Có thể dùng món này thay {Name(slot.Target)}.";
                    chosen=JsonSerializer.SerializeToElement(new object[]{ "Trang bị",text,key,owner,new {brief,available,missing} });
                }
            }
        }
        return chosen;
    }
}
