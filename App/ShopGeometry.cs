using System.Windows;

namespace TftDesk;

// All measurements are in client pixels until the final WPF layout pass.
internal sealed record ShopCapture(byte[] Pixels, int X, int Y, int Width, int Height)
{
    // Count transitions that persist along the edge. A strong change on a few
    // pixels (lettering, trait icons or splash art) is a poor match for a rim.
    double Edge(bool vertical, int position, double start, double end)
    {
        if (position < 1 || position >= (vertical ? Width : Height)) return 0;
        int stride = vertical ? 4 : Width * 4;
        double score = 0;
        for (int k = 0; k < 40; k++)
        {
            int along = (int)(start + (end - start) * k / 40);
            if (along < 0 || along >= (vertical ? Height : Width)) continue;
            int p = vertical ? (along * Width + position) * 4 : (position * Width + along) * 4;
            int change = Math.Abs(Pixels[p] - Pixels[p-stride]) + Math.Abs(Pixels[p+1] - Pixels[p-stride+1])
                + Math.Abs(Pixels[p+2] - Pixels[p-stride+2]);
            score += Math.Min(1, change / 70.0);
        }
        return score / 40;
    }

    public Rect Locate(Rect label, double pitch)
    {
        double x = label.Left - X, y = label.Top - Y + label.Height / 2;
        // The shop uses a left-aligned name. Adjacent starts are one card plus
        // its gutter apart. Font height is a rough prior for a lone OCR hit.
        double estimate = pitch > 0 ? pitch * .964 : label.Height * 15.5;
        if (estimate < 40 || estimate > Width * 1.5) return Rect.Empty;
        (int Pos, double Score) Peak(bool vertical, double at, double radius, double from, double to)
        {
            int best = (int)Math.Round(at);
            double score = 0;
            for (int i = (int)Math.Ceiling(at-radius); i <= at+radius; i++)
            {
                double s = Edge(vertical, i, from, to) - .24 * Math.Abs(i-at) / radius;
                if (s > score) (best, score) = (i, s);
            }
            return (best, score);
        }
        var left = Peak(true, x - .043 * estimate, .032 * estimate, y - .46 * estimate, y - .01 * estimate);
        double best = 0;
        Rect box = Rect.Empty;
        // Fit the other three sides together. This disambiguates the adjacent
        // slot's border even when names are missing or the HUD scale changes.
        double tolerance = pitch > 0 ? .045 : .36;
        int min = Math.Max((int)Math.Ceiling(x + label.Width), (int)(left.Pos + estimate * (1-tolerance)));
        int max = Math.Min(Width, (int)(left.Pos + estimate * (1+tolerance)));
        for (int right = min; right <= max; right++)
        {
            double w = right - left.Pos;
            double side = Edge(true, right, y - .52*w, y - .01*w);
            if (side < .42) continue;
            double a = left.Pos + .10*w, b = right - .15*w;
            var top = Peak(false, y - .68*w, .04*w, a, b);
            var bottom = Peak(false, y + .09*w, .028*w, a, b);
            if (top.Score < .36 || bottom.Score < .32) continue;
            double score = side + top.Score + bottom.Score - Math.Abs(w/estimate-1) * (pitch > 0 ? 6 : .65);
            if (score <= best) continue;
            best = score;
            box = new Rect(X + left.Pos, Y + top.Pos, w, bottom.Pos - top.Pos);
        }
        // Edge peaks normally land on the inner stroke of the double border.
        if (!box.IsEmpty)
        {
            box.Inflate(Math.Round(box.Width * .009), Math.Round(box.Width * .012));
            box.Intersect(new Rect(X, Y, Width, Height));
        }
        return box;
    }

    public static double Pitch(Rect[] names)
    {
        if (names.Length < 2) return 0;
        double expected = names.Select(n => n.Height).Order().ElementAt(names.Length / 2) * 16;
        var starts = names.Select(n => n.Left).Order().ToArray();
        var pitches = starts.Zip(starts.Skip(1), (a,b) => b-a)
            .Select(gap => gap / Math.Clamp(Math.Round(gap / expected), 1, 4))
            .Where(p => Math.Abs(p/expected-1) < .30).Order().ToArray();
        return pitches.Length > 0 ? pitches[pitches.Length / 2] : 0;
    }
}
