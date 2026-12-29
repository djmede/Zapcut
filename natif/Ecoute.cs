using SkiaSharp;
using System.IO;
namespace Zapcut;

/// Écoute et regarde les vidéos, pour couper les silences et choisir les meilleurs passages. Lent : à appeler hors du fil de la fenêtre.
public static class Ecoute
{
    /// Les passages parlés d'une vidéo (voice). Une liste vide si on n'entend rien, null si le son ne se lit pas.
    public static List<(double a, double b)>? Voix(string f)
    {
        var v = new List<double>(); try { using var l = new LecteurSon(f); const int w = LecteurSon.Hz / 50; var x = new float[w * 2]; while (l.Lire(x) == x.Length) { double q = 0; for (int j = 0; j + 2 < w; j += 3) { double s = (x[2 * j] + x[2 * j + 2] + x[2 * j + 4]) / 3; q += s * s; } v.Add(Math.Sqrt(q / (w / 3))); } } catch (IOException) { return null; }
        double p = v.Count == 0 ? 0 : v.Order().ElementAt((int)(v.Count * .9)), lim = Math.Max(.006, p * .14); var r = new List<(double a, double b)>(); if (p < .006) return r;
        for (int i = 0; i < v.Count; i++) { if (v[i] < lim) continue; double a = i * .02 - .1, b = i * .02 + .18; if (r.Count > 0 && a - r[^1].b < .35) r[^1] = (r[^1].a, b); else r.Add((Math.Max(0, a), b)); } return r;
    }
    /// L'agitation de la source, instant par instant (scan).
    public static List<(double t, double v)> Mouvement(Source o)
    {
        int n = o.Genre == "image" ? 1 : (int)Json.Borne(Math.Ceiling(o.Duree * 2), 6, 24); if (n == 1) return [(0, 0)]; var r = new List<(double t, double v)>(); byte[]? avant = null; using var petit = new SKBitmap(new SKImageInfo(32, 18, SKColorType.Bgra8888, SKAlphaType.Premul)); using var c = new SKCanvas(petit);
        using var v = o.Genre == "video" ? new LecteurVideo(o.Chemin!) : null; using var b = v == null ? null : new SKBitmap(new SKImageInfo(v.L, v.H, SKColorType.Bgra8888, SKAlphaType.Premul));
        for (int i = 0; i < n; i++)
        {
            double t = (i + .5) * o.Duree / n; v?.Vers(t, b!, true); using var im = v == null ? Peinture.Demo(t) : SKImage.FromPixels(b!.PeekPixels()); c.DrawImage(im, new SKRect(0, 0, 32, 18), Cx.Lisse); c.Flush(); var d = petit.GetPixelSpan().ToArray(); long s = 0; if (avant != null) for (int j = 0; j < d.Length; j++) if (j % 4 < 3) s += Math.Abs(d[j] - avant[j]);
            avant = d; r.Add((t, s / 1728.0));
        }
        if (r.Count > 1) r[0] = (r[0].t, r[1].v); return r;
    }
}
