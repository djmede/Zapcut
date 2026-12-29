using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Zapcut;

/// Le montage en cours et tout ce qu'on peut lui faire, sans rien d'affiché. Les boutons, les phrases et l'IA passent tous par ici.
/// Mêmes règles que « actions communes » de app/index.html, comparées par tests/actions.mjs.
public sealed partial class Edition
{
    public Projet P = new(); public Montage S => P.S; public double T; public (string k, double id)? Sel; readonly List<string> passe = [], futur = []; (string k, string o, Source? s)? copie;
    public bool PeutAnnuler => passe.Count > 0; public bool PeutRefaire => futur.Count > 0; public double Duree => S.Duree;
    /// La personne a choisi le format : le premier fichier ne le change plus.
    public bool FormatChoisi;

    static string Texte(object o) => JsonSerializer.Serialize(o, o.GetType(), Json.Options);
    /// Une copie complète, avec son propre numéro.
    static O Copie<O>(O o) where O : class { var n = (O)JsonSerializer.Deserialize(Texte(o), o.GetType(), Json.Options)!; if (n is Posable p) p.Id = Id(); else if (n is Fx f) f.Id = Id(); return n; }
    static double Id() => new Titre().Id;
    public static double Graine() => Random.Shared.Next(1, 1_000_000_000);

    /* Annuler, rétablir : 80 pas en arrière. */
    public void Garder() => Garder(Texte(S)); void Garder(string avant) { passe.Add(avant); if (passe.Count > 80) passe.RemoveAt(0); futur.Clear(); }
    public bool Annuler() => Sauter(passe, futur); public bool Retablir() => Sauter(futur, passe);
    bool Sauter(List<string> a, List<string> b) { if (a.Count == 0) return false; b.Add(Texte(S)); P.S = JsonSerializer.Deserialize<Montage>(a[^1], Json.Options)!; a.RemoveAt(a.Count - 1); Sel = null; return true; }
    public void Ouvrir(Projet p) { P = p; passe.Clear(); futur.Clear(); Sel = null; T = 0; FormatChoisi = false; }
    /// Une modification annulable.
    public void Agir(Action f) { Garder(); f(); Caler(); }
    void Caler(double bord = .001) { double d = Duree; if (d <= 0) T = 0; T = Json.Borne(T, 0, Math.Max(0, d - bord)); }

    /* Un élément de la timeline, quel que soit son type : plan, incrustation, son, effet, texte. */
    public IList Liste(string k) => k switch { "clip" => S.Clips, "over" => S.Over, "aud" => S.Aud, "fx" => S.Fx, _ => S.Texts };
    public static double IdDe(object o) => o is Fx f ? f.Id : ((Posable)o).Id;
    public object? Choisi => Sel is { } s ? Liste(s.k).Cast<object>().FirstOrDefault(o => IdDe(o) == s.id) : null;
    public void Choisir(string k, object o) => Sel = (k, IdDe(o));
    public double Debut(object o) => o switch { Fx f => f.T, Titre x => x.T, Plan { T: { } t } => t, _ => S.Clips.TakeWhile(c => c != o).Sum(c => c.Duree) };
    public static double Long(object o) => o switch { Fx f => f.D, Titre x => x.D, _ => ((Plan)o).Duree };
    public static void Placer(object o, double t) { if (o is Fx f) f.T = t; else if (o is Titre x) x.T = t; else ((Plan)o).T = t; }
    public double Local(object o) => Json.Borne(T - Debut(o), 0, Long(o));
    /// Change la position ou l'aspect : sur l'image clé du moment s'il y a une animation, sinon partout.
    public void Bouger(Posable o, double? x = null, double? y = null, double? z = null, double? r = null, double? op = null)
    {
        if (o.Kf.Count == 0) { o.X = x ?? o.X; o.Y = y ?? o.Y; o.Z = z ?? o.Z; o.R = r ?? o.R; o.Op = op ?? o.Op; return; }
        double p = Local(o); var q = o.Kf.Find(k => Math.Abs(k.P - p) < .05); if (q == null) { q = Image(o.Tr(p), p); o.Kf.Add(q); o.Kf = [.. o.Kf.OrderBy(k => k.P)]; }
        q.X = x ?? q.X; q.Y = y ?? q.Y; q.Z = z ?? q.Z; q.R = r ?? q.R; q.O = op ?? q.O;
    }
    public static Cle Image(Cle c, double p) => new() { P = p, X = c.X, Y = c.Y, Z = c.Z, R = c.R, O = c.O };

    /* Couper, copier, effacer. */
    static void CouperKf(Posable o, Posable n, double x) { if (o.Kf.Count == 0) return; var m = o.Tr(x); var k = o.Kf; n.Kf = [Image(m, 0), .. k.Where(q => q.P > x + .01).Select(q => Image(q, q.P - x))]; o.Kf = [.. k.Where(q => q.P < x - .01), Image(m, x)]; }
    bool Couper(double t)
    {
        if (S.A(t) is not { } a) return false; var c = a.c; double x = t - a.s, m = c.In + x * c.Speed; if (x < .06 || x > c.Duree - .06) return false;
        var n = Copie(c); n.In = m; n.Fi = 0; CouperKf(c, n, x); c.Out = m; c.Fo = 0; S.Clips.Insert(S.Clips.IndexOf(c) + 1, n); return true;
    }
    /// Coupe l'élément choisi sous le curseur, sinon le plan de la piste principale.
    public bool CouperIci()
    {
        return Choisi is { } o && Sel!.Value.k != "clip" && CouperObjet(Sel!.Value.k, o) || Couper(T);
    }
    bool CouperObjet(string k, object o)
    {
        if (o is not Titre { Mots: not null })
        {
            double x = T - Debut(o), L = Long(o); if (x > .06 && x < L - .06)
            {
                var n = Copie(o); Placer(n, T); if (o is Posable a) CouperKf(a, (Posable)n, x);
                switch (o) { case Fx f: ((Fx)n).D = L - x; f.D = x; break; case Titre q: ((Titre)n).D = L - x; q.D = x; break; case Plan c: ((Plan)n).In = c.In + x * c.Speed; ((Plan)n).Fi = 0; c.Out = c.In + x * c.Speed; c.Fo = 0; break; }
                Liste(k).Add(n); return true;
            }
        }
        return false;
    }
    List<Plan> Plage(double a, double b) { Couper(a); Couper(b); double s = 0; return [.. S.Clips.Where(c => { double m = s + c.Duree / 2; s += c.Duree; return m > a && m < b; })]; }
    public void Supprimer() { if (Choisi is { } o) Agir(() => { Liste(Sel!.Value.k).Remove(o); Sel = null; }); }
    public bool Copier() { if (Choisi is not { } o) return false; copie = (Sel!.Value.k, Texte(o), o is Plan p ? P.Src.GetValueOrDefault(p.Src) : null); return true; }
    public void Coller()
    {
        if (copie is not { } c) return; var n = JsonSerializer.Deserialize(c.o, c.k switch { "fx" => typeof(Fx), "text" => typeof(Titre), _ => typeof(Plan) }, Json.Options)!; if (n is Fx f) f.Id = Id(); else ((Posable)n).Id = Id(); if (n is Plan p) { if (c.s is not { } s) return; p.Src = P.Src.FirstOrDefault(x => x.Value == s).Key ?? NouvelleSource(s); } /* « s1 » est une autre vidéo dans un autre projet */
        Agir(() => { if (c.k == "clip") S.Clips.Insert(S.A(T) is { } a ? S.Clips.IndexOf(a.c) + 1 : S.Clips.Count, (Plan)n); else { Placer(n, T); Liste(c.k).Add(n); } Choisir(c.k, n); });
    }
    public void Dupliquer() { if (Choisi is not { } o) return; var k = Sel!.Value.k; Agir(() => { var n = Copie(o); if (k == "clip") S.Clips.Insert(S.Clips.IndexOf((Plan)o) + 1, (Plan)n); else { Placer(n, Debut(o) + Long(o)); Liste(k).Add(n); } Choisir(k, n); }); }
    /// Le bouton « Copier » d'un panneau : la copie se place juste après, et le curseur dessus.
    public void CopierApres() { var o = Choisi!; var k = Sel!.Value.k; Agir(() => { var n = Copie(o); Placer(n, o is Plan ? Debut(o) + Long(o) : Json.Borne(Debut(o) + Long(o) + .1, 0, Math.Max(0, Duree - .2))); Liste(k).Add(n); Choisir(k, n); T = Debut(n) + Math.Min(Long(n) * .4, .5); }); }
    /// Rogne le début ou la fin jusqu'au curseur. Faux si le curseur n'est pas dans l'élément.
    public bool Rogner(bool fin)
    {
        if ((Choisi ?? S.A(T)?.c) is not { } o) return true; double s = Debut(o), x = T - s, L = Long(o); if (x < .06 || x > L - .06) return false;
        Agir(() =>
        {
            if (fin) { if (o is Fx f) f.D = x; else if (o is Titre q) q.D = x; else if (o is Plan c) c.Out = c.In + x * c.Speed; return; }
            if (o is Fx g) g.D = L - x; else if (o is Titre r) r.D = L - x; else if (o is Plan d) d.In += x * d.Speed; if (o is Plan { T: null }) T = s; else Placer(o, T);
        }); return true;
    }
    public void Echanger(Plan o, int d) { int i = S.Clips.IndexOf(o); if (i < 0 || i + d < 0 || i + d >= S.Clips.Count) return; Agir(() => { S.Clips.RemoveAt(i); S.Clips.Insert(i + d, o); }); }

    /* Tirer un élément sur la timeline du mode Pro. */
    public bool Aimant = true;
    /// M : « m » déplace, « l » et « r » rognent le début et la fin. Avant : l'élément tel qu'il était au départ.
    public sealed record Geste(char M, string K, object O, object Avant, double S0) { public bool Commence; }
    public Geste Saisir(char m) { var o = Choisi!; return new(m, Sel!.Value.k, o, Copie(o), Debut(o)); }
    /// L'instant voisin où s'aligner, à moins de 8 pixels : le curseur, une coupe, le bord d'un autre élément.
    public double Accrocher(double v, object? sauf, double zoom)
    {
        if (!Aimant) return v; double m = 8 / zoom, b = v, s = 0; void Voir(double x) { if (Math.Abs(x - v) < m) { m = Math.Abs(x - v); b = x; } } Voir(0); Voir(T); foreach (var r in Reperes) Voir(r); foreach (var c in S.Clips) Voir(s += c.Duree);
        foreach (var k in new[] { "over", "aud", "fx", "text" }) foreach (var o in Liste(k)) if (o != sauf) { Voir(Debut(o)); Voir(Debut(o) + Long(o)); } return b;
    }
    /// dx : le chemin fait depuis le départ, en secondes. piste : celle qui est sous la souris.
    public void Tirer(Geste g, double dx, string? piste, double zoom)
    {
        if (!g.Commence) { Garder(); g.Commence = true; } var (o, a) = (g.O, g.Avant); bool clip = g.K == "clip"; double L = Long(a), v = a is Plan p0 ? p0.Speed : 1; var src = o is Plan q0 ? P.Src[q0.Src] : null; void D(double d) { if (o is Fx f) f.D = d; else if (o is Titre t) t.D = d; }
        if (g.M == 'm')
        {
            if (clip) return; double t = g.S0 + dx, x = Accrocher(t, o, zoom); t = x != t ? x : Accrocher(t + L, o, zoom) - L; Placer(o, Math.Max(0, o is Plan ? t : Math.Min(t, Math.Max(0, Duree - .1))));
            if (g.K == "over" && piste is "V2" or "V3") ((Plan)o).N = piste == "V3" ? 2 : 1; if (g.K == "aud" && piste is "A1" or "A2") ((Plan)o).N = piste == "A2" ? 2 : 1;
        }
        else if (g.M == 'r') { double n = Math.Max(.1, (clip ? g.S0 + L + dx : Accrocher(g.S0 + L + dx, o, zoom)) - g.S0); if (o is Plan c) { double de = ((Plan)a).In; c.Out = Json.Borne(de + n * v, de + .1 * v, src!.Genre == "image" ? 600 : src.Duree); } else D(n); }
        else
        {
            double q = Math.Min(clip ? dx : Accrocher(g.S0 + dx, o, zoom) - g.S0, L - .1); if (!clip) q = Math.Max(q, -g.S0); if (o is Plan c) { var c0 = (Plan)a; if (src!.Genre == "image") c.Out = c0.Out - q * v; else { q = Math.Max(q, -c0.In / v); c.In = c0.In + q * v; } } else D(L - q); if (!clip) Placer(o, g.S0 + q);
        }
    }
    /// Fin du geste. t : l'endroit où un plan est lâché, il se range à la coupe la plus proche.
    public void Deposer(Geste g, double t)
    {
        if (g is { K: "clip", M: 'm' } && S.Clips.Remove((Plan)g.O)) S.Clips.Insert(Rang(t), (Plan)g.O); Caler();
    }

    public void Transitions(string? k)
    {
        S.Fx.RemoveAll(f => f.Tr != 0); if (string.IsNullOrEmpty(k)) return; double d = DureeTr(k), s = 0;
        foreach (var c in S.Clips.SkipLast(1)) { s += c.Duree; S.Fx.Add(UneTr(k, s, d)); }
    }
    /// Pose un média sur une piste. V1 l'insère à la coupe la plus proche.
    public void Poser(string k, string piste, double t)
    {
        var m = P.Src[k]; double L = m.Genre == "image" ? 3 : m.Duree;
        if (m.Genre == "audio") { var n = new Plan { Src = k, T = t, Out = L, N = piste == "A2" ? 2 : 1 }; S.Aud.Add(n); Choisir("aud", n); }
        else if (piste == "V1") { var n = new Plan { Src = k, Out = L }; S.Clips.Insert(Rang(t), n); Choisir("clip", n); T = Debut(n); }
        else { var n = new Plan { Src = k, T = t, Out = L, N = piste == "V3" ? 2 : 1, X = .74, Y = .28, Z = .42 }; S.Over.Add(n); Choisir("over", n); }
    }

    /// Range des fichiers dans le projet, à la suite. Le premier remplace l'exemple et choisit le format de l'image.
    public void Importer(IReadOnlyList<string> cles, bool pro = false)
    {
        if (cles.Count == 0) return; double L(string k) => P.Src[k] is { Genre: "image" } ? 3 : P.Src[k].Duree; var vus = cles.Where(k => P.Src[k].Genre != "audio").ToList(); bool neuf = S.Clips.All(c => c.Src == "demo"), vide = S.Clips.Count == 0 && S.Over.Count == 0;
        bool range = pro && !neuf; if (range && vus.Count == cles.Count) return; Garder(); /* en mode Pro, les vidéos suivantes attendent dans les médias */
        if (vus.Count > 0 && neuf) { S.Clips.Clear(); if (!vide) { S.Fx.Clear(); S.Texts.Clear(); S.Over.RemoveAll(o => o.Src == "demo"); } double r = P.Src[vus[0]].Forme; if (!FormatChoisi) S.Ratio = r > 1.2 ? "16:9" : r < .85 ? "9:16" : "1:1"; }
        double a = neuf ? 0 : S.Clips.Sum(c => c.Duree), t = vus.Count > 0 ? 0 : T; if (!range) foreach (var k in vus) S.Clips.Add(new() { Src = k, Out = L(k) }); foreach (var k in cles.Except(vus)) { S.Aud.Add(new() { Src = k, T = t, Out = L(k), N = 1 }); t += L(k); }
        Sel = null; if (vus.Count > 0 && !range) T = a; Caler();
    }
    public string NouvelleSource(Source s) { int i = 1; while (P.Src.ContainsKey("s" + i)) i++; P.Src["s" + i] = s; return "s" + i; }
    /// Met le son d'une vidéo sur sa propre piste.
    public void Detacher(Plan o, string cle) => Agir(() => { var n = new Plan { Src = cle, T = Debut(o), In = o.In, Out = Math.Min(o.Out, P.Src[cle].Duree), N = 1 }; S.Aud.Add(n); o.Vol = 0; Choisir("aud", n); });

    /// Enlève les blancs de la piste principale et décale le reste. « voix » donne les passages parlés de chaque vidéo, null si elle n'a pas pu être écoutée.
    public string Silences(IReadOnlyDictionary<string, List<(double a, double b)>?> voix)
    {
        var avant = Texte(S); var (n, tot) = Trous(voix); if (n == 0) { return voix.Values.All(v => v == null) ? "Je n'entends pas de voix dans cette vidéo" : "Aucun silence à couper"; } Garder(avant);
        return $"{n} silence{(n > 1 ? "s enlevés" : " enlevé")}, {Fr(tot)} s gagnées{(S.Texts.Any(x => x.Mots != null) ? ". Refais les sous-titres pour qu'ils restent calés" : "")}";
    }
    (int n, double tot) Trous(IReadOnlyDictionary<string, List<(double a, double b)>?> voix)
    {
        var trous = new List<(double s, double l)>(); var clips = new List<Plan>(); double s = 0;
        foreach (var c in S.Clips)
        {
            double L = c.Duree, de = c.In; var garde = voix.GetValueOrDefault(c.Src)?.Select(v => (a: Math.Max(v.a, c.In), b: Math.Min(v.b, c.Out))).Where(v => v.b - v.a > .12).ToList(); if (garde is not { Count: > 0 }) { clips.Add(c); s += L; continue; }
            foreach (var (a, b) in garde)
            {
                if (a > de + .01) trous.Add((s + (de - c.In) / c.Speed, (a - de) / c.Speed)); de = b; var n = Copie(c); n.In = a; n.Out = b; n.Fi = n.Fo = 0; double x0 = (a - c.In) / c.Speed, x1 = (b - c.In) / c.Speed;
                if (c.Kf.Count > 0) n.Kf = [Image(c.Tr(x0), 0), .. c.Kf.Where(k => k.P > x0 && k.P < x1).Select(k => Image(k, k.P - x0)), Image(c.Tr(x1), x1 - x0)]; clips.Add(n);
            }
            if (c.Out > de + .01) trous.Add((s + (de - c.In) / c.Speed, (c.Out - de) / c.Speed)); s += L;
        }
        double tot = trous.Sum(g => g.l); if (tot < .2) return (0, 0);
        double Mv(double t) => t - trous.Sum(g => Json.Borne(t - g.s, 0, g.l)); foreach (var k in new[] { "fx", "text", "over", "aud" }) foreach (var o in Liste(k)) Placer(o, Mv(Debut(o))); S.Clips = clips; T = Mv(T); Sel = null; Caler(); return (trous.Count, tot);
    }
    public static string Fr(double v) => v.ToString("F1", CultureInfo.InvariantCulture).Replace('.', ',');

    /* ---------- actions communes aux phrases et à l'IA ---------- */
    static JsonElement Acte(object o) => JsonSerializer.SerializeToElement(o, Json.Options);
    /// Exécute une liste d'actions. Elle peut venir d'une IA : chaque valeur est vérifiée et bornée.
    public (int n, double? premier) Appliquer(IEnumerable<JsonElement> l)
    {
        int n = 0; double? premier = null;
        foreach (var a in l.Where(a => a.ValueKind is JsonValueKind.Object or JsonValueKind.Array).Take(60))
        {
            double D = Duree, t = a.Champ("t").Num(T, 0, Math.Max(0, D - .1)); JsonElement C(string k) => a.Champ(k);
            switch (C("op").Texte())
            {
                case "montage":
                    var cl = new List<Plan>(); foreach (var c in C("clips").Liste().Take(80)) { if (c.Champ("src").Texte() is not { } k || !P.Src.TryGetValue(k, out var o) || o.Genre == "audio") continue; double i = c.Champ("in").Num(0, 0, o.Duree - .15); cl.Add(new() { Src = k, In = i, Out = c.Champ("out").Num(i + 2, i + .15, o.Duree), Speed = c.Champ("speed").Num(1, .25, 4), Vol = c.Champ("vol").Num(1, 0, 1) }); }
                    if (cl.Count > 0) { S.Clips = cl; S.Fx.Clear(); S.Texts.Clear(); S.Over.Clear(); double M = cl.Sum(c => c.Duree); S.Aud.RemoveAll(x => x.T >= M - .2); foreach (var x in S.Aud) x.Out = Math.Min(x.Out, x.In + M - x.T!.Value); T = 0; premier = 0; n++; } break;
                case "fx" when C("type").Texte() is { } type && Catalogue.Fx.TryGetValue(type, out var F):
                    var f = new Fx { Id = Id(), Seed = Graine(), Type = type, T = t, D = C("d").Num(F.Duree, .1, Math.Max(.2, D)), Power = C("power").Num(1, .2, 2) }; if (F.Place) { f.X = C("x").Num(.5, 0, 1); f.Y = C("y").Num(type == "zoom" ? .5 : .65, 0, 1); } S.Fx.Add(f); premier ??= t; n++; break;
                case "text" when C("text").Vrai():
                    var s = C("text").Texte() ?? C("text").GetRawText(); S.Texts.Add(new() { Text = s.Length > 140 ? s[..140] : s, T = t, D = C("d").Num(2, .3, D), Style = C("style").Parmi("impact", "doux", "machine", "secoue"), Y = C("y").Num(.5, .08, .92), Color = C("color").Coul("#ffffff"), Size = C("size").Num(1, .4, 2) }); premier ??= t; n++; break;
                case "speed": var v = Plage(t, Math.Min(D, t + C("d").Num(1, .2, D))); foreach (var x in v) x.Speed = C("speed").Num(.4, .25, 4); if (v.Count > 0) { premier ??= t; n++; } break;
                case "cut":
                    double de = C("from").Num(0, 0, D), fin = C("to").Num(D, 0, D); if (fin <= de + .05) break; var hors = Plage(de, fin); if (hors.Count == 0 || hors.Count >= S.Clips.Count) break; S.Clips.RemoveAll(hors.Contains);
                    foreach (var k in new[] { "fx", "text", "over", "aud" }) { var q = Liste(k); for (int i = q.Count - 1; i >= 0; i--) { double z = Debut(q[i]!); if (z >= fin) Placer(q[i]!, z - (fin - de)); else if (z >= de) q.RemoveAt(i); } } n++; break;
                case "transitions": Transitions(C("type").Parmi("", "fondu", "flash", "glitch", "zoom")); n++; break;
                case "split": if (Couper(t)) n++; break;
                case "look" when C("look").Parmi("", "aucun", "cinema", "chaud", "froid", "nb", "retro") is { Length: > 0 } k: S.Look = k; n++; break;
                case "music" when C("music").Parmi("", "aucune", "energie", "calme", "suspense", "perso") is { Length: > 0 } k && (k != "perso" || P.Perso != null): S.Music = k; n++; break;
                case "ratio" when C("ratio").Parmi("", "16:9", "9:16", "1:1") is { Length: > 0 } k: S.Ratio = k; n++; break;
                case "set" or "remove" or "move" or "add" or "project" or "silences" or "subtitles" when Precis(C("op").Texte(), a, t): n++; break;
                case "clear": var w = C("what").Texte(); if (w is "fx" or "all") S.Fx.Clear(); if (w is "texts" or "all") S.Texts.Clear(); if (w is "music" or "all") S.Music = "aucune"; if (w == "all") S.Look = "aucun"; n++; break;
            }
        }
        return (n, premier);
    }
    /// Exécute tout en un seul pas, pour revenir en arrière d'un coup, et raconte ce qui a été fait.
    public string Finir(IReadOnlyList<JsonElement> actes, string dit = "")
    {
        Garder(); var (n, premier) = Appliquer(actes); string note; if (n == 0) { passe.RemoveAt(passe.Count - 1); note = dit != "" ? dit : "Je n'ai pas compris. Essaie par exemple : explosion à 3 s."; }
        else { note = (actes.Any(a => a.Champ("op").Texte() == "montage") ? $"Montage prêt : {S.Clips.Count} plans, {Fr(Duree)} s. " : $"{n} modification{(n > 1 ? "s" : "")}. ") + dit; if (premier is { } p) T = Math.Max(0, p - .5); } Sel = null; Caler(.01); return note;
    }

    /* ---------- phrases sans IA ---------- */
    public static string Plat(string s) { var b = new StringBuilder(); foreach (var c in s.ToLowerInvariant().Replace("œ", "oe").Replace("æ", "ae").Normalize(NormalizationForm.FormD)) if (c is < '\u0300' or > '\u036f') b.Append(c == '’' ? '\'' : c); return b.ToString(); }
    static readonly (string k, string r)[] Mots = [("explosion", "explo|boum|bombe"), ("eclair", "eclair|foudre|orage"), ("choc", "onde|choc|impact"), ("zoom", "zoom|rapproch"), ("secousse", "secou|trembl|shake"), ("flash", "flash"), ("glitch", "glitch|bug|pirat"), ("vitesse", "lignes|manga|effet (de )?vitesse"), ("etincelles", "etincel"), ("confettis", "confetti|fete"), ("neige", "neige"), ("fumee", "fumee|brouillard|brume"), ("vhs", "vhs|cassette"), ("fondu", "fondu")];
    [GeneratedRegex("[«\"“]\\s*([^»\"”]+?)\\s*[»\"”]")] private static partial Regex Guillemets();
    [GeneratedRegex(@"\n|;|,(?![0-9])|\.(?![0-9])| puis | ensuite | et ")] private static partial Regex Bouts();
    static double Nb(string s) => double.Parse(s.Replace(',', '.'), CultureInfo.InvariantCulture);
    const string N = "([0-9]+(?:[.,][0-9]+)?)";
    sealed class Bout { public string P = ""; public double? T, D; }
    public List<JsonElement> Comprendre(string brut)
    {
        var q = new List<string>(); var s = Guillemets().Replace(brut, m => { q.Add(m.Groups[1].Value); return $" @{q.Count - 1}@ "; }); double D = Duree; var A = new List<JsonElement>(); bool Est(string p, string r) => Regex.IsMatch(p, r);
        var P0 = Bouts().Split(Plat(s)).Select(p => p.Trim()).Where(p => p != "").Select(p =>
        {
            var o = new Bout { P = p }; Match m; if ((m = Regex.Match(p, @"(?:pendant|durant|sur)\s+" + N + @"\s*s")).Success) { o.D = Nb(m.Groups[1].Value); p = p.Remove(m.Index, m.Length); }
            if ((m = Regex.Match(p, @"(?:de|entre)\s+" + N + @"\s*(?:s\w*)?\s*(?:a|et|jusqu'a)\s+" + N)).Success) { o.T = Nb(m.Groups[1].Value); o.D = Nb(m.Groups[2].Value) - o.T; } else if ((m = Regex.Match(p, "([0-9]+):([0-9][0-9])")).Success) o.T = Nb(m.Groups[1].Value) * 60 + Nb(m.Groups[2].Value);
            else if ((m = Regex.Match(p, N + @"\s*s(?:ec|\b)")).Success) o.T = Nb(m.Groups[1].Value); else if (Est(p, "debut")) o.T = 0; else if (Est(p, @"\bfin\b")) o.T = Math.Max(0, D - 2); else if (Est(p, "partout|toute? la video|tout le long")) { o.T = 0; o.D = D; } return o;
        }).ToList();
        for (int i = 0; i < P0.Count; i++)
        {
            var o = P0[i]; var p = o.P; double t = o.T ?? P0.Skip(i + 1).FirstOrDefault(x => x.T != null)?.T ?? P0.Take(i).LastOrDefault(x => x.T != null)?.T ?? T; double? d = o.D, pw = Est(p, "enorme|gros|geant|enormement|spectacul|violent|fort") ? 1.5 : Est(p, "petit|leger|doucement") ? .6 : null; Match m; void Aj(object x) => A.Add(Acte(x));
            bool dure = d is not (null or 0); if (Est(p, "enlev|supprim|retir|sans ")) { if (Est(p, "effet")) Aj(new { op = "clear", what = "fx" }); else if (Est(p, "texte|titre")) Aj(new { op = "clear", what = "texts" }); else if (Est(p, @"musique|son\b")) Aj(new { op = "clear", what = "music" }); else if (o.T != null && dure) Aj(new { op = "cut", from = t, to = t + d }); continue; }
            if ((m = Regex.Match(p, "@([0-9]+)@")).Success && int.TryParse(m.Groups[1].Value, out int z)) Aj(new { op = "text", text = z < q.Count ? q[z] : null, t, d, y = Est(p, "haut") ? .18 : Est(p, "bas") ? .82 : .5 });
            if (Est(p, "ralenti|slow")) Aj(new { op = "speed", t, d, speed = .4 }); if (Est(p, "acceler")) Aj(new { op = "speed", t, d, speed = 2 });
            if (!Est(p, "transition")) { foreach (var (type, r) in Mots) if (Est(p, r)) Aj(new { op = "fx", type, t, d, power = pw }); foreach (var type in Catalogue.Libs.SelectMany(l => l.Cles)) if (Plat(Catalogue.Fx[type].Nom) is { Length: > 3 } w && p.Contains(w, StringComparison.Ordinal)) Aj(new { op = "fx", type, t, d, power = pw }); }
            else Aj(new { op = "transitions", type = Est(p, "flash") ? "flash" : Est(p, "glitch") ? "glitch" : Est(p, "zoom") ? "zoom" : "fondu" });
            if (Est(p, "coupe")) { if (o.T != null && dure) Aj(new { op = "cut", from = t, to = t + d }); else if (Est(p, "debut") && (m = Regex.Match(p, N + @"\s*(?:premier|s)")).Success) Aj(new { op = "cut", from = 0, to = Nb(m.Groups[1].Value) }); else Aj(new { op = "split", t }); }
            var look = Est(Plat(brut), "noir et blanc") && Est(p, "noir") ? "nb" : Est(p, "cinema") ? "cinema" : Est(p, "retro|ancien|vieux film") ? "retro" : Est(p, "chaud") ? "chaud" : Est(p, "froid") ? "froid" : null; if (look != null) Aj(new { op = "look", look });
            var music = Est(p, "calme|douce") && Est(p, "musi") ? "calme" : Est(p, "suspense|angoiss|stress") ? "suspense" : Est(p, "musi") ? "energie" : null; if (music != null) Aj(new { op = "music", music });
            var ratio = Est(p, "tiktok|vertical|short|reel") ? "9:16" : Est(p, "horizontal|youtube") ? "16:9" : Est(p, "carre") ? "1:1" : null; if (ratio != null) Aj(new { op = "ratio", ratio });
        }
        return A;
    }

    /* ---------- montage automatique ---------- */
    public List<string> Utilises => [.. S.Clips.Select(c => c.Src).Distinct()];
    /// Une demande sans IA : ses actions, ou un montage complet de la durée voulue. « vus » : l'agitation de chaque source, instant par instant.
    public static bool Complet(string q) => q == "" || Regex.IsMatch(Plat(q), "montage|de a a z|automatique|tout seul|spectaculaire");
    public List<JsonElement> SansIA(string q, IReadOnlyDictionary<string, List<(double t, double v)>> vus)
    { if (!Complet(q)) return Comprendre(q); var m = Regex.Match(Plat(q), @"([0-9]+)\s*(s|min)"); return [.. Auto(m.Success ? Nb(m.Groups[1].Value) * (m.Groups[2].Value == "min" ? 60 : 1) : 15, vus), .. Comprendre(q).Where(a => a.Champ("op").Texte() is "look" or "music" or "ratio")]; }
    /// Garde les passages qui bougent le plus, coupe sur le rythme, pose les effets.
    List<JsonElement> Auto(double cible, IReadOnlyDictionary<string, List<(double t, double v)>> vus)
    {
        var ks = Utilises; const double b = 60 / 126.0; cible = Math.Min(cible, Math.Max(3, ks.Sum(k => P.Src[k].Duree) * .9)); double L = Math.Min(b * 4, Math.Max(b * 2, cible / Math.Max(4, ks.Count))), sum = 0; var tous = new List<(string k, double de, double l, double v)>(); var pris = new List<(string k, double de, double l, double v)>();
        foreach (var k in ks)
        {
            var o = P.Src[k]; double l = Math.Min(L, o.Duree); if (o.Genre == "image") { tous.Add((k, 0, L, 15)); continue; }
            for (double i = 0; i + l <= o.Duree + .01; i += Math.Max(l / 2, o.Duree / 200)) { var p = vus[k].Where(q => q.t >= i && q.t < i + l).ToList(); if (p.Count == 0) p = [vus[k].MinBy(q => Math.Abs(q.t - i - l / 2))]; tous.Add((k, Math.Min(i, o.Duree - l), l, p.Sum(q => q.v) / p.Count)); }
        }
        tous = [.. tous.OrderByDescending(c => c.v)]; void Aj((string k, double de, double l, double v) c) { if (pris.Any(p => p.k == c.k && Math.Abs(p.de - c.de) < c.l - .02)) return; pris.Add(c); sum += c.l; }
        foreach (var k in ks) if (sum < cible && tous.FindIndex(q => q.k == k) is >= 0 and var i) Aj(tous[i]); foreach (var c in tous) if (sum + c.l <= cible + .2) Aj(c);
        var mieux = pris.MaxBy(c => c.v); pris = [.. pris.OrderBy(c => ks.IndexOf(c.k)).ThenBy(c => c.de)]; var clips = new List<object>(); var fx = new List<JsonElement>(); double t = 0; void Fx(string type, double t, double? d = null, double? power = null, double? y = null) => fx.Add(Acte(new { op = "fx", type, t, d, power, y }));
        for (int i = 0; i < pris.Count; i++)
        {
            var c = pris[i]; bool fort = c == mieux; double sp = fort && P.Src[c.k].Genre != "image" ? .5 : 1; if (i > 0) Fx(new[] { "flash", "secousse", "glitch", "flash" }[i % 4], t, i % 4 == 2 ? .35 : null, .8);
            if (fort) { Fx("zoom", t, c.l / sp, .7); Fx("choc", t + c.l / sp * .5, y: .6); } else if (i % 3 == 1) Fx("zoom", t, c.l, .4); clips.Add(new { src = c.k, @in = c.de, @out = c.de + c.l, speed = sp }); t += c.l / sp;
        }
        Fx("fondu", t - .5, 1); return [Acte(new { op = "montage", clips }), Acte(new { op = "music", music = "energie" }), Acte(new { op = "look", look = "cinema" }), .. fx];
    }
}
