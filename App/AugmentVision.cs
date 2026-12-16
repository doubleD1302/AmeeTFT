using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using J = System.Text.Json.JsonElement;

namespace TftDesk;

// The name and icon are independent signals. Some variants share a texture, so the
// image matcher must abstain unless the artwork and current round identify one ID.
sealed class AugmentVision(J catalog)
{
    // The artwork can have a different palette from the game's rarity label.
    readonly record struct Palette(float Yellow, float Blue, float Chroma)
    {
        public float Distance(Palette other) => Math.Abs(Yellow-other.Yellow)
            + Math.Abs(Blue-other.Blue) + Math.Abs(Chroma-other.Chroma);
    }
    sealed record Template(string Id, Palette Color, string[] Rounds, float[] Image);
    readonly Lazy<Template[]> templates = new(() => Load(catalog).ToArray());
    internal int Count => templates.Value.Length;
    const int Side=20;

    static IEnumerable<Template> Load(J catalog)
    {
        foreach (var row in catalog.GetProperty("augs").EnumerateObject())
        {
            if (!row.Name.All(c=>char.IsAsciiLetterOrDigit(c) || c is '_' or '+')) continue;
            var path=Path.Combine(Program.Www,"img",row.Name+".png");
            if (!File.Exists(path)) continue;
            float[] image=new float[Side*Side];
            Palette color;
            try
            {
                using var stream=File.OpenRead(path);
                var bitmap=BitmapDecoder.Create(stream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad).Frames[0];
                int w=bitmap.PixelWidth,h=bitmap.PixelHeight;
                var pixels=new byte[w*h*4];
                new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0).CopyPixels(pixels,w*4,0);
                if (!Sample(pixels,w,w/2.0,h/2.0,Math.Min(w,h),image,out color)) continue;
            }
            catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException) { continue; }
            var rounds=row.Value.GetProperty("rounds").EnumerateArray().Select(r=>r.GetString()!).ToArray();
            yield return new(row.Name,color,rounds,image);
        }
    }

    // Downsample the inner artwork, subtract its mean and normalize brightness.
    static bool Sample(byte[] pixels,int width,double cx,double cy,double size,float[] values,out Palette color)
    {
        color=default;
        double span=size*.85;
        if (cx<span/2 || cy<span/2 || cx+span/2>=width || cy+span/2>=pixels.Length/(4*width)) return false;
        Array.Clear(values);
        int bright=0,yellow=0,blue=0,chroma=0;
        double step=span/(Side*3);
        for (int y=0;y<Side*3;y++)
        {
            int start=(int)(cy-span/2+(y+.5)*step)*width;
            for (int x=0;x<Side*3;x++)
            {
                int p=(start+(int)(cx-span/2+(x+.5)*step))*4;
                int b=pixels[p], g=pixels[p+1], r=pixels[p+2];
                if (r+g+b>330)
                {
                    bright++;
                    if (r>b+65 && g>b+35) yellow++;
                    if (b>g+30 || b>r+60) blue++;
                    if (Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b))>60) chroma++;
                }
                values[(y/3)*Side+x/3]+=(Math.Max(r,Math.Max(g,b))*3+r+g+b)/54f;
            }
        }
        if (bright<10) return false;
        color=new((float)yellow/bright,(float)blue/bright,(float)chroma/bright);
        float mean=values.Average(),norm=0;
        for (int i=0;i<values.Length;i++)
        {
            values[i]-=mean;
            norm+=values[i]*values[i];
        }
        if (norm<Side*Side*18*18) return false;
        float factor=1/MathF.Sqrt(norm);
        for (int i=0;i<values.Length;i++) values[i]*=factor;
        return true;
    }

    static float Similarity(float[] left,float[] right)
    {
        float sum=0;
        int i=0;
        for (;i<=left.Length-Vector<float>.Count;i+=Vector<float>.Count)
            sum+=Vector.Dot(new Vector<float>(left,i),new Vector<float>(right,i));
        for (;i<left.Length;i++) sum+=left[i]*right[i];
        return sum;
    }

    internal string? Identify(byte[] pixels,int width,double cx,double cy,double pitch,string stage)
    {
        var refs=templates.Value;
        var scores=new float[refs.Length];
        var values=new float[Side*Side];
        foreach (var size in new[]{.368,.386,.402})
        for (int dx=-1;dx<=1;dx++)
        for (int dy=-1;dy<=1;dy++)
        {
            if (!Sample(pixels,width,cx+pitch*dx*.01,cy+pitch*dy*.012,pitch*size,values,out var color)) continue;
            for (int i=0;i<refs.Length;i++)
            {
                float gap=color.Distance(refs[i].Color);
                if (gap>1.4f) continue;
                scores[i]=Math.Max(scores[i],Similarity(values,refs[i].Image)-gap*.10f);
            }
        }
        float best=scores.DefaultIfEmpty().Max();
        if (best<.74) return null;
        var near=refs.Where((_,i)=>scores[i]>=best-.055).ToArray();
        if (near.Length>1 && stage.Length!=0) near=near.Where(t=>t.Rounds.Contains(stage)).ToArray();
        return near.Length==1 ? near[0].Id : null;
    }
}
