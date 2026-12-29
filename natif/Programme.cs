using SkiaSharp;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
namespace Zapcut;

public static class Programme
{
    static int ko, ok; static void Ok(string nom, bool v, string info = "") { if (v) ok++; else ko++; Console.WriteLine($"{(v ? "OK" : "KO")}  {nom}  {info}"); }

    [STAThread]
    public static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8; Ff.Init();
        if (a is ["--essai", var refs, var video, var voix]) { Donnees(refs, video); foreach (var carte in new[] { false, true }) Images(refs, carte); Catalogue.Base(); Exporter(video, voix); Console.WriteLine(ko > 0 ? $"{ko} problème(s)" : $"Tout est bon ({ok} vérifications)"); return ko > 0 ? 1 : 0; }
        Catalogue.Base(); if (a is ["--vitesse", var v2]) { Vitesse(v2); return 0; }
        bool cpu = a.Contains("--processeur"); int couches = 1, mesure = 0;
        foreach (var x in a) { if (x.StartsWith("--couches=")) couches = int.Parse(x[10..]); if (x.StartsWith("--mesure=")) mesure = int.Parse(x[9..]); }
        return new Application().Run(new Fenetre(a.FirstOrDefault(x => !x.StartsWith("--")), couches, mesure, cpu));
    }
    static SKImageInfo Info(int w, int h) => new(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
    public static Fx Boum(double t) => new() { Type = "explosion", T = t, D = 1.9, Seed = 12345 };
    /// Un projet d'un seul plan, comme à l'import.
    public static Projet Simple(string f)
    {
        var s = Medias.Examiner(f) ?? throw new IOException("Impossible de lire ce fichier. Essaie en MP4 (H.264)."); if (s.Genre == "audio") throw new IOException("Ouvre d'abord une vidéo ou une photo."); int l, h; if (s.Genre == "image") { using var i = Medias.Photo(f); (l, h) = (i.Width, i.Height); } else { using var v = new LecteurVideo(f); (l, h) = (v.L, v.H); }
        var p = new Projet(); p.Src["s1"] = s; p.S.Clips.Add(new() { Src = "s1", Out = s.Genre == "image" ? 3 : s.Duree, Fit = "" }); double r = l / (double)h; p.S.Ratio = r > 1.2 ? "16:9" : r < .85 ? "9:16" : "1:1"; return p;
    }

    /// Première différence entre ce que garde la version actuelle (a) et le natif (b). null si tout est pareil.
    static string? Diff(JsonElement a, JsonElement b, bool sansId, string ou = "")
    {
        if (a.Nul() && b.Nul()) return null; if (a.ValueKind != b.ValueKind) return $"{ou} : {a} / {b}";
        switch (a.ValueKind)
        {
            case JsonValueKind.Object: foreach (var k in a.EnumerateObject().Concat(b.EnumerateObject()).Select(x => x.Name).Distinct()) if (!(sansId && k == "id") && Diff(a.Champ(k), b.Champ(k), sansId, $"{ou}.{k}") is { } d) return d; return null;
            case JsonValueKind.Array: if (a.GetArrayLength() != b.GetArrayLength()) return $"{ou} : {a.GetArrayLength()} / {b.GetArrayLength()} éléments"; for (int i = 0; i < a.GetArrayLength(); i++) if (Diff(a[i], b[i], sansId, $"{ou}[{i}]") is { } d) return d; return null;
            case JsonValueKind.Number: return Math.Abs(a.GetDouble() - b.GetDouble()) <= 1e-9 * Math.Max(1, Math.Abs(a.GetDouble())) ? null : $"{ou} : {a} / {b}";
            default: return a.ToString() == b.ToString() ? null : $"{ou} : {a} / {b}";
        }
    }
    static JsonElement Js(object? o) => JsonSerializer.SerializeToElement(o, Json.Options);

    static void Donnees(string refs, string video)
    {
        using var d = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(refs, "projets.json"))); int n = 0; var faux = new List<string>();
        foreach (var x in d.RootElement.Champ("effets").Liste()) { n++; if (Diff(x[1], Js(EffetLib.Lire(x[0])), false) is { } e) faux.Add($"[{n - 1}]{e}"); } Ok("effets de bibliothèque, piégés compris, lus comme la version actuelle", faux.Count == 0, $"{n - faux.Count} sur {n} {string.Join(" | ", faux.Take(6))}");
        Source? Test(string _, string k, bool s) => k switch { "s1" => new("video", 20), "s2" => new("image", 15), "s3" => new("audio", 10), _ => null }; n = 0; faux.Clear();
        foreach (var x in d.RootElement.Champ("projets").Liste()) { n++; var p = Projet.Lire(x[0], Test); var e = Diff(x[1].Champ("S"), Js(p.S), true) ?? Diff(x[1].Champ("perdus"), Js(p.Perdus), true); using var r = JsonDocument.Parse(p.Ecrire()); e ??= Diff(Js(p.S), Js(Projet.Lire(r.RootElement, Test).S), true, "relu"); if (e != null) faux.Add($"[{n - 1}]{e}"); }
        Ok("projets, piégés compris, lus et relus comme la version actuelle", faux.Count == 0, $"{n - faux.Count} sur {n} {string.Join(" | ", faux.Take(6))}");

        string t = Path.Combine(Path.GetTempPath(), $"zapcut-essai-{Guid.NewGuid():N}.zapcut"); string? Refus(string s, bool accord = true) { File.WriteAllText(t, s); try { return Projet.Ouvrir(t, _ => accord) == null ? "refusé" : null; } catch (IOException e) { return e.Message; } }
        try
        {
            var p = Simple(Path.GetFullPath(video)); p.S.Fx.Add(Boum(1)); p.S.Texts.Add(new() { Text = "Été 🔥", T = 1, D = 2 }); p.Enregistrer(t); var q = Projet.Ouvrir(t, _ => false)!; var e1 = Diff(Js(new { p.S.Clips, p.S.Fx, p.S.Texts, p.S.Ratio }), Js(new { q.S.Clips, q.S.Fx, q.S.Texts, q.S.Ratio }), true); Ok("projet enregistré puis rouvert", e1 == null && q.Perdus.Count == 0 && q.Src["s1"].Chemin == p.Src["s1"].Chemin, e1 ?? "");
            Ok("faux projets refusés", Refus("MZ") != null && Refus("{}") != null && Refus("[]") != null && Refus("{\"S\":{},\"src\":5}") != null && Refus(new string('[', 5000)) != null);
            bool vu = false; File.WriteAllText(t, """{"S":{"clips":[]},"src":{"s1":{"path":"\\\\pirate\\x\\a.mp4"}}}"""); Ok("fichier du réseau : demande l'accord avant d'y toucher", Projet.Ouvrir(t, l => { vu = l.Single() == @"\\pirate\x\a.mp4"; return false; }) == null && vu);
            Ok("moitié d'emoji sans plantage", Refus("""{"S":{"texts":[{"text":"\ud83d"},{"text":"ok"}]},"src":{}}""") == null); Ok("fichiers interdits refusés", Medias.Examiner(@"C:\Windows\win.ini") == null && Medias.Examiner("app/exemple.mp4") == null && Medias.Examiner(@"C:\absent.mp4") == null);
        }
        finally { File.Delete(t); }
    }

    /// Le dessin natif contre les images tirées de la version actuelle.
    static void Images(string refs, bool carte)
    {
        using var d = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(refs, "cas.json"))); foreach (var l in d.RootElement.Champ("libs").Liste()) Catalogue.Ajouter(l); using var photo = SKImage.FromEncodedData(Path.Combine(refs, "image.png")); var res = new List<(string nom, double moy, double pc)>(); int i = 0; var nom = carte ? "carte graphique" : "processeur"; SKImage? demo = null; double td = -1;
        var sortie = Environment.GetEnvironmentVariable("ZAPCUT_IMAGES");
        foreach (var c in d.RootElement.Champ("cas").Liste())
        {
            int w = c.Champ("w").GetInt32(), h = c.Champ("h").GetInt32(); var S = c.Champ("S").Deserialize<Montage>(Json.Options)!; using var att = SKBitmap.Decode(Path.Combine(refs, $"{i}.png"), Info(w, h)); var b = Toiles(w, h, carte); if (b.Carte != carte) { Console.WriteLine("--  pas de carte graphique utilisable"); return; }
            Peinture.Composer(b.Dessin, w, h, S, c.Champ("t").GetDouble(), (o, t) => { if (o.Src == "s1") return (photo, true); if (td != t) { demo = Peinture.Demo(Math.Clamp(t, 0, 7.99)); td = t; } return (demo!, false); });
            var x = att.GetPixelSpan(); var y = b.Lire(); long s = 0; int fort = 0; for (int k = 0; k < x.Length; k++) { int e = Math.Abs(x[k] - y[k]); s += e; if (e > 32) fort++; } res.Add((c.Champ("nom").GetString()!, s / (x.Length * .75), fort * 100.0 / x.Length));
            if (sortie != null) { using var im = SKImage.FromPixelCopy(Info(w, h), y); using var f = File.Create(Path.Combine(sortie, $"{(carte ? "g" : "c")}{i}.png")); im.Encode(SKEncodedImageFormat.Png, 90).SaveTo(f); } i++;
        }
        foreach (var t in toiles.Values) t.Dispose(); toiles.Clear();
        /* Les bords des lettres tombent parfois un quart de pixel à côté : invisible, mais compté. */
        var mal = res.Select((r, n) => (r, n)).Where(x => x.r.moy > 2.5 || x.r.pc > (x.r.nom.StartsWith("texte") ? 1.2 : 1)).OrderByDescending(x => x.r.pc).ToList(); Ok($"{res.Count} images comme la version actuelle ({nom})", mal.Count == 0, $"{res.Count - mal.Count} bonnes, écart moyen {res.Average(r => r.moy):F2} sur 255, pire {res.Max(r => r.moy):F2}"); foreach (var (r, n) in mal.Take(40)) Console.WriteLine($"      {n} {r.nom} : écart {r.moy:F2}, points très différents {r.pc:F1} %");
    }
    static readonly Dictionary<(int, int), Toile> toiles = []; static Toile Toiles(int w, int h, bool carte) => toiles.TryGetValue((w, h), out var t) ? t.Prendre() : toiles[(w, h)] = new(w, h, carte);

    static void Exporter(string video, string voix)
    {
        string f = Path.Combine(Path.GetTempPath(), $"zapcut-essai-{Guid.NewGuid():N}.mp4"), tel = f + ".tel.mp4";
        try
        {
            var p = Simple(Path.GetFullPath(video)); p.S.Fx.Add(Boum(2)); using var ls = new LecteurSon(voix); var son = ls.Tout(); double d = p.S.Duree; son = son[..Math.Min(son.Length, (int)(d * LecteurSon.Hz) * 2)]; var enc = Export.Encodeur(); Export.Projet(f, p, son, enc);
            using var r = new LecteurVideo(f); using var rs = new LecteurSon(f); var s2 = rs.Tout(); Ok("vidéo exportée et relue", Math.Abs(r.Duree - d) < .1 && r.L == 1280 && r.H == 720, $"{r.Duree:F2} s pour {d:F2} s, encodeur {enc}, {new FileInfo(f).Length / 1e6:F1} Mo");
            double Force(float[] x) => Math.Sqrt(x.Average(q => (double)q * q)); Ok("le son est dedans", Force(s2) > Force(son) * .8 && Force(s2) < Force(son) * 1.2, $"niveau {Force(s2):F3} pour {Force(son):F3}");
            int n = 0; using var t = new SKBitmap(Info(1280, 720)); for (double q = 0; q < d - .01; q += 1 / 30.0) if (r.Vers(q, t)) n++; Ok("aucune image perdue", n == (int)Math.Round(d * 30), $"{n} images pour {d * 30:F0}");
            double Clair(double q) { r.Vers(q, t, true); long s = 0; foreach (var x in t.GetPixelSpan()) s += x; return s / (double)t.ByteCount; } double av = Clair(1.9), pe = Clair(2.05); Ok("l'explosion est au bon moment", pe > av + 20, $"luminosité {av:F0} puis {pe:F0}");
            /* Une vidéo filmée debout : couchée dans le fichier, avec l'ordre de la tourner. */
            using (var x = Process.Start(new ProcessStartInfo(Path.Combine(Ff.Dossier, "ffmpeg.exe"), ["-loglevel", "error", "-y", "-display_rotation", "-90", "-i", video, "-t", "1", "-c", "copy", tel]) { CreateNoWindow = true })!) x.WaitForExit();
            using var debout = new LecteurVideo(tel); using var couche = new LecteurVideo(video); using var bd = new SKBitmap(Info(720, 1280)); using var bc = new SKBitmap(Info(1280, 720)); debout.Vers(0, bd); couche.Vers(0, bc); int pareils = 0; for (int i = 0; i < 100; i++) { int x = 13 * i % 1280, y = 53 * i % 720; var (a1, a2) = (bc.GetPixel(x, y), bd.GetPixel(719 - y, x)); if (Math.Abs(a1.Red - a2.Red) + Math.Abs(a1.Green - a2.Green) + Math.Abs(a1.Blue - a2.Blue) < 12) pareils++; } double teinte = bc.GetPixelSpan().ToArray().Take(400000).Distinct().Count(); Ok("vidéo de téléphone remise debout", debout.L == 720 && debout.H == 1280 && pareils > 95 && teinte > 50, $"{debout.L}x{debout.H}, {pareils} points sur 100 au bon endroit");
        }
        finally { File.Delete(f); File.Delete(tel); }
    }

    static void Vitesse(string video)
    {
        var p = Simple(Path.GetFullPath(video)); double d = p.S.Duree; Console.WriteLine($"{Path.GetFileName(video)}, {d:F1} s"); var w = Stopwatch.StartNew(); var enc = Export.Encodeur(); var son = new float[(int)(d * LecteurSon.Hz) * 2];
        foreach (var (type, m) in Catalogue.Fx.OrderBy(x => x.Key)) { using var b = new Toile(1280, 720); var S = new Montage { Clips = [new() { Src = "demo", Out = 8 }], Fx = [new() { Type = type, D = m.Duree, Seed = 5 }] }; using var im = Peinture.Demo(1); w.Restart(); for (int i = 0; i < 30; i++) { Peinture.Composer(b.Dessin, 1280, 720, S, m.Duree * i / 30, (_, _) => (im, false)); b.Lire(); } double ms = w.Elapsed.TotalMilliseconds / 30; if (ms > 20) Console.WriteLine($"  effet lent : {m.Nom}, {ms:F0} ms par image"); }
        foreach (var hd in new[] { false, true }) { p.S.Hd = hd; p.S.Fx = [Boum(2)]; var f = Path.Combine(Path.GetTempPath(), $"zapcut-vitesse-{Guid.NewGuid():N}.mp4"); w.Restart(); try { Export.Projet(f, p, son, enc); Console.WriteLine($"  export {(hd ? 1080 : 720)}p avec {enc} : {d / w.Elapsed.TotalSeconds:F1} fois le temps réel"); } finally { File.Delete(f); } }
    }
}
