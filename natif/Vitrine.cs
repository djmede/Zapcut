using SkiaSharp;
using System.IO;
namespace Zapcut;

/// Les images de l'installateur, faites avec les vrais outils de Zapcut : Zapcut.exe --vitrine=natif/installateur
/// Une vidéo d'exemples de montage qui tourne en boucle, son image fixe, et les boutons à chaque taille d'écran.
static class Vitrine
{
    const double Scene = 3.8, Fondu = .5, Pas = Scene - Fondu; const int L = 1280, H = 720;
    public static void Faire(string dossier)
    {
        Directory.CreateDirectory(dossier); var film = Path.Combine(AppContext.BaseDirectory, "exemple.mp4"); static double N() => new Fx().Id + new Titre().Id;
        /* Dans l'exemple : la ville jusqu'à 4,8 s, puis les montagnes. */
        Projet P(Action<Montage> f) { var p = new Projet(); p.Src["s1"] = Medias.Examiner(film) ?? throw new IOException("exemple.mp4 manque"); f(p.S); return p; } Plan Ville(double de = 0, double v = 1) => new() { Src = "s1", In = de, Out = Math.Min(4.75, de + Scene * v), Speed = v }; Plan Mont(double v = .8) => new() { Src = "s1", In = 4.9, Out = 4.9 + Scene * v, Speed = v };
        var effet = P(s => { s.Clips = [Ville()]; s.Fx = [new() { Id = N(), Seed = 12, Type = "explosion", T = 1.1, D = 2, X = .3, Y = .72 }]; });
        var avant = P(s => { var c = Mont(); c.Sa = .35; c.Co = .8; s.Clips = [c]; }); var apres = P(s => { var c = Mont(); c.Sa = 1.25; c.Co = 1.12; s.Clips = [c]; s.Look = "chaud"; });
        (double, double, string)[] mots = [(.3, .7, "Ce"), (.7, 1, "soir"), (1, 1.4, "on"), (1.4, 1.9, "roule"), (1.9, 2.3, "de"), (2.3, 3.4, "nuit")]; var titres = P(s => { s.Clips = [Ville(.9)]; s.Look = "froid"; s.Texts = [new() { Mots = [.. mots.Select(m => new MotDit(m.Item1, m.Item2, m.Item3))], Text = "Ce soir on roule de nuit", T = .3, D = 3.4, X = .5, Y = .72 }]; s.Sub.Y = .72; });
        var titre = P(s => { s.Clips = [Mont(.6)]; s.Texts = [new() { Text = "SOMMET", T = .5, D = 3.2, X = .32, Y = .36, Size = 1.2, Color = "#ffd27a" }]; s.Over = [new() { Src = "s1", In = 1, Out = 1 + Scene, T = 0, N = 1, X = .78, Y = .34, Z = .3 }]; });
        var h = P(s => s.Clips = [Mont()]); var v = P(s => { s.Clips = [Mont()]; s.Ratio = "9:16"; }); var c1 = P(s => { s.Clips = [Mont()]; s.Ratio = "1:1"; });
        List<Medias> lus = []; List<SKSurface> toiles = []; Func<double, SKImage> Vue(Projet p, int l, int ht) { var m = new Medias(p); lus.Add(m); var s = SKSurface.Create(new SKImageInfo(l, ht, SKColorType.Bgra8888, SKAlphaType.Premul)); toiles.Add(s); var c = new Cx(s); return t => { Peinture.Composer(c, l, ht, p.S, Math.Min(t, Scene - .04), m.Image); return s.Snapshot(); }; }
        static double Doux(double x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }
        var ve = Vue(effet, L, H); var va = Vue(avant, L, H); var vp = Vue(apres, L, H); var vs = Vue(titres, L, H); var vt = Vue(titre, L, H); var f1 = Vue(h, 640, 360); var f2 = Vue(v, 270, 480); var f3 = Vue(c1, 360, 360);
        (string nom, Action<SKCanvas, double> dessin)[] scenes = [
            ("Des effets en un clic", (k, t) => { using var i = ve(t); k.DrawImage(i, 0, 0); }),
            ("Des couleurs qui changent tout", (k, t) => { using var a = va(t); using var b = vp(t); float x = (float)(L * (.95 - .75 * Doux((t - .6) / 2))); k.DrawImage(a, 0, 0); k.Save(); k.ClipRect(new(x, 0, L, H)); k.DrawImage(b, 0, 0); k.Restore(); using var p = new SKPaint { Color = SKColors.White, IsAntialias = true }; k.DrawRect(x - 1.5f, 0, 3, H, p); }),
            ("Des sous-titres écrits tout seuls", (k, t) => { using var i = vs(t); k.DrawImage(i, 0, 0); }),
            ("Des titres, une image dans l'image", (k, t) => { using var i = vt(t); k.DrawImage(i, 0, 0); }),
            ("Un seul montage, trois formats", (k, t) => { using var i = f1(t); using var j = f2(t); using var q = f3(t); k.Clear(new SKColor(0x1b, 0x1c, 0x1e)); void Un(SKImage im, float x, float y, float l, float g) { var r = SKRect.Create(x, y, l, g); k.Save(); k.ClipRoundRect(new SKRoundRect(r, 12), SKClipOperation.Intersect, true); k.DrawImage(im, r, Cx.Lisse); k.Restore(); } Un(i, 70, 180, 512, 288); Un(j, 642, 96, 258, 459); Un(q, 960, 197, 254, 254); })];
        using var police = new SKFont(Ecrit.R500, 30) { Subpixel = true }; using var blanc = new SKPaint { Color = SKColors.White, IsAntialias = true }; using var bas = new SKPaint { Shader = SKShader.CreateLinearGradient(new(0, H - 170), new(0, H), [new SKColor(0x16, 0x17, 0x18, 0), new SKColor(0x16, 0x17, 0x18, 235)], SKShaderTileMode.Clamp) };
        double duree = Pas * scenes.Length; using var une = SKSurface.Create(new SKImageInfo(L, H, SKColorType.Bgra8888, SKAlphaType.Premul));
        void Une(SKCanvas k, int n, double t, double a) { une.Canvas.Clear(SKColors.Black); scenes[n].dessin(une.Canvas, t); une.Canvas.DrawRect(0, H - 170, L, 170, bas); une.Canvas.DrawText(scenes[n].nom, 44, H - 44, police, blanc); using var i = une.Snapshot(); using var p = new SKPaint { Color = SKColors.White.WithAlpha((byte)Math.Round(a * 255)) }; k.DrawImage(i, 0, 0, p); }
        /* La dernière scène se fond dans la première : la boucle ne se voit pas. */
        void Image(SKCanvas k, double t) { int n = (int)(t / Pas) % scenes.Length; double d = t - n * Pas; if (d < Fondu) { Une(k, (n + scenes.Length - 1) % scenes.Length, d + Pas, 1); Une(k, n, d, Doux(d / Fondu)); } else Une(k, n, d, 1); }
        try
        {
            var mp4 = Path.Combine(Path.GetTempPath(), $"zapcut-vitrine-{Guid.NewGuid():N}.mp4"); Export.Creer(mp4, L, H, duree, new Mixeur(new Projet(), 0), (c, t) => Image(c.K, t), Export.Encodeur());
            /* Cinepak : vieux et lent à fabriquer (quelques minutes), mais tous les Windows le lisent. Le lecteur WMV restait vide après une mise en veille. */
            static void Outil(params string[] a) { using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Ff.Dossier, "ffmpeg.exe"), ["-v", "error", "-y", .. a]) { UseShellExecute = false, RedirectStandardError = true })!; var e = p.StandardError.ReadToEnd(); p.WaitForExit(); if (p.ExitCode != 0) throw new IOException($"ffmpeg {p.ExitCode} : {e}"); }
            string Bout(int n) => $"{mp4}.{n}.avi"; string S(double x) => x.ToString(System.Globalization.CultureInfo.InvariantCulture); const int bouts = 10; double part = duree / bouts;
            Parallel.For(0, bouts, new() { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, n => Outil("-ss", S(n * part), "-t", S(part), "-i", mp4, "-an", "-vf", "scale=800:448,setsar=1,fps=20", "-c:v", "cinepak", "-q:v", "20", "-threads", "1", Bout(n)));
            File.WriteAllLines(mp4 + ".txt", Enumerable.Range(0, bouts).Select(n => $"file '{Bout(n).Replace('\\', '/')}'")); Outil("-f", "concat", "-safe", "0", "-i", mp4 + ".txt", "-c", "copy", Path.Combine(dossier, "exemples.avi")); foreach (var x in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(mp4) + "*")) File.Delete(x);
            using var fixe = SKSurface.Create(new SKImageInfo(L, H, SKColorType.Bgra8888, SKAlphaType.Premul)); Image(fixe.Canvas, 1.9); using var im = fixe.Snapshot(); foreach (var (z, n) in new[] { (100, 800), (150, 1200) }) Bmp(Path.Combine(dossier, $"image-{z}.bmp"), n, n * 9 / 16, k => k.DrawImage(im, new SKRect(0, 0, n, n * 9 / 16), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)));
            foreach (var z in new[] { 100, 125, 150, 175, 200 }) foreach (var (f, n) in new[] { ("installer", "Installer"), ("ouvrir", "Ouvrir Zapcut") }) Bmp(Path.Combine(dossier, $"{f}-{z}.bmp"), 168 * z / 100, 40 * z / 100, k => { k.Clear(new SKColor(0xff, 0x6f, 0x4e)); using var p = new SKFont(Ecrit.R500, 15f * z / 100) { Subpixel = true, Hinting = SKFontHinting.None }; using var brun = new SKPaint { Color = new SKColor(0x2a, 0x12, 0x0b), IsAntialias = true }; k.DrawText(n, 84f * z / 100, 25.5f * z / 100, SKTextAlign.Center, p, brun); });
        }
        finally { foreach (var m in lus) m.Dispose(); foreach (var s in toiles) s.Dispose(); }
    }
    /// Un .bmp 24 bits : le seul format que l'installateur lit sans aide.
    static void Bmp(string f, int l, int h, Action<SKCanvas> dessin)
    {
        using var b = new SKBitmap(new SKImageInfo(l, h, SKColorType.Bgra8888, SKAlphaType.Opaque)); using (var k = new SKCanvas(b)) dessin(k); int ligne = (l * 3 + 3) & ~3; using var w = new BinaryWriter(File.Create(f)); w.Write((short)0x4D42); w.Write(54 + ligne * h); w.Write(0); w.Write(54); w.Write(40); w.Write(l); w.Write(h); w.Write((short)1); w.Write((short)24); w.Write(0); w.Write(ligne * h); w.Write(2835); w.Write(2835); w.Write(0L);
        var r = new byte[ligne]; var o = b.GetPixelSpan(); for (int y = h - 1; y >= 0; y--) { for (int x = 0; x < l; x++) { int i = (y * l + x) * 4; r[x * 3] = o[i]; r[x * 3 + 1] = o[i + 1]; r[x * 3 + 2] = o[i + 2]; } w.Write(r); }
    }
}
