using SkiaSharp;
using System.IO;
namespace Zapcut;

/// Écoute et regarde les vidéos, pour couper les silences et choisir les meilleurs passages. Lent : à appeler hors du fil de la fenêtre.
public static class Ecoute
{
    /// Les passages parlés d'une vidéo (voice). Une liste vide si on n'entend rien, null si le son ne se lit pas.
    public static List<(double a, double b)>? Voix(string f) => Niveaux(f) is { } v ? Voix(v) : null;
    /// Le niveau du son, 50 fois par seconde.
    static List<double>? Niveaux(string f, CancellationToken stop = default)
    {
        var v = new List<double>(); try { using var l = new LecteurSon(f); const int w = LecteurSon.Hz / 50; var x = new float[w * 2]; while (l.Lire(x) == x.Length) { stop.ThrowIfCancellationRequested(); double q = 0; for (int j = 0; j + 2 < w; j += 3) { double s = (x[2 * j] + x[2 * j + 2] + x[2 * j + 4]) / 3; q += s * s; } v.Add(Math.Sqrt(q / (w / 3))); } } catch (IOException) { return null; } return v;
    }
    static List<(double a, double b)> Voix(List<double> v)
    {
        double p = v.Count == 0 ? 0 : v.Order().ElementAt((int)(v.Count * .9)), lim = Math.Max(.006, p * .14); var r = new List<(double a, double b)>(); if (p < .006) return r;
        for (int i = 0; i < v.Count; i++) { if (v[i] < lim) continue; double a = i * .02 - .1, b = i * .02 + .18; if (r.Count > 0 && a - r[^1].b < .35) r[^1] = (r[^1].a, b); else r.Add((Math.Max(0, a), b)); } return r;
    }
    /// Une voix s'arrête sans cesse entre les mots ; une musique ou un bruit de fond, presque jamais. Part des instants bien plus faibles que la seconde autour.
    /// shortcut: une voix par-dessus une musique forte passe pour de la musique, à remplacer par le moteur des sous-titres si ça gêne.
    internal static double Creux(List<double> v) { double fort = v.Count == 0 ? 0 : v.Order().ElementAt((int)(v.Count * .9)) * .14; int n = 0, bas = 0; for (int i = 25; i + 25 < v.Count; i++) { double m = 0; for (int j = i - 25; j < i + 25; j++) m += v[j] / 50; if (m < fort) continue; n++; if (v[i] < m * .5) bas++; } return n < 50 ? 0 : bas / (double)n; }
    /// Une musique se répète : son niveau ressemble à lui-même un temps ou une mesure plus tard. De 0 à 1.
    internal static double Rythme(List<double> v) { if (v.Count < 200) return 0; double m = v.Average(), e = v.Sum(x => (x - m) * (x - m)) / v.Count, r = 0; if (e <= 0) return 1; for (int d = 15; d <= 100; d++) { double s = 0; for (int i = d; i < v.Count; i++) s += (v[i] - m) * (v[i - d] - m); r = Math.Max(r, s / (v.Count - d) / e); } return r; }
    static bool Parle(List<double> v) => Creux(v) > .25 && Rythme(v) < .5;
    internal static (double creux, double rythme, bool parle) Son(string f) { var v = Niveaux(f) ?? []; return (Creux(v), Rythme(v), Parle(v)); }
    /// Les bruits soudains : bien plus forts que la demi-seconde d'avant.
    static List<double> Chocs(List<double> v) { var r = new List<double>(); if (v.Count < 50) return r; double p = Math.Max(.05, v.Order().ElementAt((int)(v.Count * .95))); for (int i = 25; i < v.Count; i++) { if (v[i] < p) continue; double m = 0; for (int j = i - 25; j < i; j++) m += v[j] / 25; if (v[i] > m * 4 && (r.Count == 0 || i * .02 - r[^1] > 1)) r.Add(i * .02); } return r; }
    /// Tout ce que le montage automatique veut savoir d'une vidéo : deux images par seconde, et tout le son.
    public static Analyse Analyser(Source o, CancellationToken stop = default)
    {
        var v = o.Genre is "video" or "audio" && o.Chemin != null ? Niveaux(o.Chemin, stop) ?? [] : []; var voix = Voix(v); return new(o.Genre == "audio" ? [] : Regarder(o, stop, 240).pts, voix, voix.Sum(x => x.b - x.a) > 1 && Parle(v), Chocs(v));
    }
    /// L'agitation de la source, instant par instant (scan).
    public static List<(double t, double v)> Mouvement(Source o) => Regarder(o).pts;
    /// La même chose, avec une planche d'images datées (JPEG) à montrer à l'IA.
    public static (List<(double t, double v)> pts, byte[] planche) Regarder(Source o, CancellationToken stop = default, int max = 24)
    {
        const int L = 240, H = 136; int n = o.Genre == "image" ? 1 : (int)Json.Borne(Math.Ceiling(o.Duree * 2), 6, max); bool fin = max > 24; int col = Math.Min(n, 4); using var pl = SKSurface.Create(new SKImageInfo(col * L, (fin ? 1 : (n + col - 1) / col) * H, SKColorType.Bgra8888, SKAlphaType.Premul)); pl.Canvas.Clear(SKColors.Black); using var police = new SKFont(SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold), 15); using var blanc = new SKPaint { Color = SKColors.White, IsAntialias = true }; using var noir = new SKPaint { Color = SKColors.Black };
        void Coller(SKImage im, int i, double t) { float X = i % col * L, Y = i / col * H, q = Math.Min(L / (float)im.Width, H / (float)im.Height), w = im.Width * q, h = im.Height * q; pl.Canvas.DrawImage(im, SKRect.Create(X + (L - w) / 2, Y + (H - h) / 2, w, h), Cx.Lisse); pl.Canvas.DrawRect(X, Y, 50, 20, noir); pl.Canvas.DrawText(t.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "s", X + 4, Y + 15, police, blanc); } byte[] Planche() { using var i = pl.Snapshot(); using var d = i.Encode(SKEncodedImageFormat.Jpeg, 75); return d.ToArray(); }
        if (n == 1) { using var im = Medias.Photo(o.Chemin!); Coller(im, 0, 0); return ([(0, 0)], Planche()); } var r = new List<(double t, double v)>(); byte[]? avant = null; using var petit = new SKBitmap(new SKImageInfo(32, 18, SKColorType.Bgra8888, SKAlphaType.Premul)); using var c = new SKCanvas(petit);
        using var v = o.Genre == "video" ? new LecteurVideo(o.Chemin!) : null; using var b = v == null ? null : new SKBitmap(new SKImageInfo(v.L, v.H, SKColorType.Bgra8888, SKAlphaType.Premul));
        for (int i = 0; i < n; i++)
        {
            stop.ThrowIfCancellationRequested(); double t = (i + .5) * o.Duree / n; v?.Vers(t, b!, true); using var im = v == null ? Peinture.Demo(t) : SKImage.FromPixels(b!.PeekPixels()); c.DrawImage(im, new SKRect(0, 0, 32, 18), Cx.Lisse); c.Flush(); if (!fin) Coller(im, i, t); var d = petit.GetPixelSpan().ToArray(); long s = 0; if (avant != null) for (int j = 0; j < d.Length; j++) if (j % 4 < 3) s += Math.Abs(d[j] - avant[j]);
            avant = d; if (fin) { long clair = 0; for (int j = 0; j < d.Length; j++) if (j % 4 < 3) clair += d[j]; if (clair / 1728.0 < 10) s = 0; } /* une image noire n'est jamais un bon passage */ r.Add((t, s / 1728.0));
        }
        if (r.Count > 1) r[0] = (r[0].t, r[1].v); return (r, Planche());
    }
}
