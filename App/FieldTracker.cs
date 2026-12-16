using Bar = TftDesk.ItemVision.Bar;

namespace TftDesk;

// Local, short-lived observations. Never use a recommended build to infer who owns an item.
sealed class FieldTracker
{
    internal sealed class Track(Bar first)
    {
        public Bar Position = first;
        public string[] Gear = [];
        public string? Unit;
        public int Frames = 1, Missing;
        public bool Verified;
        public bool Visible => Frames >= 2 && Missing == 0;
    }
    readonly List<Track> tracks = [];
    public IEnumerable<Track> Visible => tracks.Where(t=>t.Visible);
    public IEnumerable<Track> Known => tracks.Where(t=>t.Unit!=null && t.Missing<3 && t.Frames>=2);
    long last, deadline;
    bool initialized;
    string? bought;
    int previousCount;
    Track? candidate;
    Track? freshBench;

    public void Clear()
    {
        tracks.Clear();
        initialized=false;
        bought=null;
        candidate=freshBench=null;
        last=deadline=0;
    }

    public void Purchase(string[] units, long now)
    {
        if(!initialized || now-last>1700 || units.Length==0) return;
        // Never attach a batch of log events (including a replay on startup).
        // The HUD can precede its purchase event by one scan. Only accept a
        // single new bench bar added to an already stable set of observations.
        bool early=freshBench is {Frames:1,Verified:false} && now-last<=520;
        bool clean=now>deadline && units.Length==1 && tracks.All(t=>t.Visible || early && t==freshBench);
        bought=clean?units[0]:null;
        previousCount=tracks.Count-(early?1:0);
        candidate=early?freshBench:null;
        freshBench=null;
        deadline=now+2400;
    }

    public void Assign(Track t,string? unit,long? resumedAt=null)
    {
        if(!tracks.Contains(t))return;
        t.Unit=unit;
        t.Verified=true;
        bought=null;
        if(resumedAt.HasValue)last=resumedAt.Value;
    }
    public void Forget(string id)
    {
        foreach(var t in tracks.Where(t=>t.Unit==id))Assign(t,null);
        if(bought==id)bought=null;
    }
    public string[] GearFor(string id) => Known.Where(t=>t.Unit==id)
        .OrderByDescending(t=>!t.Position.Bench).ThenByDescending(t=>t.Verified)
        .ThenByDescending(t=>t.Gear.Length).FirstOrDefault()?.Gear??[];

    public bool Observe(Bar[] bars,long now)
    {
        bool changed=false;
        if(initialized && now-last>4500) { Clear();changed=true; }
        var remaining=tracks.ToHashSet();
        List<Bar> fresh=[];
        void Update(Track t,Bar bar)
        {
            remaining.Remove(t);
            bool stable=t.Missing==0 && t.Position.Gear.SequenceEqual(bar.Gear);
            if(t.Missing>0 || t.Position.Bench!=bar.Bench)changed=true;
            t.Missing=0;
            t.Frames++;
            if(stable && !t.Gear.SequenceEqual(bar.Gear))
            {
                t.Gear=bar.Gear;
                changed=true;
            }
            if(t.Frames==2)changed=true;
            t.Position=bar;
        }
        // A direct swap preserves the identities of both units when a unique
        // set of icons moves and the old position takes the other set.
        var pending=bars.ToList();
        foreach(var t in tracks.Where(t=>t.Visible && t.Gear.Length>0))
        {
            if(!remaining.Contains(t) || tracks.Count(x=>x.Gear.SequenceEqual(t.Gear))!=1)continue;
            var moved=pending.Where(b=>b.Gear.SequenceEqual(t.Gear)).ToArray();
            if(moved.Length!=1 || t.Position.Distance(moved[0])<=16)continue;
            var other=remaining.FirstOrDefault(x=>x.Visible && x.Position.Distance(moved[0])<=16);
            if(other==null)continue;
            var swapped=pending.FirstOrDefault(b=>t.Position.Distance(b)<=16 && b.Gear.SequenceEqual(other.Gear));
            if(swapped==null)continue;
            Update(other,swapped);
            Update(t,moved[0]);
            pending.Remove(swapped);
            pending.Remove(moved[0]);
            changed=true;
        }
        foreach(var bar in pending)
        {
            var same=remaining.Where(t=>t.Position.Distance(bar)<=16).OrderBy(t=>t.Position.Distance(bar)).FirstOrDefault();
            if(same==null)fresh.Add(bar);
            else Update(same,bar);
        }
        // Follow a moved, equipped unit only if both sides have a unique signature.
        foreach(var bar in fresh.ToArray())
        {
            if(bar.Gear.Length==0 || bars.Count(b=>b.Gear.SequenceEqual(bar.Gear))!=1)continue;
            var matches=tracks.Where(t=>t.Gear.SequenceEqual(bar.Gear)).ToArray();
            if(matches.Length!=1 || !remaining.Contains(matches[0]))continue;
            Update(matches[0],bar);
            fresh.Remove(bar);
        }
        // Only one unadorned unit moved. Never infer a move during purchases.
        if(fresh.Count==1 && remaining.Count==1 && bought==null && now>deadline &&
           remaining.Single() is {Visible:true,Gear.Length:0} previous && fresh[0].Gear.Length==0)
        {
            Update(previous,fresh[0]);
            fresh.Clear();
        }
        foreach(var t in remaining)
        {
            if(t.Visible)changed=true;
            if(++t.Missing>=3 || t.Frames<2){tracks.Remove(t);changed|=t.Frames>=2;}
        }
        freshBench=null;
        foreach(var bar in fresh)
        {
            var t=new Track(bar);
            tracks.Add(t);
            if(initialized && fresh.Count==1 && remaining.Count==0 && bar.Bench && bought==null)freshBench=t;
            if(bought!=null && now<=deadline && fresh.Count==1 && remaining.Count==0 &&
               bars.Length==previousCount+1 && bar.Bench && candidate==null) candidate=t;
            else bought=null;
        }
        if(remaining.Count>0 || now>deadline)bought=null;
        if(bought!=null && candidate is {Visible:true,Verified:false} && tracks.Contains(candidate) &&
           bars.Length==previousCount+1 && candidate.Position.Bench)
        {
            candidate.Unit=bought;
            bought=null;
            deadline=0;
            changed=true;
        }
        last=now;
        initialized=true;
        return changed;
    }
}
