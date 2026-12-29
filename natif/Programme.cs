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
        if (a is ["--essai-son", var rs]) { Sons(rs); return ko > 0 ? 1 : 0; }
        if (a is ["--long", var vl]) { Long(vl); return 0; }
        if (a is ["--essai", var refs, var video, var voix]) { Donnees(refs, video); Sons(refs); foreach (var carte in new[] { false, true }) Images(refs, carte); Catalogue.Base(); Exporter(video, voix); Console.WriteLine(ko > 0 ? $"{ko} problème(s)" : $"Tout est bon ({ok} vérifications)"); return ko > 0 ? 1 : 0; }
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

    static float[] Mixer(Projet p, double depart = 0) { using var m = new Mixeur(p, depart); var b = new float[(int)Math.Round((p.S.Duree - depart) * LecteurSon.Hz) * 2]; m.Lire(b); if (m.Erreur != null) throw new IOException(m.Erreur); return b; }
    /// Le mixage natif contre les sons tirés de la version actuelle.
    static void Sons(string refs)
    {
        using var d = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(refs, "sons.json"))); Catalogue.Ajouter(d.RootElement.Champ("lib")); int i = 0, bons = 0; var faux = new List<string>(); var w = Stopwatch.StartNew(); double total = 0;
        Source? Src(string _, string k, bool s) => k switch { "s1" => new("video", 8, "s1", Path.GetFullPath(Path.Combine(refs, "s1.mov"))), "s3" => new("audio", 6, "s3", Path.GetFullPath(Path.Combine(refs, "s3.wav"))), _ => null };
        foreach (var c in d.RootElement.Champ("cas").Liste())
        {
            var nom = c.Champ("nom").GetString()!; using var j = JsonDocument.Parse("{\"S\":" + c.Champ("S").GetRawText() + ",\"src\":{\"s1\":{\"path\":\"-\"},\"s3\":{\"path\":\"-\"}}}"); var a = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(File.ReadAllBytes(Path.Combine(refs, $"son-{i++}.f32"))).ToArray(); var b = Mixer(Projet.Lire(j.RootElement, Src), c.Champ("depart").GetDouble()); if (Environment.GetEnvironmentVariable("ZAPCUT_SONS") is { } o) File.WriteAllBytes(Path.Combine(o, $"{i - 1}.f32"), System.Runtime.InteropServices.MemoryMarshal.AsBytes(b.AsSpan()).ToArray()); total += b.Length / 2.0 / LecteurSon.Hz;
            /* La version actuelle sort avec 6 ms de retard. Le souffle des bruitages est tiré au hasard : là, on compare le volume et l'instant moyen (0,05 s compte pour 10 %). */
            int dec = Limiteur.Retard * 2, n = Math.Min(a.Length - dec, b.Length); bool bruit = nom.StartsWith("bruitage") || nom.StartsWith("effet de"); double fort = 0, ecart = 0, ea = 0, eb = 0; double grave = 0, gf = 0; for (int k = 0; k < n; k++) { double x = a[k + dec], y = b[k]; fort += x * x; ecart += (x - y) * (x - y); if (k >= 16) { double u = 0, v2 = 0; for (int q = 0; q < 16; q += 2) { u += a[k + dec - q]; v2 += b[k - q]; } grave += (u - v2) * (u - v2); gf += u * u; } }
            /* Au-dessus de 5 kHz environ, un décalage de moins d'un échantillon suffit à faire un écart qu'on n'entend pas. */
            if (!bruit && gf > 0) ecart = fort * grave / gf;
            if (bruit) { double ta = 0, tb = 0; for (int k = 0; k < n; k++) { double x = a[k + dec] * a[k + dec], y = b[k] * b[k]; ea += x; eb += y; ta += x * k; tb += y * k; } ecart = fort * Math.Pow(Math.Max(Math.Abs(Math.Sqrt(eb / ea) - 1), Math.Abs(ta / ea - tb / eb) / 96000 * 2), 2); }
            double pc = 100 * Math.Sqrt(ecart / Math.Max(fort, 1e-12)); if (fort < 1e-9 ? ecart < 1e-9 : pc < (bruit ? 25 : 3)) bons++; else faux.Add($"{nom} : écart {pc:F1} %"); if (Environment.GetEnvironmentVariable("ZAPCUT_DETAIL") != null) Console.WriteLine($"      {nom} : {pc:F2} %, volume {Math.Sqrt(fort / n):F4}");
        }
        Ok("sons mixés comme la version actuelle", faux.Count == 0, $"{bons} sur {i}, {total / w.Elapsed.TotalSeconds:F0} fois plus vite que la lecture {string.Join(" | ", faux)}");
        /* Vitesse : la durée change, pas la hauteur de la voix. */
        foreach (var v in new[] { .25, .5, 1.5, 4 }) { var p = new Projet(); p.Src["s1"] = new("audio", 6, "ton", Path.Combine(refs, "ton.wav")); p.S.Clips.Add(new() { Src = "s1", Out = 4, Speed = v }); p.Src["s1"] = p.Src["s1"] with { Genre = "video" }; var b = Mixer(p); int z = 0, m = b.Length / 2, de = m / 4, a = m * 3 / 4; double e = 0; for (int k = de; k < a; k++) { if (b[2 * k] < 0 && b[2 * k + 2] >= 0) z++; e += b[2 * k] * b[2 * k]; } double hz = z * (double)LecteurSon.Hz / (a - de); Ok($"vitesse {v} : même hauteur de voix", Math.Abs(hz - 300) < 6 && Math.Sqrt(e / (a - de)) > .2, $"{hz:F0} Hz pour 300, volume {Math.Sqrt(e / (a - de)):F2}"); }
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
            var p = Simple(Path.GetFullPath(video)); p.S.Fx.Add(Boum(2)); p.S.Trk["FXm"] = 1; var sv = new Source("audio", 8, "voix", Path.GetFullPath(voix)); p.Src["s2"] = sv; double d = p.S.Duree; p.S.Aud.Add(new() { Src = "s2", T = 0, Out = d, N = 1 }); var son = Mixer(p); var enc = Export.Encodeur(); Export.Projet(f, p, enc);
            using var r = new LecteurVideo(f); using var rs = new LecteurSon(f); var s2 = rs.Tout(); Ok("vidéo exportée et relue", Math.Abs(r.Duree - d) < .1 && r.L == 1280 && r.H == 720, $"{r.Duree:F2} s pour {d:F2} s, encodeur {enc}, {new FileInfo(f).Length / 1e6:F1} Mo");
            double Force(float[] x) => Math.Sqrt(x.Average(q => (double)q * q)); Ok("le son est dedans", Force(s2) > Force(son) * .8 && Force(s2) < Force(son) * 1.2, $"niveau {Force(s2):F3} pour {Force(son):F3}");
            int n = 0; using var t = new SKBitmap(Info(1280, 720)); for (double q = 0; q < d - .01; q += 1 / 30.0) if (r.Vers(q, t)) n++; Ok("aucune image perdue", n == (int)Math.Round(d * 30), $"{n} images pour {d * 30:F0}");
            /* Chaque image de la vidéo contre le dessin : un encodeur peut mélanger des images sans rien dire. */
            using (var ex = new LecteurVideo(f)) using (var md = new Medias(p)) using (var de = new Toile(1280, 720)) { var fausses = new List<int>(); for (int i = 0; i < (int)(d * 30); i++) { ex.Vers(i / 30.0, t); Peinture.Composer(de.Dessin, 1280, 720, p.S, i / 30.0, md.Image); var u = t.GetPixelSpan(); var v = de.Lire(); long e = 0; for (int q = 0; q < u.Length; q += 28) e += Math.Abs(u[q] - v[q]); if (e / (u.Length / 28.0) > 6) fausses.Add(i); } Ok("chaque image est la bonne", fausses.Count == 0, $"{fausses.Count} fausses {string.Join(" ", fausses.Take(8))}"); }
            double Clair(double q) { r.Vers(q, t, true); long s = 0; foreach (var x in t.GetPixelSpan()) s += x; return s / (double)t.ByteCount; } double av = Clair(1.9), pe = Clair(2.05); Ok("l'explosion est au bon moment", pe > av + 20, $"luminosité {av:F0} puis {pe:F0}");
            /* Les couleurs de la vidéo contre celles du dessin, en carré HD : 1350 points de large, pas un multiple de 4. */
            foreach (var carte in new[] { true, false })
            {
                var c = Simple(Path.GetFullPath("tests/ref/image.png") is var im && File.Exists(im) ? im : video); c.S.Clips[0].Out = .5; c.S.Ratio = "1:1"; c.S.Hd = true; c.S.Look = "chaud"; var fc = f + (carte ? ".g.mp4" : ".c.mp4"); Export.Projet(fc, c, enc, carte: carte); using var lu = new LecteurVideo(fc); using var recu = new SKBitmap(Info(1350, 1350)); lu.Vers(.2, recu); using var dess = new Toile(1350, 1350, carte); using var md = new Medias(c); Peinture.Composer(dess.Dessin, 1350, 1350, c.S, .2, md.Image);
                var u = recu.GetPixelSpan(); var v = dess.Lire(); long e = 0; var sens = new long[3]; for (int q = 0; q < u.Length; q++) if (q % 4 < 3) { e += Math.Abs(u[q] - v[q]); sens[q % 4] += u[q] - v[q]; } double px = 1350 * 1350; Ok($"couleurs exactes dans la vidéo ({(carte ? "carte graphique" : "processeur")})", lu.L == 1350 && lu.H == 1350 && e / px / 3 < 3 && sens.All(z => Math.Abs(z / px) < 1), $"{lu.L}x{lu.H}, écart moyen {e / px / 3:F2} sur 255, dérive bleu {sens[0] / px:F2} vert {sens[1] / px:F2} rouge {sens[2] / px:F2}");
            }
            string? pris = null; try { Export.Projet(f, p, enc); } catch (IOException e) { pris = e.Message; } Ok("vidéo déjà ouverte ailleurs : prévenu tout de suite", pris != null, pris ?? "");
            var att = Stopwatch.StartNew(); string? non = null; try { Export.Projet(Path.Combine(Path.GetTempPath(), "zapcut-dossier-absent", "x.mp4"), p, enc); } catch (IOException e) { non = e.Message; } Ok("export impossible : un message, pas de blocage", non != null && att.Elapsed.TotalSeconds < 10, non?.Trim().Split('\n')[0] ?? "");
            non = null; try { Export.Projet(f + ".annule.mp4", p, enc, q => { if (q > .1) throw new OperationCanceledException(); }); } catch (OperationCanceledException) { non = "ok"; } Ok("export arrêté en route : rien ne reste", non != null && !File.Exists(f + ".annule.mp4") && !File.Exists(f + ".annule.mp4.part"));
            /* Une vidéo filmée debout : couchée dans le fichier, avec l'ordre de la tourner. */
            using (var x = Process.Start(new ProcessStartInfo(Path.Combine(Ff.Dossier, "ffmpeg.exe"), ["-loglevel", "error", "-y", "-display_rotation", "-90", "-i", video, "-t", "1", "-c", "copy", tel]) { CreateNoWindow = true })!) x.WaitForExit();
            using var debout = new LecteurVideo(tel); using var couche = new LecteurVideo(video); using var bd = new SKBitmap(Info(720, 1280)); using var bc = new SKBitmap(Info(1280, 720)); debout.Vers(0, bd); couche.Vers(0, bc); int pareils = 0; for (int i = 0; i < 100; i++) { int x = 13 * i % 1280, y = 53 * i % 720; var (a1, a2) = (bc.GetPixel(x, y), bd.GetPixel(719 - y, x)); if (Math.Abs(a1.Red - a2.Red) + Math.Abs(a1.Green - a2.Green) + Math.Abs(a1.Blue - a2.Blue) < 12) pareils++; } double teinte = bc.GetPixelSpan().ToArray().Take(400000).Distinct().Count(); Ok("vidéo de téléphone remise debout", debout.L == 720 && debout.H == 1280 && pareils > 95 && teinte > 50, $"{debout.L}x{debout.H}, {pareils} points sur 100 au bon endroit");
        }
        finally { foreach (var x in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(f) + "*")) File.Delete(x); }
    }

    /// Un montage de 100 plans courts, puis le son d'une longue vidéo : temps et mémoire.
    static void Long(string video)
    {
        var p = Simple(Path.GetFullPath(video)); double d = p.S.Duree; p.S.Clips = [.. Enumerable.Range(0, 100).Select(i => new Plan { Src = "s1", In = i * 1.37 % (d - 1), Out = i * 1.37 % (d - 1) + .4 })]; var f = Path.Combine(Path.GetTempPath(), $"zapcut-long-{Guid.NewGuid():N}.mp4"); var w = Stopwatch.StartNew(); long Mo() { using var q = Process.GetCurrentProcess(); return q.PeakWorkingSet64 >> 20; }
        try { Export.Projet(f, p, Export.Encodeur()); Console.WriteLine($"100 plans, {p.S.Duree:F0} s : {p.S.Duree / w.Elapsed.TotalSeconds:F1} fois le temps réel, mémoire au plus haut {Mo()} Mo"); } finally { File.Delete(f); }
        p = Simple(Path.GetFullPath(video)); w.Restart(); using var m = new Mixeur(p); var b = new float[96000]; for (double t = 0; t < d; t++) m.Lire(b); Console.WriteLine($"son de {d / 60:F0} min : {d / w.Elapsed.TotalSeconds:F0} fois plus vite que la lecture, mémoire au plus haut {Mo()} Mo {m.Erreur}");
    }

    static void Vitesse(string video)
    {
        var p = Simple(Path.GetFullPath(video)); double d = p.S.Duree; Console.WriteLine($"{Path.GetFileName(video)}, {d:F1} s"); var w = Stopwatch.StartNew(); var enc = Export.Encodeur();
        foreach (var (type, m) in Catalogue.Fx.OrderBy(x => x.Key)) { using var b = new Toile(1280, 720); var S = new Montage { Clips = [new() { Src = "demo", Out = 8 }], Fx = [new() { Type = type, D = m.Duree, Seed = 5 }] }; using var im = Peinture.Demo(1); w.Restart(); for (int i = 0; i < 30; i++) { Peinture.Composer(b.Dessin, 1280, 720, S, m.Duree * i / 30, (_, _) => (im, false)); b.Lire(); } double ms = w.Elapsed.TotalMilliseconds / 30; if (ms > 20) Console.WriteLine($"  effet lent : {m.Nom}, {ms:F0} ms par image"); }
        foreach (var hd in new[] { false, true }) { p.S.Hd = hd; p.S.Fx = [Boum(2)]; var f = Path.Combine(Path.GetTempPath(), $"zapcut-vitesse-{Guid.NewGuid():N}.mp4"); w.Restart(); try { Export.Projet(f, p, enc); Console.WriteLine($"  export {(hd ? 1080 : 720)}p avec {enc} : {d / w.Elapsed.TotalSeconds:F1} fois le temps réel"); } finally { File.Delete(f); } }
    }
}
