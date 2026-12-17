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
        public string? Proposed;
        public bool FromLook;
        public long FirstSeen;
        public bool Visible => Frames >= 2 && Missing == 0;
    }
    readonly List<Track> tracks = [];
    public IEnumerable<Track> Visible => tracks.Where(t=>t.Visible);
    public IEnumerable<Track> Stable => tracks.Where(t=>t.Frames>=2 && t.Missing<3);
    public IEnumerable<Track> Known => tracks.Where(t=>t.Unit!=null && t.Missing<3 && t.Frames>=2);
    long last, deadline;
    bool initialized;
    // Never learn from guesses based only on appearance. Keep one compact
    // descriptor per named unit, not a history of images.
    readonly Dictionary<string,float[]> examples=[];
    readonly Queue<(string Unit,long At)> arrivals=[];
    readonly List<Track> incoming=[];
    (string? Unit,long At) shopHint;
    public void MissingOffer(string unit,long now)
    {
        if(initialized && arrivals.Count==0 && now-last<1600)shopHint=(unit,now);
    }

    public void Clear()
    {
        tracks.Clear();
        initialized=false;
        examples.Clear();
        shopHint=default;
        arrivals.Clear();
        incoming.Clear();
        last=deadline=0;
    }

    public void Purchase(string[] units, long now)
    {
        if(!initialized || now-last>1800 || units.Length==0)return;
        shopHint=default;
        // Never infer ordering within a batch, or replay events from before startup.
        if(units.Length!=1 || arrivals.Count>=5){arrivals.Clear();incoming.Clear();return;}
        arrivals.Enqueue((units[0],now));
        deadline=now+1900;
    }

    public void Assign(Track t,string? unit,long? resumedAt=null)
    {
        if(!tracks.Contains(t))return;
        if(t.Unit!=null && t.Unit!=unit)examples.Remove(t.Unit);
        t.Unit=unit;
        t.Verified=true;
        t.FromLook=false;
        t.Proposed=null;
        if(unit!=null && t.Position.Look!=null)examples[unit]=t.Position.Look;
        incoming.Remove(t);
        shopHint=default;
        arrivals.Clear();
        if(resumedAt.HasValue)last=resumedAt.Value;
    }
    public void Forget(string id)
    {
        foreach(var t in tracks.Where(t=>t.Unit==id))Assign(t,null);
        examples.Remove(id);
        if(arrivals.Any(a=>a.Unit==id))arrivals.Clear();
    }
    public string[] GearFor(string id) => Known.Where(t=>t.Unit==id)
        .OrderByDescending(t=>!t.Position.Bench).ThenByDescending(t=>t.Verified)
        .ThenByDescending(t=>t.Gear.Length).FirstOrDefault()?.Gear??[];

    public bool Observe(Bar[] bars,long now)
    {
        bool changed=false;
        if(initialized && now-last>4500)
        {
            tracks.Clear();arrivals.Clear();incoming.Clear();shopHint=default;initialized=false;changed=true;
        }
        while(arrivals.TryPeek(out var evt) && now-evt.At>1900)arrivals.Dequeue();
        var remaining=tracks.ToHashSet();
        List<Bar> fresh=[];
        void Update(Track t,Bar bar)
        {
            remaining.Remove(t);
            bool stable=t.Missing==0 && t.Position.Gear.SequenceEqual(bar.Gear);
            if(t.Position.Bench!=bar.Bench)changed=true;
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
        // Track unarmed swaps only when both appearances cross-match with
        // a clear advantage over remaining in their old positions.
        foreach(var t in tracks.Where(t=>t.Visible && t.Unit!=null && t.Position.Look!=null))
        {
            if(!remaining.Contains(t))continue;
            var here=pending.FirstOrDefault(b=>b.Distance(t.Position)<=20);
            if(here==null || ItemVision.Similarity(here.Look,t.Position.Look)>.76f)continue;
            var moved=pending.Where(b=>ItemVision.Similarity(b.Look,t.Position.Look)>.89f).ToArray();
            if(moved.Length!=1)continue;
            var other=remaining.FirstOrDefault(x=>x!=t && x.Visible && x.Position.Distance(moved[0])<=20);
            if(other==null || ItemVision.Similarity(other.Position.Look,here.Look)<.89f)continue;
            Update(t,moved[0]); Update(other,here);
            pending.Remove(moved[0]); pending.Remove(here);
            changed=true;
        }
        foreach(var bar in pending)
        {
            var same=remaining.Where(t=>t.Position.Bench==bar.Bench && t.Position.Distance(bar)<=
                (bar.Bench?24:36)).OrderBy(t=>t.Position.Distance(bar)).FirstOrDefault();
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
        if(fresh.Count==1 && remaining.Count==1 && arrivals.Count==0 && now>deadline &&
           remaining.Single() is {Visible:true,Gear.Length:0} previous && fresh[0].Gear.Length==0 &&
           (previous.Position.Look==null || fresh[0].Look==null || ItemVision.Similarity(previous.Position.Look,fresh[0].Look)>.73f))
        {
            Update(previous,fresh[0]);
            fresh.Clear();
        }
        foreach(var t in remaining)
        {
            if(++t.Missing>=3 || t.Frames<2){tracks.Remove(t);changed|=t.Frames>=2;}
        }
        incoming.RemoveAll(t=>!tracks.Contains(t) || t.Verified || !t.Position.Bench || now-t.FirstSeen>2100);
        int newBench=fresh.Count(b=>b.Bench);
        bool clean=initialized && newBench==1 && !remaining.Any(t=>t.Position.Bench && t.Missing==1);
        if(newBench>1){incoming.Clear();arrivals.Clear();}
        foreach(var bar in fresh)
        {
            var t=new Track(bar){FirstSeen=now};
            tracks.Add(t);
            if(clean && bar.Bench)incoming.Add(t);
        }
        // Fighting units can move or disappear while a bench purchase settles.
        // Pair only distinct arrivals in separate frames, including late audio.
        while(arrivals.TryPeek(out var ev) && incoming.Count>0)
        {
            var candidate=incoming[0];
            if(ev.At-candidate.FirstSeen>720){incoming.RemoveAt(0);continue;}
            if(!candidate.Visible)break;
            candidate.Unit=ev.Unit;
            candidate.FromLook=false;
            if(candidate.Position.Look!=null)examples[ev.Unit]=candidate.Position.Look;
            arrivals.Dequeue();
            incoming.RemoveAt(0);
            if(arrivals.Count==0)deadline=0;
            changed=true;
        }
        // A single missing shop card is not a purchase. Require a corresponding
        // newly occupied bench slot and give the audio event first refusal.
        if(shopHint.Unit is {} shopId && arrivals.Count==0 && now-shopHint.At is >=250 and <1500 &&
            incoming.Count==1 && incoming[0] is {Visible:true,Verified:false,Unit:null} added &&
            Math.Abs(added.FirstSeen-shopHint.At)<920 && added.Gear.Length==0)
        {
            added.Unit=shopId;
            incoming.Clear();
            shopHint=default;
            changed=true;
        }
        foreach(var t in tracks)
        {
            if(!t.Visible || t.Unit!=null || t.Verified || t.Position.Look==null || incoming.Contains(t)&&arrivals.Count>0)continue;
            string? best=null;
            float score=0,next=0;
            foreach(var (unit,look) in examples)
            {
                float fit=ItemVision.Similarity(t.Position.Look,look);
                if(fit>score){next=score;score=fit;best=unit;}
                else next=Math.Max(fit,next);
            }
            if(score<.885f || score-next<.07f)best=null;
            if(best!=null && best==t.Proposed)
            {
                t.Unit=best;t.FromLook=true;incoming.Remove(t);changed=true;
            }
            t.Proposed=best;
        }
        last=now;
        initialized=true;
        return changed;
    }
}
