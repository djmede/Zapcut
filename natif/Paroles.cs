using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
namespace Zapcut;

/// Les sous-titres du montage : nettoyer, regrouper, corriger, couper. Mêmes règles que app/index.html, comparées par tests/mots.mjs.
public sealed partial class Edition
{
    public List<Titre> Subs => [.. S.Texts.Where(x => x.Mots != null).OrderBy(x => x.T)];
    [GeneratedRegex(@"^[\[(*♪]")] private static partial Regex Bruit(); [GeneratedRegex(@"^[?!:;.,…»%)\]]+\z")] private static partial Regex Ponctuation(); [GeneratedRegex("^[?!:;»%]")] private static partial Regex Espacee(); [GeneratedRegex(@"[.?!…]\z")] private static partial Regex FinPhrase(); [GeneratedRegex(@"^(sous-titr[a-z0-9_]+|merci d'avoir regardé|.*amara\.org)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)] private static partial Regex Invente(); [GeneratedRegex(" +")] private static partial Regex Espaces();
    /// Ponctuation recollée, mots inventés dans les silences retirés. son : 16 000 Hz.
    public static List<MotDit> Propres(IEnumerable<(double a, double b, string t)> l, float[] son)
    {
        const int w = 320; var e = new double[son.Length / w]; for (int i = 0; i < e.Length; i++) { double q = 0; for (int j = i * w; j < i * w + w; j += 2) q += son[j] * (double)son[j]; e[i] = Math.Sqrt(q / (w / 2)); } double p = e.Length > 0 ? e.Order().ElementAt((int)(e.Length * .9)) : 0, lim = Math.Max(.003, p * .08); var r = new List<MotDit>();
        foreach (var (a, b, t) in l)
        {
            var m = Json.Mot(t, "", 40); if (m == "" || Bruit().IsMatch(m) || !(b >= a)) continue; if (Ponctuation().IsMatch(m)) { if (r.Count > 0) r[^1] = r[^1] with { Mot = r[^1].Mot + (Espacee().IsMatch(m) ? "\u00a0" : "") + m }; continue; }
            double fort = 0; for (int i = Math.Max(0, (int)((a - .2) * 50)); i < Math.Min(e.Length, (b + .2) * 50); i++) fort = Math.Max(fort, e[i]); if (fort < lim) continue; double a2 = r.Count > 0 ? Math.Max(a, r[^1].Debut + .03) : a; r.Add(new(a2, Math.Max(b, a2 + .05), m));
        }
        return r.Count < 14 && Invente().IsMatch(string.Join(' ', r.Select(m => m.Mot))) ? [] : r;
    }
    static string Coupe(string s, int n) => s.Length > n ? s[..n] : s;
    /// Regroupe les mots en blocs courts, ou en phrases.
    public static List<Titre> Blocs(IReadOnlyList<MotDit> ms, bool phrases)
    {
        int N = phrases ? 12 : 4, C = phrases ? 58 : 22; var r = new List<List<MotDit>>(); var l = new List<MotDit>(); void Fin() { if (l.Count > 0) r.Add(l); l = []; }
        foreach (var m in ms) { if (l.Count > 0 && (l.Count >= N || l.Sum(x => x.Mot.Length + 1) + m.Mot.Length > C || m.Debut - l[^1].Fin > .7)) Fin(); l.Add(m); if (FinPhrase().IsMatch(m.Mot)) Fin(); } Fin();
        return [.. r.Select((g, i) => { double t = g[0].Debut, f = Math.Max(t + .2, Math.Min(i + 1 < r.Count ? r[i + 1][0].Debut : 1e9, g[^1].Fin + .35)); return new Titre { T = t, D = f - t, Text = Coupe(string.Join(' ', g.Select(m => m.Mot)), 140), Mots = [.. g.Select(m => new MotDit(m.Debut - t, m.Fin - t, m.Mot))] }; })];
    }
    /// Remplace tous les sous-titres. suite : les ajoute au pas précédent, pour que tout s'annule d'un coup.
    public void Sous(List<MotDit> ms, bool suite = false) { if (!suite) Garder(); S.Texts = [.. S.Texts.Where(x => x.Mots == null), .. Blocs(ms, S.Sub.Long)]; T = Subs[0].T + .1; Sel = null; Caler(.01); }
    public void Regrouper(bool phrases) { var ms = Subs.SelectMany(o => o.Mots!.Select(m => new MotDit(o.T + m.Debut, o.T + m.Fin, m.Mot))).ToList(); S.Sub.Long = phrases; S.Texts = [.. S.Texts.Where(x => x.Mots == null), .. Blocs(ms, phrases)]; }
    /// Un texte corrigé garde le rythme : mot pour mot si le compte est bon, sinon réparti selon la longueur.
    public static void Corriger(Titre o, string t)
    {
        var w = Espaces().Split(t.Trim()).Where(x => x != "").Take(40).Select(x => Coupe(x, 40)).ToList(); o.Text = t == "" ? " " : Coupe(t, 140); if (w.Count == 0) { o.Mots = []; return; } if (w.Count == o.Mots!.Count) { o.Mots = [.. o.Mots.Select((m, i) => m with { Mot = w[i] })]; return; }
        double f = Math.Max(.2, o.D - .1), n = w.Sum(x => x.Length + 1), p = 0; o.Mots = [.. w.Select(x => { double a = p; p += (x.Length + 1) / n * f; return new MotDit(a, p, x); })];
    }
    /// Coupe dans la vidéo le passage d'un sous-titre. Faux s'il ne resterait rien.
    public bool CouperMots(Titre o)
    {
        var l = Subs; int i = l.IndexOf(o); double de = o.T, fin = i + 1 < l.Count ? Math.Min(l[i + 1].T, o.T + o.D) : o.T + o.D; var avant = futur.ToList(); Garder(); if (Appliquer([Acte(new { op = "cut", from = de, to = fin })]).n == 0) { Annuler(); futur.Clear(); futur.AddRange(avant); return false; }
        S.Texts.RemoveAll(x => x.Id == o.Id); T = de; Sel = null; Caler(); return true;
    }
    public string Srt() { static string F(double t) { long m = (long)Math.Floor(t * 1000 + .5); return string.Create(CultureInfo.InvariantCulture, $"{m / 3600000:00}:{m / 60000 % 60:00}:{m / 1000 % 60:00},{m % 1000:000}"); } return string.Join("\r\n", Subs.Select((o, i) => $"{i + 1}\r\n{F(o.T)} --> {F(o.T + o.D)}\r\n{o.Text.Trim()}\r\n")); }
}
