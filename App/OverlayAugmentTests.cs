using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TftDesk;

sealed partial class OverlayManager
{
    void TestAugmentBadges(string mode)
    {
        var report=new List<string>();
        foreach (var aug in data.GetProperty("augs").EnumerateObject())
        {
            var badge=AugmentCard(aug.Name);
            var row=(StackPanel)badge.Child;
            var label=(TextBlock)((Border)row.Children[0]).Child;
            var photos=row.Children.OfType<Image>().ToArray();
            if (label.Text!=aug.Value.GetProperty("tier").GetString() || label.Text is not ("S" or "A" or "B" or "C" or "D") ||
                photos.Length is <1 or >2 || photos.Any(img=>img.Source==null) || badge.Width>80 || badge.Height!=30)
                throw new Exception($"Invalid {mode} badge for {aug.Name}");
            var picks=RankedAugmentRoutes(aug.Name).Select(s=>s.Route.Name).ToArray();
            if (picks.Length!=photos.Length) throw new Exception("Missing portrait for "+aug.Name);
            report.Add(string.Join("\t",aug.Name,aug.Value.GetProperty("n").GetString(),label.Text,string.Join(" / ",picks)));
        }
        File.WriteAllLines(Path.Combine(Program.Root,$"badges-{mode}.tsv"),report);
    }

    // Optional end-to-end audit using synthetic title rows and the bundled icon artwork.
    async Task AuditAugments(LevelReader reader)
    {
        var report=new List<string>();
        var all=data.GetProperty("augs").EnumerateObject().ToArray();
        int saved=detectedRound;
        var face=new Typeface(new FontFamily("Georgia"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
        const int width=1440, stride=44;
        foreach (var batch in all.Chunk(108))
        {
            int height=(batch.Length+2)/3*stride;
            var canvas=new DrawingVisual();
            using (var dc=canvas.RenderOpen())
            {
                dc.DrawRectangle(ColorOf("#080819"),null,new Rect(0,0,width,height));
                for (int i=0;i<batch.Length;i++)
                {
                    var text=new FormattedText(batch[i].Value.GetProperty("n").GetString()!,CultureInfo.InvariantCulture,
                        FlowDirection.LeftToRight,face,20,Brushes.White,1);
                    dc.DrawText(text,new Point((i%3+.5)*480-text.Width/2,i/3*stride+9));
                }
            }
            var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            bitmap.Render(canvas);
            var pixels=new byte[width*height*4];
            bitmap.CopyPixels(pixels,width*4,0);
            var words=await reader.ReadRegionPixels(pixels,240,0,width,height,1);
            for (int i=0;i<batch.Length;i++)
            {
                var aug=batch[i];
                var stage=aug.Value.GetProperty("rounds").EnumerateArray().Select(r=>r.GetString()).FirstOrDefault() ?? "";
                detectedRound=RoundCode(stage);
                var line=words.SelectMany(x=>x).Where(w=>(int)((w.Bounds.Top+w.Bounds.Height/2)/stride)==i/3).ToArray();
                var name=FindAugmentCards([line],1920).FirstOrDefault(h=>h.Slot==i%3).Name;
                var raw=string.Join(" ",line.Where(w=>(int)((w.Bounds.Left+w.Bounds.Width/2-240)/480)==i%3).Select(w=>w.Text));
                // Vary the icon size and alignment independently of the stored template.
                double pitch=new[]{320d,430d,478d}[i%3];
                double size=pitch*(.371+.006*(i%5));
                var iconCanvas=new DrawingVisual();
                using (var dc=iconCanvas.RenderOpen())
                    dc.DrawImage(Icon(aug.Name,22).Source,new Rect(108-size/2+i%7-3,108-size/2+i%5-2,size,size));
                var img=new RenderTargetBitmap(216,216,96,96,PixelFormats.Pbgra32);
                img.Render(iconCanvas);
                var buffer=new byte[216*216*4];
                img.CopyPixels(buffer,216*4,0);
                var icon=augmentVision!.Identify(buffer,216,108,108,pitch,stage);
                AugmentHit[] images=icon==null ? [] : [new(i%3,icon,(i%3+1)*480,i/3*stride+20)];
                var resolved=ResolveCards(new([line],images),1920,out _).FirstOrDefault(h=>h.Slot==i%3).Name;
                report.Add(string.Join("\t",aug.Name,name??"-",icon??"-",aug.Value.GetProperty("n").GetString(),raw,resolved??"-"));
            }
        }
        detectedRound=saved;
        File.WriteAllLines(Path.Combine(Program.Root,"augment-audit.tsv"),report);
    }
}
