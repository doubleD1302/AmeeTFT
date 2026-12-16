using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TftDesk;

// Compare only the item rack and the three icon positions beneath green health bars.
// A match tells us the team has the item, not which champion wears it.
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

    internal sealed record Reading(string[] Rack,string[] Worn);
    internal Reading Read(byte[] pixels,int width,int top,int height)
    {
        int Scale(int px) => (int)Math.Round(px*height/1200.0);
        List<string> rack=[], worn=[];
        for (int i=0; i<10; i++)
        {
            var id=Identify(pixels,width,Scale(31),Scale(315+60*i)-top,Scale(42));
            if (id!=null && !id.Contains("Consumable")) rack.Add(id);
        }
        int stride=width*4, rows=pixels.Length/stride;
        bool Green(int p) => pixels[p+1]>190 && pixels[p]<50 && pixels[p+2]<50;
        bool Dark(int p) => pixels[p+1]<55 && pixels[p+2]<45 && pixels[p]<65;
        int length=Scale(30), bar=Scale(9), budget=24;
        for (int y=Math.Max(2,Scale(220)-top); y<rows-Scale(44) && budget>0; y++)
        {
            for (int x=width/9; x<width-Scale(80); x++)
            {
                int p=y*stride+x*4;
                if (!Green(p) || Green(p-4) || !Dark(p-stride) || !Dark(p-4) ||
                    !Dark(p+bar*stride) || !Green(p+length*4) || !Dark(p+length*4-stride)) continue;
                budget--;
                for (int slot=0; slot<3; slot++)
                {
                    string? id=Identify(pixels,width,x+Scale(2+slot*29),y+Scale(26),Scale(27));
                    if (id!=null) worn.Add(id);
                }
                x+=Scale(69);
            }
        }
        return new(rack.Order().ToArray(),worn.Order().ToArray());
    }
}
