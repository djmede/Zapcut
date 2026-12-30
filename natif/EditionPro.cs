using System.IO;
using System.Text.Json;
namespace Zapcut;

/// Les actions du clic droit et des menus : refermer un trou, couper toutes les pistes, arrêt sur image, repères, réglages copiés.
public sealed partial class Edition
{
    static readonly string[] Libres = ["over", "aud", "fx", "text"]; (string k, string o)? reglages; public bool PeutColler => copie != null;
    /// Une copie du montage, pour montrer un essai sans rien changer.
    public Edition Doubler() { var p = new Projet { S = JsonSerializer.Deserialize<Montage>(Texte(S), Json.Options)!, Perso = P.Perso }; foreach (var (k, s) in P.Src) p.Src[k] = s; return new() { P = p, T = T }; }
    /// L'instant de la coupe où un plan lâché ici se rangerait.
    public double Coupe(double t) => S.Clips.Take(Rang(t)).Sum(c => c.Duree);
    int Rang(double t) { int i = 0; double s = 0; foreach (var c in S.Clips) { if (t < s + c.Duree / 2) break; s += c.Duree; i++; } return i; }
    void Decaler(double de, double d, object? sauf = null) { foreach (var k in Libres) foreach (var o in Liste(k)) if (o != sauf && Debut(o) >= de - .001) Placer(o, Math.Max(0, Debut(o) + d)); }

    /// Supprime l'élément et avance la suite : tout le montage pour un plan de V1, sinon seulement sa piste.
    public void Refermer()
    {
        List<(string k, object o)> l = Lot.Count > 0 ? DuLot() : Choisi is { } c ? [(Sel!.Value.k, c)] : []; if (l.Count == 0) return;
        /* De la fin vers le début. S'il y a des plans, seuls leurs trous se referment, et le reste les suit : il reste calé sur l'image. */
        Agir(() => { bool plans = l.Any(x => x.k == "clip"); foreach (var (k, o) in l.OrderBy(x => x.k == "clip").ThenByDescending(x => Debut(x.o)).ToList()) if (plans && k != "clip") Liste(k).Remove(o); else Fermer(k, o); Sel = null; });
    }
    void Fermer(string k, object o)
    {
        double s = Debut(o), L = Long(o); Liste(k).Remove(o); if (k == "clip") Decaler(s + L, -L); else foreach (var x in Liste(k)) if ((x as Plan)?.N == (o as Plan)?.N && Debut(x!) >= s + L - .001) Placer(x!, Debut(x!) - L);
    }
    /// Coupe tout ce qui passe sous le curseur, sur toutes les pistes.
    public bool CouperTout()
    {
        bool ok = Couper(T); foreach (var k in Libres) foreach (var o in Liste(k).Cast<object>().ToList()) ok |= CouperObjet(k, o); return ok;
    }
    /// Une image fixe de 2 secondes au curseur. image : la photo tirée de la vidéo. La suite se décale d'autant.
    public bool Geler(string image)
    {
        if (S.A(T) is not { } a) return false; double x = T - a.s; var n = Copie(a.c); var m = a.c.Tr(x); n.Src = image; n.In = 0; n.Out = 2; n.Speed = 1; n.Fi = n.Fo = 0; n.Kf = []; (n.X, n.Y, n.Z, n.R, n.Op) = (m.X, m.Y, m.Z, m.R, m.O);
        Couper(T); int i = Rang(T); double t = S.Clips.Take(i).Sum(c => c.Duree); S.Clips.Insert(i, n); Decaler(t, 2); Choisir("clip", n); return true;
    }
    /// Change un média de piste : V1, V2, V3, A1 ou A2.
    public void Vers(string piste)
    {
        if (Choisi is not Plan o) return; var k = Sel!.Value.k; if (k == "aud" ? piste[0] != 'A' : piste[0] != 'V') return; int n = piste is "V3" or "A2" ? 2 : 1; if (k == "clip" && piste == "V1") return;
        Agir(() =>
        {
            if (k == "aud" || k == "over" && piste != "V1") { o.N = n; return; } double s = Debut(o); Liste(k).Remove(o);
            if (piste == "V1") { o.T = null; o.N = null; o.Bm = null; o.Shape = ""; o.Kf = []; (o.X, o.Y, o.Z, o.R, o.Op) = (.5, .5, 1, 0, 1); o.Vol = Math.Min(1, o.Vol); S.Clips.Insert(Rang(s), o); Choisir("clip", o); } else { o.T = s; o.N = n; S.Over.Add(o); Choisir("over", o); }
        });
    }
    /// La transition entre ce plan et le suivant. k vide : aucune.
    public void Transition(Plan c, string k)
    {
        int i = S.Clips.IndexOf(c); if (i < 0 || i >= S.Clips.Count - 1) return; double t = Debut(c) + c.Duree, d = DureeTr(k); Agir(() => { S.Fx.RemoveAll(f => f.Tr != 0 && Math.Abs(f.T + (f.Type == "flash" ? .04 : f.D / 2) - t) < .05); if (k != "") S.Fx.Add(UneTr(k, t, d)); });
    }
    static double DureeTr(string k) => k switch { "fondu" => .7, "flash" => .35, "glitch" => .4, _ => .6 };
    static Fx UneTr(string k, double t, double d) => new() { Id = Id(), Seed = Graine(), Type = k, T = Math.Max(0, t - (k == "flash" ? .04 : d / 2)), D = d, Power = k == "zoom" ? .6 : 1, Tr = 1 };

    /* Copier l'aspect d'un élément vers un autre, sans toucher à sa place ni à sa durée. */
    static string Famille(string k) => k is "clip" or "over" ? "image" : k; public bool PeutAppliquer => reglages is { } r && Sel is { } s && Famille(r.k) == Famille(s.k);
    public bool CopierReglages() { if (Choisi is not { } o) return false; reglages = (Sel!.Value.k, Texte(o)); return true; }
    public void CollerReglages()
    {
        if (!PeutAppliquer || Choisi is not { } o) return; var (k, j) = reglages!.Value;
        Agir(() =>
        {
            if (o is Fx f) { var a = JsonSerializer.Deserialize<Fx>(j, Json.Options)!; (f.Power, f.X, f.Y) = (a.Power, a.X, a.Y); return; }
            if (o is Titre t) { var a = JsonSerializer.Deserialize<Titre>(j, Json.Options)!; (t.Style, t.Size, t.Color) = (a.Style, a.Size, a.Color); Aspect(t, a); return; }
            var p = (Plan)o; var b = JsonSerializer.Deserialize<Plan>(j, Json.Options)!; (p.Fi, p.Fo) = (b.Fi, b.Fo); p.Vol = Math.Min(b.Vol, Sel!.Value.k == "clip" ? 1 : 1.5); if (k == "aud") return; (p.Lu, p.Co, p.Sa, p.Fl) = (b.Lu, b.Co, b.Sa, b.Fl); if (k == Sel!.Value.k) { (p.Shape, p.Rot, p.Flip, p.Bm, p.Fit) = (b.Shape, b.Rot, b.Flip, b.Bm, b.Fit); Aspect(p, b); }
        });
        static void Aspect(Posable o, Posable a) { (o.X, o.Y, o.Z, o.R, o.Op) = (a.X, a.Y, a.Z, a.R, a.Op); o.Kf = a.Kf; }
    }

    /* Repères : des endroits à retrouver, où tout s'aligne. */
    public IReadOnlyList<double> Reperes => S.Marques ?? [];
    /// Pose un repère, ou enlève celui qui est déjà là. pres : la distance, en secondes, où c'est le même.
    public bool Marquer(double t, double pres = .05) { bool la = Reperes.Any(m => Math.Abs(m - t) <= pres); Agir(() => { var l = Reperes.Where(m => Math.Abs(m - t) > pres).ToList(); if (!la && l.Count < 500) l = [.. l.Append(t).Order()]; S.Marques = l.Count > 0 ? l : null; }); return !la; }
    /// La coupe ou le repère d'avant (-1) ou d'après (1).
    public double Voisin(int sens)
    {
        var l = new List<double> { 0, Duree }; double s = 0; foreach (var c in S.Clips) l.Add(s += c.Duree); l.AddRange(Reperes); foreach (var k in Libres) foreach (var o in Liste(k)) { l.Add(Debut(o)); l.Add(Debut(o) + Long(o)); }
        return sens > 0 ? l.Where(x => x > T + .01).DefaultIfEmpty(Duree).Min() : l.Where(x => x < T - .01).DefaultIfEmpty(0).Max();
    }
    /// Entendre une seule piste, ou les rendre toutes : le même réglage que « Seul » dans la table de mixage.
    public bool EstSeule(string piste) => S.Mix.GetValueOrDefault(piste + "s") > 0;
    public void Seule(string piste) => Agir(() => { bool deja = EstSeule(piste); foreach (var k in S.Mix.Keys.Where(k => k.EndsWith('s')).ToList()) S.Mix.Remove(k); if (!deja) { S.Mix[piste + "s"] = 1; S.Trk.Remove(piste + "m"); } });
}
