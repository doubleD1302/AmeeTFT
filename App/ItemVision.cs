using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TftDesk;

// Preserve each health bar and the order of its own three sockets. Positions
// are in 1200-high client coordinates, independent of the overlay's DPI.
sealed class ItemVision(JsonElement catalog)
{
    const int Grid = 10;
    const int Dimensions = Grid * Grid * 3;
    readonly Lazy<(string Id, float[] Icon)[]> icons = new(() => Load(catalog));

    static (string, float[])[] Load(JsonElement catalog)
    {
        var result = new List<(string, float[])>();
        foreach (var entry in catalog.GetProperty("items").EnumerateObject())
        {
            string path = Path.Combine(Program.Www,"img",entry.Name+".png");
            if (!File.Exists(path)) continue;
            using var stream = File.OpenRead(path);
            var source = BitmapDecoder.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
            int w = source.PixelWidth, h = source.PixelHeight;
            byte[] pixels = new byte[w*h*4];
            new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0).CopyPixels(pixels,w*4,0);
            float[] feature = new float[Dimensions];
            if (Sample(pixels,w,w/2,h/2,Math.Min(w,h),feature)) result.Add((entry.Name,feature));
        }
        return result.ToArray();
    }

    static bool Sample(byte[] pixels,int width,int x,int y,int size,Span<float> vector)
    {
        if (size < Grid || x+Offset(0,size)<0 || y+Offset(0,size)<0 ||
            x+Offset(Grid-1,size)>=width || y+Offset(Grid-1,size)>=pixels.Length/(4*width)) return false;
        int n=0;
        float sum=0;
        for (int row=0; row<Grid; row++)
        {
            int sy=y+Offset(row,size);
            for (int col=0; col<Grid; col++)
            {
                int p=(sy*width+x+Offset(col,size))*4;
                for (int c=0; c<3; c++) sum+=vector[n++]=pixels[p+c];
            }
        }
        float mean=sum/Dimensions, norm=0;
        for (int i=0; i<Dimensions; i++) { vector[i]-=mean; norm+=vector[i]*vector[i]; }
        if (norm < Dimensions*22*22) return false;
        float factor=1/MathF.Sqrt(norm);
        for (int i=0; i<Dimensions; i++) vector[i]*=factor;
        return true;
        static int Offset(int k,int size) => (int)Math.Floor(((k+.5)/Grid-.5)*size+.5);
    }

    string? Identify(byte[] pixels,int width,int x,int y,int size)
    {
        Span<float> sample=stackalloc float[Dimensions];
        string? winner=null;
        float best=0, next=0;
        for (int d=-1; d<=1; d++)
        {
            if (!Sample(pixels,width,x,y,size+d,sample)) continue;
            foreach (var (id,icon) in icons.Value)
            {
                float score=0;
                int i=0;
                for (; i<=Dimensions-Vector<float>.Count; i+=Vector<float>.Count)
                    score+=Vector.Dot(new Vector<float>(sample[i..]),new Vector<float>(icon,i));
                for (; i<Dimensions; i++) score+=sample[i]*icon[i];
                if (score>best)
                {
                    if (id!=winner) next=best;
                    best=score;
                    winner=id;
                }
                else if (id!=winner && score>next) next=score;
            }
        }
        return best>=.79 && best-next>=.045 ? winner : null;
    }

    internal sealed record Bar(int X, int Y, string[] Gear)
    {
        public bool Bench => Y is >= 750 and <= 852;
        public int Distance(Bar other) => Math.Abs(X-other.X)+Math.Abs(Y-other.Y);
    }
    internal sealed record Reading(string[] Rack, Bar[] Bars)
    {
        public string[] Worn => Bars.SelectMany(b=>b.Gear).Order().ToArray();
    }
    internal Reading Read(byte[] pixels,int width,int top,int height)
    {
        int Scale(int px) => (int)Math.Round(px*height/1200.0);
        List<string> rack=[];
        List<Bar> bars=[];
        for (int i=0; i<10; i++)
        {
            var id=Identify(pixels,width,Scale(31),Scale(315+60*i)-top,Scale(42));
            if (id!=null && !id.Contains("Consumable")) rack.Add(id);
        }
        int stride=width*4, rows=pixels.Length/stride;
        bool Green(int p) => pixels[p+1]>175 && pixels[p]<68 && pixels[p+2]<68;
        bool Dark(int p) => pixels[p+1]<88 && pixels[p+2]<55 && pixels[p]<75;
        int length=Scale(30), bar=Scale(9), budget=24;
        int Normal(int px) => (int)Math.Round(px*1200.0/height);
        for (int y=Math.Max(2,Scale(220)-top); y<Math.Min(Scale(860)-top,rows-Scale(44)) && budget>0; y++)
        {
            for (int x=width/9; x<width-Scale(80); x++)
            {
                int p=y*stride+x*4;
                // Rescaling blends the first green pixel into the dark HUD outline.
                if (!Green(p) || Green(p-4) || Green(p-stride) ||
                    !(Dark(p-4)||Dark(p-8)) || !(Dark(p-stride)||Dark(p-2*stride)) ||
                    !Green(p+(length/2)*4) || !(Green(p+length*4)||Green(p+(length+2)*4)) ||
                    !(Dark(p+length*4-stride)||Dark(p+length*4-2*stride)) ||
                    !(Dark(p+bar*stride)||Dark(p+(bar+1)*stride))) continue;
                int center=Normal(x)+36, health=Normal(y+top);
                if(bars.Any(b=>Math.Abs(b.X-center)<12 && Math.Abs(b.Y-health)<8))continue;
                budget--;
                var gear=new List<string>(3);
                for (int slot=0; slot<3; slot++)
                {
                    int cx=x+Scale(2+slot*29), cy=y+Scale(26), size=Scale(27);
                    string? id=Identify(pixels,width,cx,cy,size);
                    if (id==null && (slot==0 || gear.Count>0))
                    {
                        foreach (var (dx,dy) in new[]{(-1,0),(1,0),(0,-1),(0,1),(-1,-1),(-1,1),(1,-1),(1,1)})
                            if ((id=Identify(pixels,width,cx+dx,cy+dy,size))!=null) break;
                    }
                    if (id!=null && !id.Contains("Consumable")) gear.Add(id);
                }
                bars.Add(new(center,health,gear.ToArray()));
                x+=Scale(69);
            }
        }
        return new(rack.Order().ToArray(),bars.ToArray());
    }
}
