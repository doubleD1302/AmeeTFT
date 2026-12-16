using System.Text.Json;
using Bar = TftDesk.ItemVision.Bar;
using Sample = TftDesk.ItemVision.Reading;

namespace TftDesk;

sealed partial class OverlayManager
{
    void TestFieldGear()
    {
        const string mage="DA_Malzahar19",tank="DA_Amumu19",rod="DA_Component_NeedlesslyLargeRod",
            glove="DA_Component_SparringGloves",gauntlet="DA_JeweledGauntlet",armor="DA_GargoyleStoneplate";
        var tracker=new FieldTracker();
        var empty=new Bar(640,785,[]);
        tracker.Observe([],100);
        tracker.Purchase([mage],200);
        tracker.Observe([empty],300);
        if(tracker.Known.Any())throw new Exception("Early wearer match");
        tracker.Observe([empty],900);
        if(tracker.Known.Single().Unit!=mage)throw new Exception("Single fresh purchase not attributed");
        var unarmed=empty with {X=496,Y=418};
        tracker.Observe([unarmed],950);
        if(tracker.Known.Single().Unit!=mage || tracker.Known.Single().Position.Bench)
            throw new Exception("Lost fresh purchase moving onto board");
        tracker.Observe([empty],1000);
        var equipped=new Bar(640,785,[gauntlet]);
        tracker.Observe([equipped],1100);
        if(tracker.GearFor(mage).Length!=0)throw new Exception("Unstable icon accepted");
        tracker.Observe([equipped],1600);
        tracker.Observe([equipped with {X=811,Y=560}],2100);
        if(!tracker.GearFor(mage).SequenceEqual([gauntlet])||tracker.Known.Single().Position.Bench)
            throw new Exception("Equipped unit lost moving onto board");
        tracker.Clear();
        tracker.Observe([],10);
        tracker.Purchase([mage,tank],50);
        Bar[] twins=[equipped,equipped with {X=800}];
        tracker.Observe(twins,100);tracker.Observe(twins,600);
        if(tracker.Known.Any())throw new Exception("Ambiguous purchase assigned");
        tracker.Assign(tracker.Visible.First(),mage);
        tracker.Assign(tracker.Visible.Last(),tank);
        tracker.Observe([],900);tracker.Observe([],1500);tracker.Observe([],2100);
        if(tracker.Known.Any())throw new Exception("Removed units still equipped");

        void Twice(Sample s){ObserveEquipment(s);ObserveEquipment(s);}
        ResetProgress();
        ObserveUnits(new(){[tank]=2,[mage]=2,["DA_Annie19"]=1,["DA_Lux19"]=1,["DA_Ziggs19"]=1});
        var front=new Bar(690,410,[armor]);
        var back=new Bar(900,660,[rod]);
        Twice(new Sample([glove],[front,back]));
        field.Assign(field.Visible.First(),tank);
        field.Assign(field.Visible.Last(),mage);
        Twice(new Sample([glove],[front with {Gear=[rod]},back with {Gear=[armor]}]));
        if(field.Known.Single(t=>t.Unit==mage).Position.X!=front.X || !field.GearFor(tank).SequenceEqual([armor]))
            throw new Exception("Swapping positions exchanged equipment");
        Twice(new Sample([glove],[front,back]));
        RefreshProgress();
        var plan=ArrangeRoster();
        if(plan.Places.Keys.Any(id=>!HasUnit(id)) ||plan.Places.Count!=5||plan.Places.Values.Distinct().Count()!=5||
            plan.Places[tank]>=7||plan.Places[mage]<21||plan.Lead!=mage)
            throw new Exception("Positioning did not use acquired roster");
        var craft=LiveGear();
        if(craft.ValueKind!=JsonValueKind.Array||craft[3].GetString()!=mage||craft[2].GetString()!=gauntlet||
           !craft[4].GetProperty("ready").GetBoolean()||craft[4].GetProperty("attached").GetString()!=rod)
            throw new Exception("Did not combine a worn component with the rack");
        Snapshot(tips,"team-plan.png");
        zoom=true;DrawTips();Snapshot(tips,"team-zoom.png");
        zoom=false;DrawTips();
        Twice(new Sample([rod],[front,back]));
        if(LiveGear()[2].GetString()!="DA_RabadonsDeathcap")throw new Exception("Worn plus loose duplicate component");
        var full=back with {Gear=[gauntlet,"DA_StrikersFlail","DA_RabadonsDeathcap"]};
        Twice(new Sample([gauntlet],[front,full,new Bar(1100,790,[glove])]));
        var result=LiveGear();
        if(result.ValueKind==JsonValueKind.Array&&result[3].GetString()==mage)
            throw new Exception("Fourth item proposed");
        var cells=JsonSerializer.SerializeToElement(new[]{
            new {u=tank,items=new[]{gauntlet,armor}},
            new {u=mage,items=new[]{gauntlet,gauntlet}}
        });
        var seen=SeenSlots(cells.EnumerateArray());
        if(seen.Count!=2||!seen.Contains((tank,armor,0))||!seen.Contains((mage,gauntlet,0)))
            throw new Exception("Equipment crossed between units or copies");
        confirmedItems[(mage,gauntlet,0)]=gauntlet;
        if(SeenSlots(cells.EnumerateArray()).Contains((mage,gauntlet,1)))
            throw new Exception("Manual and detected items counted twice");
        gearView=true;RefreshProgress();Snapshot(tips,"equipment-list.png");
        gearView=false;RefreshProgress();Snapshot(tips,"team-full.png");
        ObserveUnits(new(){["DA_Lulu19"]=1,["DA_Aphelios19"]=1});
        var capped=ArrangeRoster();
        if(capped.Places.Count!=6 || !capped.Places.ContainsKey(mage) || !capped.Places.ContainsKey(tank))
            throw new Exception("Did not preserve on-board champions at the level cap");
        SetUnitStars(mage,0);
        if(ArrangeRoster().Places.ContainsKey(mage)||Equipped(mage).Length>0)
            throw new Exception("Sold unit still in live recommendations");
    }
}
