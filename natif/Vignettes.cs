using SkiaSharp;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Zapcut;

/// Les petites images de l'interface, fabriquées une par une sur un autre fil et gardées.
static class Vignettes
{
    static readonly Dictionary<string, BitmapSource?> faites = []; static readonly Dictionary<string, List<Action<BitmapSource>>> attendues = []; static Task file = Task.CompletedTask; const int L = 416, H = 260; static SKImage? fond;
    /// Donne l'image tout de suite si elle existe, sinon l'annonce quand elle est prête.
    public static BitmapSource? Donner(string cle, Func<SKImage> dessin, Dispatcher d, Action<BitmapSource> prete)
    {
        if (faites.TryGetValue(cle, out var im)) return im; if (attendues.TryGetValue(cle, out var l)) { l.Add(prete); return null; } attendues[cle] = [prete];
        file = file.ContinueWith(_ => { BitmapSource? b = null; try { using var i = dessin(); b = Wpf(i); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } d.BeginInvoke(() => { faites[cle] = b; attendues.Remove(cle, out var suite); if (b != null) foreach (var f in suite!) f(b); }); }, TaskScheduler.Default); return null;
    }
    public static void Oublier(string cle) => faites.Remove(cle);
    static BitmapSource Wpf(SKImage i) { using var b = new SKBitmap(new SKImageInfo(i.Width, i.Height, SKColorType.Bgra8888, SKAlphaType.Premul)); i.ReadPixels(b.Info, b.GetPixels(), b.RowBytes, 0, 0); var r = BitmapSource.Create(b.Width, b.Height, 96, 96, PixelFormats.Pbgra32, null, b.GetPixels(), b.ByteCount, b.RowBytes); r.Freeze(); return r; }
    static SKImage Dessiner(int l, int h, Action<SKCanvas> f) { using var s = SKSurface.Create(new SKImageInfo(l, h, SKColorType.Bgra8888, SKAlphaType.Premul)); f(s.Canvas); return s.Snapshot(); }
    /// Remplit l l'image en gardant ses proportions (cover).
    static void Remplir(SKCanvas c, SKImage i, int l, int h, float zoom = 1) { float k = Math.Max(l / (float)i.Width, h / (float)i.Height) * zoom; c.DrawImage(i, SKRect.Create((l - i.Width * k) / 2, (h - i.Height * k) / 2, i.Width * k, i.Height * k), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)); }
    static SKImage Premiere(Source s) => Image(s, .1);
    /// L'image d'un média à cet instant.
    public static SKImage Image(Source s, double t)
    {
        if (s.Genre == "image") return Medias.Photo(s.Chemin!); if (s.Genre != "video") return Peinture.Demo(1.2); using var v = new LecteurVideo(s.Chemin!); using var b = new SKBitmap(new SKImageInfo(v.L, v.H, SKColorType.Bgra8888, SKAlphaType.Premul)); v.Vers(Math.Min(t, Math.Max(s.Duree / 2, s.Duree - .1)), b, true); return SKImage.FromBitmap(b);
    }
    /// Un effet, un style de texte ou une couleur, montré sur la vidéo d'exemple.
    public static SKImage Modele(Montage S, double t, bool sombre = false)
    {
        if (fond == null) { using var p = Premiere(Projet.Exemple); fond = Dessiner(L, H, c => Remplir(c, p, L, H, 1.08f)); } S.Clips.Add(new() { Src = "demo", Out = 60 });
        using var s = SKSurface.Create(new SKImageInfo(L, H, SKColorType.Bgra8888, SKAlphaType.Premul)); using var x = new Cx(s); using var f = sombre ? Dessiner(L, H, c => { c.DrawImage(fond, 0, 0); c.DrawColor(new SKColor(22, 23, 24, 0x99), SKBlendMode.SrcOver); }) : null; Peinture.Composer(x, L, H, S, t, (_, _) => (f ?? fond, false)); return s.Snapshot();
    }
    /// La première image d'un projet, sans l'ouvrir. Un fichier du réseau n'est jamais touché.
    public static SKImage Couverture(string projet)
    {
        try
        {
            using var d = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(projet)); var r = d.RootElement; var k = r.Champ("S").Champ("clips").Liste().Concat(r.Champ("S").Champ("over").Liste()).Select(c => c.Champ("src").Texte()).FirstOrDefault(x => x != null) ?? throw new IOException("vide"); if (k == "demo") return Affiche(Projet.Exemple);
            var f = r.Champ("src").Champ(k).Champ("path").Texte() ?? ""; return Affiche(f.Length > 1 && f[0] is '\\' or '/' ? throw new IOException("réseau") : Medias.Examiner(f) ?? throw new IOException("introuvable"));
        }
        catch (System.Text.Json.JsonException) { throw new IOException("illisible"); }
    }
    /// L'affiche d'un média : une image, ou la forme du son.
    public static SKImage Affiche(Source s)
    {
        if (s.Genre != "audio") { using var p = Premiere(s); return Dessiner(328, 184, c => Remplir(c, p, 328, 184)); } const int N = 600; var m = new float[N];
        using (var l = new LecteurSon(s.Chemin!)) { var b = new float[9600]; long i = 0, tot = Math.Max(1, (long)(s.Duree * LecteurSon.Hz)); int n; while ((n = l.Lire(b)) > 0) for (int j = 0; j + 1 < n; j += 2, i++) { int k = (int)Math.Min(N - 1, i * N / tot); m[k] = Math.Max(m[k], Math.Abs(b[j])); } }
        return Dessiner(N, 60, c => { using var p = new SKPaint { Color = new(120, 196, 170) }; for (int i = 0; i < N; i++) c.DrawRect(i, 30 - m[i] * 28, 1, m[i] * 56 + 1, p); });
    }
}
