using SkiaSharp;
namespace Zapcut;

public record Effet(string Type, double T, double D, double Force, double X, double Y, int Graine);

/// Portage de paint(), camera() et compose() de app/index.html : mêmes formules, même ordre de tirage au hasard.
public static class Effets
{
    /// Même hasard à graine que rng() : la même seconde donne toujours la même image.
    public static Func<double> Hasard(int s) => () =>
    {
        unchecked
        {
            s += 0x6D2B79F5;
            int t = (s ^ (int)((uint)s >> 15)) * (1 | s);
            t = t + (t ^ (int)((uint)t >> 7)) * (61 | t) ^ t;
            return (uint)(t ^ (int)((uint)t >> 14)) / 4294967296.0;
        }
    };

    static SKImage Halo(params (float p, uint argb)[] st)
    {
        using var s = SKSurface.Create(new SKImageInfo(128, 128, SKColorType.Bgra8888, SKAlphaType.Premul));
        using var sh = SKShader.CreateRadialGradient(new(64, 64), 64, st.Select(x => new SKColor(x.argb)).ToArray(), st.Select(x => x.p).ToArray(), SKShaderTileMode.Clamp);
        using var p = new SKPaint { Shader = sh };
        s.Canvas.Clear(); s.Canvas.DrawRect(0, 0, 128, 128, p);
        return s.Snapshot();
    }
    static readonly SKImage Feu = Halo((0, 0xfffffbe0), (.25f, 0xffffd05a), (.55f, 0xbbff6a1f), (1, 0x00c42000));
    static readonly SKImage Fumee = Halo((0, 0xdd2b2522), (.6f, 0x772b2522), (1, 0x002b2522));
    static readonly SKImage Lueur = Halo((0, 0xffffffff), (.3f, 0xaafff6d8), (1, 0x00ffb840));

    static byte Alpha(double a) => (byte)Math.Round(Math.Clamp(a, 0, 1) * 255);

    static void Tache(SKCanvas c, SKPaint p, SKImage im, double x, double y, double r, double a)
    {
        if (a <= .01 || r <= 0) return;
        p.Color = SKColors.White.WithAlpha(Alpha(a));
        c.DrawImage(im, new SKRect((float)(x - r), (float)(y - r), (float)(x + r), (float)(y + r)), new SKSamplingOptions(SKFilterMode.Linear), p);
    }

    static (double z, double x, double y, double r) Camera(Effet f, double p, double s)
    {
        if (f.Type != "explosion") return (1, 0, 0, 0);
        double k = f.Force, sh = Math.Max(0, 1 - p / .8) * 1.2, a = sh * k * 26 * s;
        return (1 + .05 * sh * k, Math.Sin(p * 71) * a, Math.Cos(p * 83) * a, Math.Sin(p * 59) * .018 * sh * k);
    }

    static void Explosion(SKCanvas c, double W, double H, Effet f, double p, double s)
    {
        var r = Hasard(f.Graine); double k = f.Force, x = f.X * W, y = f.Y * H, q = Math.Clamp(p / f.D, 0, 1), z = k * s, TAU = Math.PI * 2;
        using var im = new SKPaint { IsAntialias = true };
        for (int i = 0; i < 34; i++)
        {
            double a = r() * TAU, v = 60 + r() * 230, l = p - r() * .25; if (l < 0) continue;
            double e = 1 - Math.Exp(-l * 3.2);
            Tache(c, im, Fumee, x + Math.Cos(a) * v * e * z, y + (Math.Sin(a) * v * e * .8 - l * 70) * z, (50 + 110 * e * (.5 + r() * .5)) * z, .85 * (1 - q) * Math.Min(1, l * 5));
        }
        im.BlendMode = SKBlendMode.Plus;
        Tache(c, im, Lueur, x, y, 620 * z * (.6 + p), Math.Max(0, 1 - p * 1.6));
        for (int i = 0; i < 46; i++)
        {
            double a = r() * TAU, v = 30 + r() * 270, l = p - r() * .12, vie = .45 + r() * .65, b = l / vie; if (l < 0 || b > 1) continue;
            double e = 1 - Math.Exp(-l * 5);
            Tache(c, im, Feu, x + Math.Cos(a) * v * e * z, y + (Math.Sin(a) * v * e * .85 - l * 60) * z, (34 + 90 * r()) * (1 - b * .55) * z * Math.Min(1, .4 + l * 6), (1 - b) * .9);
        }
        using var tr = new SKPaint { IsAntialias = true, IsStroke = true, StrokeCap = SKStrokeCap.Round, BlendMode = SKBlendMode.Plus };
        for (int i = 0; i < 60; i++)
        {
            double a = r() * TAU, v = 250 + r() * 900, l = p, vie = .5 + r() * .9; if (l > vie) continue;
            SKPoint P(double t) => new((float)(x + Math.Cos(a) * v * (1 - Math.Exp(-t * 2.2)) / 2.2 * z * 1.6), (float)(y + (Math.Sin(a) * v * (1 - Math.Exp(-t * 2.2)) / 2.2 * 1.6 - 60 * t + 350 * t * t) * z));
            tr.Color = new SKColor(i % 3 != 0 ? 0xffffc15a : 0xfffff3cf).WithAlpha(Alpha(1 - l / vie)); tr.StrokeWidth = (float)((1.5 + r() * 3) * s);
            c.DrawLine(P(Math.Max(0, l - .035)), P(l), tr);
        }
        if (p < .6)
        {
            tr.Color = new SKColor(0xfffff0d0).WithAlpha(Alpha(1 - p / .6)); tr.StrokeWidth = (float)((26 * (1 - p / .6) + 1) * s);
            c.DrawOval((float)x, (float)y, (float)(p * 1250 * z), (float)(p * 1250 * z * .62), tr);
        }
        if (p < .13) { im.Color = SKColors.White.WithAlpha(Alpha((1 - p / .13) * .9)); c.DrawRect(0, 0, (float)W, (float)H, im); }
    }

    /// Dessine une image complète. L'aperçu et l'export passent tous les deux par ici.
    public static void Composer(SKCanvas c, int W, int H, Action<SKCanvas> fond, IReadOnlyList<Effet> fx, double t)
    {
        double s = Math.Min(W, H) / 720.0, z = 1, dx = 0, dy = 0, ro = 0; var act = fx.Where(f => t >= f.T && t < f.T + f.D).ToList();
        foreach (var f in act) { var o = Camera(f, t - f.T, s); z *= o.z; dx += o.x; dy += o.y; ro += o.r; }
        c.Clear(SKColors.Black); c.Save();
        c.Translate((float)(W / 2.0 + dx), (float)(H / 2.0 + dy)); c.Scale((float)z); c.RotateRadians((float)ro); c.Translate(-W / 2f, -H / 2f);
        fond(c); c.Restore();
        foreach (var f in act) if (f.Type == "explosion") Explosion(c, W, H, f, t - f.T, s);
    }
}
