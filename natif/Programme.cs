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
        if (a is ["--essai-actions", var ra]) { Catalogue.Base(); Actions(ra); Automatique(ra); Lot(); return ko > 0 ? 1 : 0; }
        /* Les mêmes essais, par morceaux à lancer en même temps. */
        if (a is ["--essai-projets", var rp, var vp]) { Donnees(rp, vp); return ko > 0 ? 1 : 0; } if (a is ["--essai-images", var ri, var ou]) { Images(ri, ou == "carte"); return ko > 0 ? 1 : 0; } if (a is ["--essai-export", var ve, var vx]) { Catalogue.Base(); Exporter(ve, vx); return ko > 0 ? 1 : 0; }
        if (a is ["--essai-mots", var rm]) { Catalogue.Base(); EssaiIa.Mots(rm, Ok, Diff); return ko > 0 ? 1 : 0; } if (a is ["--essai-ia"]) { SansFenetre(); return ko > 0 ? 1 : 0; }
        if (a is ["--essai-maj"]) { SansFenetre(true); return ko > 0 ? 1 : 0; } if (a is ["--essai-voix", var vw, var vm]) { Fenetre.Dossier = Path.Combine(Path.GetTempPath(), $"zapcut-ia-{Guid.NewGuid():N}"); try { Task.Run(() => EssaiIa.VraieVoix(vw, vm, Ok)).GetAwaiter().GetResult(); } finally { Directory.Delete(Fenetre.Dossier, true); } return ko > 0 ? 1 : 0; }
        if (a is [var vi] && vi.StartsWith("--vitrine=")) { Catalogue.Base(); Vitrine.Faire(vi[10..]); return 0; }
        if (a is ["--long", var vl]) { Long(vl); return 0; }
        if (a is ["--essai", var refs, var video, var voix]) { Donnees(refs, video); Catalogue.Base(); Actions(refs); EssaiIa.Mots(refs, Ok, Diff); Sons(refs); foreach (var carte in new[] { false, true }) Images(refs, carte); Catalogue.Base(); Exporter(video, voix); SansFenetre(); Console.WriteLine(ko > 0 ? $"{ko} problème(s)" : $"Tout est bon ({ok} vérifications)"); return ko > 0 ? 1 : 0; }
        Catalogue.Base(); if (a is ["--vitesse", var v2]) { Vitesse(v2); return 0; }
        bool cpu = a.Contains("--processeur"); int couches = 1, mesure = 0; string? essai = null;
        foreach (var x in a) { if (x.StartsWith("--couches=")) couches = int.Parse(x[10..]); if (x.StartsWith("--mesure=")) mesure = int.Parse(x[9..]); if (x.StartsWith("--essai-fenetre=")) essai = x[16..]; }
        bool ferme = false; var app = new Application(); app.Resources = Ui.Style; if (essai != null || a.Contains("--smoke-test")) Fenetre.Dossier = Path.Combine(Path.GetTempPath(), $"zapcut-fenetre-{Guid.NewGuid():N}"); var fen = new Fenetre(a.FirstOrDefault(x => !x.StartsWith("--")), couches, mesure, cpu); if (essai != null) fen.Loaded += async (_, _) => { try { await EssaiFenetre.Lancer(fen, essai, a.FirstOrDefault(x => x.StartsWith("--partie="))?[9..] ?? "", Ok); } catch (Exception e) { Ok("essai de la fenêtre", false, e.ToString()); } ferme = fen.Ecoute; fen.Close(); };
        /* Pour l'installateur : démarre vraiment ? et la mise à jour, servie par ce PC seulement. */
        bool fumee = a.Contains("--smoke-test"); int? port = a.FirstOrDefault(x => x.StartsWith("--update-test=")) is { } pt && ushort.TryParse(pt[14..], out var pn) ? pn : null; if (port != null) MiseAJour.Base = $"http://127.0.0.1:{port}/";
        if (fumee) fen.Loaded += async (_, _) => { await Task.Delay(2500); bool exemple = Projet.Exemple.Genre == "video", bon = exemple && fen.apercu.Images > 0 && Catalogue.Fx.Count >= 38 && SousTitreur.Present && File.Exists(Path.Combine(Ff.Dossier, "ffmpeg.exe")); Console.WriteLine($"{MiseAJour.Actuelle} images {fen.apercu.Images} effets {Catalogue.Fx.Count} moteur {SousTitreur.Present} exemple {exemple} dessin {(fen.apercu.SurCarte ? "carte" : "processeur")}"); Environment.ExitCode = bon ? 0 : 1; fen.Close(); }; else if (essai == null && mesure == 0) fen.Loaded += (_, _) => fen.SurveillerMaj(port != null);
        int code = app.Run(fen); SousTitreur.Oublier(); if (a.Contains("--partie=sous")) Ok("fermer pendant une écoute : le son est effacé", ferme && Directory.GetDirectories(Path.GetTempPath(), "zapcut-voix-*").Length == 0); if (fumee && Directory.Exists(Fenetre.Dossier)) Directory.Delete(Fenetre.Dossier, true); if (essai == null) return Environment.ExitCode != 0 ? Environment.ExitCode : code; if (Directory.Exists(Fenetre.Dossier)) Directory.Delete(Fenetre.Dossier, true); Console.WriteLine(ko > 0 ? $"{ko} problème(s)" : $"Tout est bon ({ok} vérifications)"); return ko > 0 ? 1 : 0;
    }
    static void SansFenetre(bool maj = false) { Catalogue.Base(); Fenetre.Dossier = Path.Combine(Path.GetTempPath(), $"zapcut-ia-{Guid.NewGuid():N}"); Directory.CreateDirectory(Fenetre.Dossier); try { Task.Run(async () => { if (!maj) await EssaiIa.Lancer(Ok); await EssaiIa.Maj(Ok); }).GetAwaiter().GetResult(); } finally { Directory.Delete(Fenetre.Dossier, true); } }
    static SKImageInfo Info(int w, int h) => new(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
    public static Fx Boum(double t) => new() { Type = "explosion", T = t, D = 1.9, Seed = 12345 };
    /// Un projet d'un seul plan, comme à l'import.
    public static Projet Simple(string f)
    {
        var s = Medias.Examiner(f) ?? throw new IOException("Impossible de lire ce fichier. Essaie en MP4 (H.264)."); if (s.Genre == "audio") throw new IOException("Ouvre d'abord une vidéo ou une photo.");
        var p = new Projet(); p.Src["s1"] = s; p.S.Clips.Add(new() { Src = "s1", Out = s.Genre == "image" ? 3 : s.Duree, Fit = "" }); double r = s.Forme; p.S.Ratio = r > 1.2 ? "16:9" : r < .85 ? "9:16" : "1:1"; return p;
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

    /// Plusieurs éléments choisis, puis supprimés d'un coup.
    static void Lot()
    {
        var e = new Edition { P = new() }; for (int i = 0; i < 4; i++) e.S.Clips.Add(new() { Src = "demo", In = i, Out = i + 1 }); foreach (var t in new[] { .2, 1.2, 3.2 }) e.S.Fx.Add(new() { Id = Edition.Graine(), Type = "flash", T = t, D = .3 }); e.S.Texts.Add(new() { Text = "Fin", T = 3.5, D = .4 }); string Js() => JsonSerializer.Serialize(e.S, Json.Options); string av = Js(); var c = e.S.Clips.ToList(); var f = e.S.Fx.ToList();
        e.Choisir("clip", c[1]); e.Cocher("clip", c[2]); e.Cocher("fx", f[1]); e.Cocher("fx", f[0]); e.Cocher("fx", f[0]); bool trois = e.Lot.Count == 3 && !e.EstChoisi("fx", f[0]) && !e.Copier(); e.Refermer(); Ok("plusieurs éléments supprimés, trous refermés, le reste calé", trois && e.S.Clips.SequenceEqual([c[0], c[3]]) && e.S.Fx.SequenceEqual([f[0], f[2]]) && Math.Abs(f[2].T - 1.2) < 1e-6 && Math.Abs(e.S.Texts[0].T - 1.5) < 1e-6 && e.Sel == null && e.Lot.Count == 0); e.Annuler(); Ok("revenus d'un seul coup", Js() == av);
        e.ToutChoisir(); bool tout = e.Lot.Count == 8; e.Choisir("fx", e.S.Fx[0]); bool seul = e.Lot.Count == 0; e.Cocher("fx", e.S.Fx[1]); e.Supprimer(); Ok("tout choisir, revenir à un seul, supprimer sans rien décaler", tout && seul && e.S.Fx.Count == 1 && Math.Abs(e.S.Fx[0].T - 3.2) < 1e-9 && e.S.Clips.Count == 4);
    }

    /// Le montage automatique garde ce que la personne a fait et n'ajoute que ce qui se justifie.
    static void Automatique(string refs)
    {
        var sons = new List<(string n, bool voix, string f)> { ("voix.mp4", true, "../tests/voix.mp4"), ("jfk", true, "../tests/jfk.wav"), ("son haché", false, Path.Combine(refs, "s1.wav")), ("ton", false, Path.Combine(refs, "ton.wav")), ("bande-annonce", false, "../docs/bande-annonce.mp4") }; var tmp = new List<string>();
        foreach (var k in new[] { "energie", "calme", "suspense" }) { var q = new Projet(); q.S.Music = k; q.S.Clips.Add(new() { Src = "demo", Out = 8, Speed = .4 }); var w = Path.Combine(Path.GetTempPath(), $"zapcut-essai-{Guid.NewGuid():N}.wav"); tmp.Add(w); var x = Mixer(q); using (var o = new BinaryWriter(File.Create(w))) { o.Write("RIFF"u8); o.Write(36 + x.Length * 4); o.Write("WAVEfmt "u8); o.Write(16); o.Write((short)3); o.Write((short)2); o.Write(48000); o.Write(384000); o.Write((short)8); o.Write((short)32); o.Write("data"u8); o.Write(x.Length * 4); foreach (var y in x) o.Write(y); } sons.Add((k, false, w)); }
        try { var lus = sons.Select(x => (x, r: Ecoute.Son(x.f))).ToList(); Ok("reconnaît une voix, pas une musique", lus.All(x => x.r.parle == x.x.voix), string.Join(", ", lus.Select(x => $"{x.x.n} {x.r.creux:F2}/{x.r.rythme:F2}"))); } finally { foreach (var w in tmp) File.Delete(w); }
        List<(double, double)> Calme(double d, params double[] forts) => [.. Enumerable.Range(0, (int)(d * 2)).Select(i => (i / 2.0 + .25, forts.Any(f => Math.Abs(f - i / 2.0) < 1) ? 40.0 : 3.0))];
        Edition Neuf(params Plan[] c) { var e = new Edition { P = new() }; e.P.Src["p"] = new("video", 30, "p"); e.P.Src["v"] = new("video", 40, "v"); e.P.Src["w"] = new("video", 40, "w"); e.P.Src["m"] = new("audio", 120, "m"); e.S.Clips.AddRange(c); return e; } string Js(object o) => JsonSerializer.Serialize(o, Json.Options);
        var vus = new Dictionary<string, Analyse> { ["p"] = new(Calme(30), [(0, 5), (8, 14), (20, 30)], true, []), ["v"] = new(Calme(40, 10, 30), [(0, 40)], false, [30.2]), ["w"] = new(Calme(40, 20), [], false, []), ["m"] = new([], [(0, 120)], false, []) };
        var e = Neuf(new Plan { Src = "p", Out = 30 }); e.S.Texts.Add(new() { Text = "Moi", T = 6, D = 1 }); e.S.Fx.Add(new() { Type = "neige", T = 21, D = 2 }); string av = Js(e.S); var d1 = e.MontageAuto("", vus); var fx = e.S.Fx.First(f => f.Type == "neige"); var tx = e.S.Texts.Single();
        Ok("quelqu'un parle : silences enlevés, texte et effet restent sur la même image", Math.Abs(e.S.Clips.Sum(c => c.Duree) - 22) < .01 && Math.Abs(tx.T - 5) < .01 && Source(e, tx.T) is > 5.9 and < 6.1 && Source(e, fx.T) is > 20.9 and < 21.1 && e.S.Duck && e.S.Fx.All(f => f.Type is "neige" or "fondu"), d1); e.Annuler(); Ok("montage automatique annulé d'un coup", Js(e.S) == av);
        e = Neuf(new Plan { Src = "v", In = 5, Out = 12 }, new Plan { Src = "v", In = 0, Out = 3, Speed = 2 }, new Plan { Src = "w", In = 2, Out = 9 }); e.S.Look = "froid"; e.S.Music = "suspense"; string cl = Js(e.S.Clips); var d2 = e.MontageAuto("", vus); Ok("plans coupés et rangés à la main, couleurs et musique : rien n'est touché", Js(e.S.Clips) == cl && e.S.Look == "froid" && e.S.Music == "suspense", d2);
        e = Neuf(new Plan { Src = "v", Out = 40 }, new Plan { Src = "w", Out = 40 }); e.S.Music = "energie"; e.S.Aud.Add(new() { Src = "m", T = 0, Out = 120, N = 1 }); var d3 = e.MontageAuto("montage de 15 s", vus); double fin = e.S.Clips.Sum(c => c.Duree); bool Garde(string k, double t) => e.S.Clips.Any(c => c.Src == k && c.In <= t && c.Out >= t);
        Ok("garde les passages qui bougent, dans l'ordre, à la durée demandée", Math.Abs(fin - 15) < 2 && Garde("v", 10) && Garde("v", 30) && Garde("w", 20) && e.S.Clips.Select(c => c.Src).SequenceEqual(e.S.Clips.Select(c => c.Src).Order()), d3); Ok("ma musique reste la seule et finit avec la vidéo", e.S.Music == "aucune" && e.S.Aud.Count == 1 && Math.Abs(e.S.Aud[0].Duree - fin) < .01 && e.S.Aud[0].Fo > 0 && Math.Abs(e.Duree - fin) < .01);
        Ok("effets rares, sur des moments forts", e.S.Fx.Count is > 1 and < 5 && e.S.Fx.Where(f => f.Type is "zoom" or "secousse").All(f => Source(e, f.T + Catalogue.Fx[f.Type].Vignette) is var s && new[] { 10, 20, 30.2 }.Any(x => Math.Abs(x - s) < 1.5)), string.Join(" ", e.S.Fx.Select(f => $"{f.Type} {f.T:F1}")));
        string une = Js(e.S); var d4 = e.MontageAuto("montage de 15 s", vus); Ok("recommencer n'ajoute rien", Js(e.S) == une, d4);
        e = Neuf(new Plan { Src = "p", Out = 30 }); e.S.Aud.Add(new() { Src = "m", T = 0, Out = 30, N = 1 }); vus["m"] = vus["m"] with { Parle = true }; e.MontageAuto("", vus); Ok("une voix off garde l'image calée dessous", Math.Abs(e.S.Clips.Sum(c => c.Duree) - 30) < .01 && e.S.Aud[0].Duree == 30);
        static double Source(Edition e, double t) { var (c, s) = e.S.A(t)!.Value; return c.In + (t - s) * c.Speed; }
    }

    /// Les mêmes suites d'actions que la version actuelle doivent donner le même montage.
    static void Actions(string refs)
    {
        using var d = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(refs, "actions.json"))); var r = d.RootElement; var faux = new List<string>(); int i = 0;
        static List<(double, double)> Paires(JsonElement l, string a, string b) => [.. l.Liste().Select(x => x.ValueKind == JsonValueKind.Array ? (x[0].GetDouble(), x[1].GetDouble()) : (x.Champ(a).GetDouble(), x.Champ(b).GetDouble()))];
        var voix = r.Champ("voix").EnumerateObject().ToDictionary(x => x.Name, x => (List<(double, double)>?)Paires(x.Value, "", "")); var vus = r.Champ("pts").EnumerateObject().ToDictionary(x => x.Name, x => Paires(x.Value, "t", "v"));
        Source? Src(string _, string k, bool s) => k switch { "s1" => new("video", 20, "s1"), "s2" => new("image", 15, "s2"), "s3" => new("audio", 10, "s3"), _ => null }; const string src = ",\"src\":{\"s1\":{},\"s2\":{},\"s3\":{}}}"; Projet Lire(string S) { using var j = JsonDocument.Parse("{\"S\":" + S + src); return Projet.Lire(j.RootElement, Src); }
        string Net(string S) { var p = Lire(S); foreach (var f in p.S.Fx) f.Seed = 1; return JsonSerializer.Serialize(p.S, Json.Options); }
        var va = Paires(r.Champ("vraies").Champ("voix"), "", ""); var vb = Ecoute.Voix("../tests/voix.mp4")!; Ok("passages parlés au même endroit que la version actuelle", va.Count == vb.Count && va.Zip(vb).All(x => Math.Abs(x.First.Item1 - x.Second.a) < .05 && Math.Abs(x.First.Item2 - x.Second.b) < .05), $"{vb.Count} pour {va.Count} : {string.Join(" ", vb.Select(x => $"{x.a:F2}-{x.b:F2}"))} / {string.Join(" ", va.Select(x => $"{x.Item1:F2}-{x.Item2:F2}"))}");
        var ma = Paires(r.Champ("vraies").Champ("pts"), "t", "v"); var mb = Ecoute.Mouvement(new("demo", 8)); Ok("mouvement mesuré comme la version actuelle", ma.Count == mb.Count && ma.Zip(mb).All(x => Math.Abs(x.First.Item2 - x.Second.v) < 1.5), $"pire écart {ma.Zip(mb).Max(x => Math.Abs(x.First.Item2 - x.Second.v)):F2}");
        foreach (var c in r.Champ("cas").Liste())
        {
            var e = new Edition { P = Lire(c.Champ("S").GetRawText()) }; string note = "", msg = ""; var fin = c.Champ("fin");
            foreach (var x in c.Champ("pas").Liste())
            {
                string f = x[0].GetString()!, a = x.GetArrayLength() > 1 ? x[1].ToString() : "";
                switch (f)
                {
                    case "T": e.T = Json.Borne(x[1].GetDouble(), 0, Math.Max(0, e.Duree - .001)); break; case "sel": var l = e.Liste(a); e.Sel = null; if (l.Count > 0) e.Choisir(a, l[x[2].GetInt32() % l.Count]!); break;
                    case "splitAny": e.Agir(() => e.CouperIci()); break; case "del": e.Supprimer(); break; case "copy": if (e.Copier()) msg = "Copié"; break; case "paste": e.Coller(); break; case "dup": e.Dupliquer(); break; case "trim": if (!e.Rogner(x[1].GetBoolean())) msg = "Place le curseur dans l'élément"; break;
                    case "transitions": e.Agir(() => e.Transitions(a)); break; case "apply": e.Agir(() => e.Appliquer(x[1].EnumerateArray())); break; case "place2": e.Agir(() => e.Poser(a, x[2].GetString()!, x[3].GetDouble())); break;
                    case "setTr": if (e.Choisi is Posable o && e.Sel!.Value.k != "aud") { double? V(string k) => x[1].Champ(k) is { ValueKind: JsonValueKind.Number } v ? v.GetDouble() : null; e.Agir(() => e.Bouger(o, V("x"), V("y"), V("z"), V("r"), V("o"))); } break;
                    case "drag": if (e.Choisi is { } od) { double z = x[4].GetDouble(), dx = x[2].GetDouble(), s0 = e.Debut(od); e.Aimant = x[5].GetBoolean(); var g = e.Saisir(a[0]); foreach (var q in new[] { .5, 1 }) e.Tirer(g, dx * q, x[3].Texte(), z); e.Deposer(g, Math.Max(0, s0 + .1 + dx)); } break;
                    case "silences": msg = e.S.Clips.Any(q => e.P.Src[q.Src].Genre == "video") ? e.Silences(voix.Where(v => e.Utilises.Contains(v.Key) && v.Key != "demo").ToDictionary()) : "Ajoute d'abord une vidéo où on parle"; break; case "undo": e.Annuler(); break; case "redo": e.Retablir(); break; case "phrase": note = e.Finir(e.Comprendre(a.Trim())); break;
                }
            }
            using var ja = JsonDocument.Parse(Net(fin.Champ("S").GetRawText())); using var jb = JsonDocument.Parse(Net(JsonSerializer.Serialize(e.S, Json.Options))); var ec = Diff(ja.RootElement, jb.RootElement, true) ?? (Math.Abs(e.T - fin.Champ("T").GetDouble()) > 1e-6 ? $"T : {fin.Champ("T")} / {e.T}" : e.Sel?.k != fin.Champ("sel").Texte() ? "choix différent" : note != fin.Champ("note").Texte() ? $"« {fin.Champ("note")} » / « {note} »" : msg != fin.Champ("msg").Texte() ? $"« {fin.Champ("msg")} » / « {msg} »" : null);
            if (ec != null) faux.Add($"[{i}] {(c.Champ("pas").Liste().FirstOrDefault(x => x[0].GetString() == "phrase") is { ValueKind: JsonValueKind.Array } h ? h[1] + " " : "")}{ec}"); i++;
        }
        Ok("actions, phrases, annulation : même montage que la version actuelle", faux.Count == 0, $"{i - faux.Count} sur {i} {string.Join("\n      ", faux.Take(12))}");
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
        /* La table de mixage : chaque réglage fait ce qu'il dit, et rien d'autre. */
        (double g, double d) Force(double vol, params (string k, double v)[] mix) { var p = new Projet(); p.Src["s1"] = new("video", 6, "ton", Path.Combine(refs, "ton.wav")); p.S.Clips.Add(new() { Src = "s1", Out = 4, Vol = vol }); p.S.Aud.Add(new() { Src = "s1", Out = 4, T = 0, Vol = vol }); p.S.Trk["A1m"] = 1; foreach (var (k, v) in mix) { p.S.Mix[k] = v; if (k == "A1s") p.S.Trk.Remove("A1m"); } var b = Mixer(p); double g = 0, d = 0; for (int i = b.Length / 2; i < b.Length * 3 / 4; i += 2) { g += b[i] * b[i]; d += b[i + 1] * b[i + 1]; } return (Math.Sqrt(g), Math.Sqrt(d)); }
        static double Db(double a, double b) => 20 * Math.Log10(a / b); var n0 = Force(.2); var gauche = Force(.2, ("V1p", -1)); Ok("mixage : côté gauche", gauche.d < 1e-6 && Math.Abs(Db(gauche.g, n0.g)) < .1, $"{gauche.g:F2} et {gauche.d:F2} pour {n0.g:F2}");
        double gr = Db(Force(.2, ("V1b", -12)).g, n0.g), ai = Db(Force(.2, ("V1a", 12)).g, n0.g); Ok("mixage : graves et aigus, sur un son de 300 Hz", gr is < -.5 and > -12 && Math.Abs(ai) < .5, $"{gr:F1} dB et {ai:F1} dB");
        double ecart0 = Db(Force(.5).g, Force(.02).g), ecart1 = Db(Force(.5, ("V1v", 1)).g, Force(.02, ("V1v", 1)).g); Ok("mixage : la voix claire rapproche le fort et le doux", ecart0 - ecart1 > 4, $"{ecart0:F1} dB d'écart, puis {ecart1:F1}");
        double seul = Force(.2, ("A1s", 1)).g, deux = Force(.2, ("V1", 1), ("A2s", 1)).g; Ok("mixage : une piste seule fait taire les autres", Math.Abs(Db(seul, n0.g)) < .1 && deux < 1e-6, $"{seul:F2} et {deux:F2}");
        using (var j = JsonDocument.Parse("""{"S":{"mix":{"V1p":9,"V1b":"x","V1z":3,"D":5,"Ga":3}},"src":{}}""")) { var m = Projet.Lire(j.RootElement, Src).S.Mix; Ok("mixage : réglages d'un fichier inconnu bornés", m.Count == 3 && m["V1p"] == 1 && m["V1b"] == 0 && m["D"] == .8, string.Join(' ', m)); }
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
