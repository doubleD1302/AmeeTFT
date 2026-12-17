namespace TftDesk;

// Measure the local tactician's thick, green, framed meter. The thin segmented
// bars over units, red opponent bars and unframed green scenery are not HP.
// Work on the existing BGRA equipment crop. No new capture or bitmap copies.
static class TacticianBar
{
    internal static int? Read(byte[] pixels,int width,int height)
    {
        if(height<560 || height>2880 || width<=0)return null;
        int stride=width*4,rows=pixels.Length/stride;
        int Scale(int px)=>(int)Math.Round(px*height/1200d);
        int length=Scale(114),thickness=Scale(14),margin=Scale(7),step=Math.Max(2,thickness/3);
        int? found=null;
        int candidates=0;
        bool Fill(int i)
        {
            int g=pixels[i+1],r=pixels[i+2],b=pixels[i];
            return g>=120 && r*10>=g*3 && r*10<=g*5 && b*10>=g*2 && b*10<=g*4;
        }
        bool Rim(int i)
        {
            int g=pixels[i+1];
            return g is >=62 and <=137 && Math.Abs(pixels[i+2]-g)<=12 && Math.Abs(pixels[i]-g)<=17;
        }
        bool Dark(int i)=>pixels[i]<93 && pixels[i+1]<84 && pixels[i+2]<84;
        bool Edge(int start,int direction)
        {
            for(int j=Scale(3);j<=Scale(6);j++)
            {
                int hits=0;
                for(int k=1;k<=5;k++)
                    if(Rim(start+direction*j*stride+length*k/6*4))hits++;
                if(hits>=4)return true;
            }
            return false;
        }
        for(int y=margin+thickness;y<rows-margin-thickness;y+=step)
        for(int x=margin;x<width-length-margin;x++)
        {
            int p=y*stride+x*4;
            if(!Fill(p) || Fill(p-4) || !(Dark(p-4)||Dark(p-8)))continue;
            int top=y,bottom=y;
            while(top>y-thickness && Fill((top-1)*stride+x*4))top--;
            while(bottom<y+thickness && Fill((bottom+1)*stride+x*4))bottom++;
            if(Math.Abs(bottom-top+1-thickness)>2 || y-top>=step)continue;
            int left=top*stride+x*4;
            if(!Edge(left,-1) || !Edge(bottom*stride+x*4,1))continue;
            if(++candidates>8)return null;
            int middle=((top+bottom)/2)*stride+4*x;
            bool endFrame=false;
            for(int dx=Scale(2);dx<=Scale(5);dx++)
                if(Rim(middle+(length+dx)*4)){endFrame=true;break;}
            if(!endFrame)continue;
            int span=0;
            while(span<length && Fill(middle+span*4))span++;
            if(span<2)continue;
            // Reject partially occluded bars and segmented or multicolour strips.
            int bad=0;
            for(int dx=0;dx<length;dx++)
            {
                int at=middle+4*dx;
                if(dx<span)
                {
                    if(!Fill(at-step*stride)||!Fill(at+step*stride))bad++;
                }
                else if(dx>span+1 && !Dark(at))bad++;
            }
            if(bad>Math.Max(2,length/20))continue;
            if(found!=null)return null;
            found=Math.Clamp((int)Math.Round(span*100d/length),1,100);
            x+=length;
        }
        return found;
    }
}
