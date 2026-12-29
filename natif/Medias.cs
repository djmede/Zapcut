using FFmpeg.AutoGen;
using SkiaSharp;
using System.IO;
namespace Zapcut;

/// Les images d'un montage, lues dans l'ordre pour l'export. L'aperçu a ses propres lecteurs, sur d'autres fils (Fenetre.cs).
public sealed class Medias(Projet p) : IDisposable
{
    static readonly HashSet<string> Videos = [".mp4", ".m4v", ".mov", ".webm", ".mkv", ".avi", ".ogv"], Photos = [".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp", ".avif"], Sons = [".mp3", ".wav", ".m4a", ".aac", ".ogg", ".flac", ".opus"];
    static string F(string nom, params IEnumerable<string> l) => $"{nom}|{string.Join(";", l.Select(x => "*" + x))}"; public static string Filtre => F("Vidéos, photos et sons", [.. Videos, .. Photos, .. Sons]); public static string FiltreSon => F("Sons", Sons);

    /// Regarde un fichier avant de l'accepter : adresse complète, type connu, contenu lisible. null sinon.
    public static Source? Examiner(string f, string cle = "", bool son = false)
    {
        var x = Path.GetExtension(f).ToLowerInvariant(); if (!Path.IsPathFullyQualified(f) || !(Videos.Contains(x) || Photos.Contains(x) || Sons.Contains(x)) || !File.Exists(f)) return null;
        try
        {
            if (Photos.Contains(x) && !son) { using var i = Photo(f); return new("image", 15, Path.GetFileName(f), f, Forme: i.Width / (double)i.Height); } bool s = son || Sons.Contains(x);
            using var l = s ? new Lecteur(f, AVMediaType.AVMEDIA_TYPE_AUDIO) : new LecteurVideo(f); return l.Duree > 0 ? new(s ? "audio" : "video", l.Duree, Path.GetFileName(f), f, s && !Sons.Contains(x), l is LecteurVideo v ? v.L / (double)v.H : 0) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }
    public static SKImage Photo(string f)
    {
        using var c = SKCodec.Create(f);
        if (c == null) { /* AVIF et formats rares */ using var v = new LecteurVideo(f); using var b = new SKBitmap(new SKImageInfo(v.L, v.H, SKColorType.Bgra8888, SKAlphaType.Premul)); if (!v.Vers(0, b)) throw new IOException("Photo illisible"); return SKImage.FromBitmap(b); }
        using var brut = SKBitmap.Decode(c, new SKImageInfo(c.Info.Width, c.Info.Height, SKColorType.Bgra8888, SKAlphaType.Premul)) ?? throw new IOException("Photo illisible"); int o = (int)c.EncodedOrigin; if (o <= 1) return SKImage.FromBitmap(brut);
        /* L'appareil photo note comment il était tenu (valeurs EXIF 2 à 8). */
        bool cote = o >= 5; using var droit = new SKBitmap(new SKImageInfo(cote ? brut.Height : brut.Width, cote ? brut.Width : brut.Height, SKColorType.Bgra8888, SKAlphaType.Premul)); using var k = new SKCanvas(droit);
        k.Translate(droit.Width / 2f, droit.Height / 2f); if (o is 2 or 5 or 4 or 7) k.Scale(-1, 1); k.RotateDegrees(o switch { 3 or 4 => 180, 6 => 90, 5 => 270, 8 => 270, 7 => 90, _ => 0 }); k.DrawBitmap(brut, -brut.Width / 2f, -brut.Height / 2f, Cx.Lisse); k.Flush(); return SKImage.FromBitmap(droit);
    }

    readonly Dictionary<string, SKImage> photos = []; readonly Dictionary<double, (LecteurVideo v, SKBitmap b)> videos = []; readonly Dictionary<double, double> vus = []; SKImage? demo, derniere;
    public (SKImage, bool)? Image(Plan o, double t)
    {
        var s = p.Src[o.Src]; if (s.Genre == "demo") { demo?.Dispose(); return (demo = Peinture.Demo(Math.Clamp(t, 0, 7.99)), false); }
        if (s.Genre == "image") { if (!photos.TryGetValue(o.Src, out var i)) photos[o.Src] = i = Photo(s.Chemin!); return (i, true); }
        if (!videos.TryGetValue(o.Id, out var l)) { var v = new LecteurVideo(s.Chemin!); videos[o.Id] = l = (v, new(new SKImageInfo(v.L, v.H, SKColorType.Bgra8888, SKAlphaType.Premul))); }
        double av = vus.GetValueOrDefault(o.Id, -9); l.v.Vers(t, l.b, t < av || t > av + 2); vus[o.Id] = t; derniere?.Dispose(); return (derniere = SKImage.FromPixels(l.b.PeekPixels()), false);
    }
    /// Ferme les vidéos des plans déjà passés : un montage aux silences coupés a des centaines de plans.
    public void Oublier(double t) { foreach (var o in p.S.Over.Where(o => o.T + o.Duree < t).Concat(Passes(t))) if (videos.Remove(o.Id, out var l)) { l.v.Dispose(); l.b.Dispose(); } }
    IEnumerable<Plan> Passes(double t) { double s = 0; foreach (var c in p.S.Clips) { s += c.Duree; if (s < t) yield return c; else yield break; } }
    public void Dispose() { foreach (var i in photos.Values) i.Dispose(); foreach (var (v, b) in videos.Values) { v.Dispose(); b.Dispose(); } demo?.Dispose(); derniere?.Dispose(); }
}
