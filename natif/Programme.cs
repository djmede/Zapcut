using FFmpeg.AutoGen;
using SkiaSharp;
using System.Diagnostics;
using System.IO;
using System.Windows;
namespace Zapcut;

public static class Programme
{
    static int ko; static void Ok(string nom, bool v, string info = "") { if (!v) ko++; Console.WriteLine($"{(v ? "OK" : "KO")}  {nom}  {info}"); }

    [STAThread]
    public static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8; Ff.Init();
        if (a is ["--essai", var refs, var video, var voix]) { Images(refs); Exporter(video, voix); Console.WriteLine(ko > 0 ? $"{ko} problème(s)" : "Tout est bon"); return ko > 0 ? 1 : 0; }
        if (a is ["--vitesse", var v2]) { Vitesse(v2); return 0; }
        bool cpu = a.Contains("--processeur"); int couches = 1, mesure = 0;
        foreach (var x in a) { if (x.StartsWith("--couches=")) couches = int.Parse(x[10..]); if (x.StartsWith("--mesure=")) mesure = int.Parse(x[9..]); }
        return new Application().Run(new Fenetre(a.FirstOrDefault(x => !x.StartsWith("--")), couches, mesure, cpu));
    }

    public static Effet Boum(double t) => new("explosion", t, 1.9, 1, .5, .6, 12345);
    static SKImageInfo Info(int w, int h) => new(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);

    /// Le dessin natif contre les images tirées de la version actuelle.
    static void Images(string refs)
    {
        foreach (var carte in new[] { false, true }) foreach (var t in new[] { .05, .2, .5, 1 })
        {
            using var att = SKBitmap.Decode(Path.Combine(refs, FormattableString.Invariant($"explosion-{t}.png")), Info(640, 360)); using var b = new Toile(640, 360, carte); if (b.Carte != carte) { Console.WriteLine("--  pas de carte graphique utilisable"); return; } var c = b.Dessin;
            Effets.Composer(c, 640, 360, k => { using var p = new SKPaint { Color = new(0xff27607a) }; k.DrawRect(0, 0, 640, 360, p); p.Color = SKColors.White; k.DrawRect(256, 144, 128, 72, p); }, [Boum(0)], t);
            var x = att.GetPixelSpan(); var y = b.Lire(); long s = 0; int fort = 0; for (int i = 0; i < x.Length; i++) { int d = Math.Abs(x[i] - y[i]); s += d; if (d > 24) fort++; }
            double moy = s / (x.Length * .75), pc = fort * 100.0 / x.Length; Ok($"explosion à {t} s comme la version actuelle ({(carte ? "carte graphique" : "processeur")})", moy < 1.5 && pc < .5, $"écart moyen {moy:F2} sur 255, points très différents {pc:F2} %");
        }
    }

    static void Exporter(string video, string voix)
    {
        string f = Path.Combine(Path.GetTempPath(), $"zapcut-essai-{Guid.NewGuid():N}.mp4");
        try
        {
            using var v = new LecteurVideo(video); using var ls = new LecteurSon(voix); var son = ls.Tout(); double d = Math.Min(v.Duree, son.Length / 2.0 / LecteurSon.Hz); son = son[..((int)(d * LecteurSon.Hz) * 2)];
            using var im = new SKBitmap(Info(v.L, v.H)); var enc = Export.Encodeur(); Creer(f, v, im, d, son, enc);
            using var r = new LecteurVideo(f); using var rs = new LecteurSon(f); var s2 = rs.Tout();
            Ok("vidéo exportée et relue", Math.Abs(r.Duree - d) < .1 && r.L == 1280 && r.H == 720, $"{r.Duree:F2} s pour {d:F2} s, encodeur {enc}, {new FileInfo(f).Length / 1e6:F1} Mo");
            double Force(float[] x) => Math.Sqrt(x.Average(q => (double)q * q)); Ok("le son est dedans", Force(s2) > Force(son) * .8 && Force(s2) < Force(son) * 1.2, $"niveau {Force(s2):F3} pour {Force(son):F3}");
            int n = 0; using var t = new SKBitmap(Info(1280, 720)); for (double p = 0; p < d - .01; p += 1 / 30.0) if (r.Vers(p, t)) n++; Ok("aucune image perdue", n == (int)Math.Round(d * 30), $"{n} images pour {d * 30:F0}");
            /* Pendant l'éclair blanc du début de l'explosion (2 s), l'image doit être plus claire qu'avant. */
            double Clair(double p) { r.Vers(p, t, true); long s = 0; foreach (var q in t.GetPixelSpan()) s += q; return s / (double)t.ByteCount; } double av = Clair(1.9), pe = Clair(2.05); Ok("l'explosion est au bon moment", pe > av + 20, $"luminosité {av:F0} puis {pe:F0}");
        }
        finally { File.Delete(f); }
    }
    static void Creer(string f, LecteurVideo v, SKBitmap im, double d, float[] son, string enc, int W = 1280, int H = 720, bool carte = true)
    { v.Vers(0, im, true); Export.Creer(f, W, H, d, son, (c, t) => { v.Vers(t, im); Effets.Composer(c, W, H, k => Fond(k, im, W, H), [Boum(2)], t); }, enc, carte: carte); }

    public static void Fond(SKCanvas c, SKBitmap im, int W, int H) { float k = Math.Max((float)W / im.Width, (float)H / im.Height), w = im.Width * k, h = im.Height * k; using var i = SKImage.FromPixels(im.PeekPixels()); c.DrawImage(i, new SKRect((W - w) / 2, (H - h) / 2, (W + w) / 2, (H + h) / 2), new SKSamplingOptions(SKFilterMode.Linear)); }

    static void Vitesse(string video)
    {
        using var v = new LecteurVideo(video); using var im = new SKBitmap(Info(v.L, v.H)); double d = v.Duree; Console.WriteLine($"{Path.GetFileName(video)} : {v.L}x{v.H}, {d:F1} s");
        var w = Stopwatch.StartNew(); int n = 0; for (double t = 0; t < d - .01; t += 1 / 30.0) if (v.Vers(t, im)) n++; Console.WriteLine($"  lecture seule : {n / w.Elapsed.TotalSeconds:F0} images/s");
        w.Restart(); foreach (var t in new[] { d * .7, d * .2, d * .9, d * .4 }) v.Vers(t, im, true); Console.WriteLine($"  saut dans la vidéo : {w.Elapsed.TotalMilliseconds / 4:F0} ms");
        foreach (var carte in new[] { false, true }) using (var b = new Toile(1280, 720, carte)) { w.Restart(); for (int i = 0; i < 57; i++) { Effets.Composer(b.Dessin, 1280, 720, k => Fond(k, im, 1280, 720), [Boum(0)], i / 30.0); b.Lire(); } Console.WriteLine($"  dessin de l'explosion en 720p, {(b.Carte ? "carte graphique" : "processeur")} : {w.Elapsed.TotalMilliseconds / 57:F1} ms par image (il faut moins de 33)"); }
        var enc = Export.Encodeur(); var son = new float[(int)(d * LecteurSon.Hz) * 2];
        foreach (var (W, H) in new[] { (1280, 720), (1920, 1080) }) { var f = Path.Combine(Path.GetTempPath(), $"zapcut-vitesse-{Guid.NewGuid():N}.mp4"); w.Restart(); try { Creer(f, v, im, d, son, enc, W, H); Console.WriteLine($"  export {H}p avec {enc} : {w.Elapsed.TotalSeconds:F1} s pour {d:F1} s de vidéo, soit {d / w.Elapsed.TotalSeconds:F1} fois le temps réel"); } finally { File.Delete(f); } }
    }
}
