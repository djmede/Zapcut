using System.Text.RegularExpressions;
namespace Zapcut;

/// Ce qu'on a vu et entendu dans une source : l'agitation instant par instant, les passages où il y a du son, si quelqu'un parle, et les bruits soudains.
public sealed record Analyse(List<(double t, double v)> Mouv, List<(double a, double b)> Voix, bool Parle, List<double> Chocs);

/// Le montage automatique : il part du montage de la personne, garde ses choix et n'ajoute que ce que l'image ou le son justifie.
public sealed partial class Edition
{
    const double Mesure = 4 * 60 / 126.0; /* quatre temps de la musique « Énergie » : les coupes tombent dessus */
    static List<(double a, double b)> Unir(IEnumerable<(double a, double b)> l) { var r = new List<(double a, double b)>(); foreach (var x in l.OrderBy(x => x.a)) if (r.Count > 0 && x.a <= r[^1].b + .01) r[^1] = (r[^1].a, Math.Max(r[^1].b, x.b)); else r.Add(x); return r; }

    public string MontageAuto(string q, IReadOnlyDictionary<string, Analyse> vus)
    {
        var avant = Texte(S); var f = Plat(q); var m = Regex.Match(f, @"([0-9]+)\s*(s|min)"); double? cible = m.Success ? Nb(m.Groups[1].Value) * (m.Groups[2].Value == "min" ? 60 : 1) : null; bool nerveux = Regex.IsMatch(f, "nerveux|rapide|dynamique|spectaculaire"), calme = Regex.IsMatch(f, "calme|doux|douce|pose|lent"); var dit = new List<string>();
        double V() => S.Clips.Sum(c => c.Duree); double v0 = V(); bool aSoi = S.Fx.Count + S.Texts.Count + S.Over.Count + S.Aud.Count > 0;
        /* Là où la personne a posé quelque chose, l'image ne bouge pas. Sa musique de fond (un son presque aussi long que la vidéo, sans parole) n'empêche pas de couper. */
        var fonds = S.Aud.Where(o => o.Duree >= v0 * .8 && !(vus.TryGetValue(o.Src, out var x) && x.Parle)).ToList();
        var poses = S.Fx.Select(o => (a: o.T, b: o.T + o.D)).Concat(S.Texts.Select(o => (a: o.T, b: o.T + o.D))).Concat(S.Over.Concat(S.Aud.Except(fonds)).Select(o => (a: o.T!.Value, b: o.T!.Value + o.Duree))).ToList();
        bool Brut(Plan c) => c.In <= .01 && c.Speed == 1 && c.Kf.Count == 0 && c.Out >= P.Src[c.Src].Duree - .05 && S.Clips.Count(x => x.Src == c.Src) == 1; bool Parle(Plan c) => vus.TryGetValue(c.Src, out var x) && x.Parle; bool Longue(Plan c) => vus.ContainsKey(c.Src) && !Parle(c) && Brut(c) && c.Duree > 4;
        double longues = S.Clips.Where(Longue).Sum(c => c.Duree), budget = cible is { } w0 ? Math.Max(0, w0 - (v0 - longues)) : Json.Borne(longues * .4, 15, 60); int choisis = 0;

        /* Couper : les silences quand quelqu'un parle, sinon les passages où il ne se passe rien. Un plan déjà coupé à la main reste tel quel. */
        List<(double a, double b)>? Garde(Plan c)
        {
            if (!vus.TryGetValue(c.Src, out var x)) return null; double s = Debut(c); var fixes = poses.Where(p => p.b > s && p.a < s + c.Duree).Select(p => (Math.Max(c.In, c.In + (p.a - s) * c.Speed), Math.Min(c.Out, c.In + (p.b - s) * c.Speed)));
            if (x.Parle) return Brut(c) || c.Duree > 6 ? Unir(x.Voix.Concat(fixes)) : null; if (!Longue(c)) return null;
            double l = Math.Min(c.Duree, Mesure * (nerveux ? .5 : calme ? 2 : 1)); int n = Math.Max(1, (int)Math.Round(budget * c.Duree / longues / l)); if (n * l > c.Duree - 1) return null;
            var pris = new List<(double a, double b)>(); double Note(double a) { var p = x.Mouv.Where(k => k.t >= a && k.t < a + l).ToList(); return (p.Count > 0 ? p.Average(k => k.v) : 0) + (x.Chocs.Any(k => k > a + .1 && k < a + l - .1) ? 10 : 0); }
            foreach (var a in Enumerable.Range(0, (int)((c.Duree - l) / (l / 4)) + 1).Select(i => c.In + i * l / 4).OrderByDescending(Note)) { if (pris.Count == n) break; if (!pris.Any(p => a < p.b - .01 && a + l > p.a + .01)) pris.Add((a, a + l)); } choisis++; return Unir(pris.Concat(fixes));
        }
        var siens = S.Clips.ToHashSet(); var gardes = S.Clips.ToDictionary(c => c, Garde); bool voix = S.Clips.Any(c => Parle(c) && gardes[c] != null); var (coupes, tot) = Trous(c => gardes[c]);
        if (coupes > 0) dit.Add(voix && choisis > 0 ? $"silences et passages vides enlevés ({Fr(tot)} s)" : voix ? $"{coupes} silence{(coupes > 1 ? "s" : "")} enlevé{(coupes > 1 ? "s" : "")} ({Fr(tot)} s)" : $"meilleurs passages gardés ({Fr(tot)} s enlevées)");

        /* Quand on coupe dans une phrase, un plan sur deux est un peu plus serré : la coupe se voit moins. */
        bool serre = false; for (int i = 1; i < S.Clips.Count; i++) { var c = S.Clips[i]; if (siens.Contains(c) || c.Src != S.Clips[i - 1].Src) { serre = false; continue; } serre = !serre; if (serre && Parle(c) && c.Kf.Count == 0 && c.Z == 1 && c.Fit == null) c.Z = 1.08; }

        /* Les effets : seulement sur un moment fort mesuré, loin les uns des autres et loin de ceux déjà posés. */
        double D = V(), ecart = nerveux ? 3 : 5; int nfx = 0; bool Libre(double t, double d, double e) => t >= 0 && t + d <= D + 1e-6 && !S.Fx.Any(o => t < o.T + o.D + e && t + d > o.T - e);
        void Fx(string type, double moment, double force) { var k = Catalogue.Fx[type]; double t = Math.Max(0, moment - k.Vignette); if (!Libre(t, k.Duree, ecart)) return; var o = new Fx { Id = Id(), Seed = Graine(), Type = type, T = t, D = k.Duree, Power = force }; if (k.Place) (o.X, o.Y) = (.5, .5); S.Fx.Add(o); nfx++; }
        var tous = vus.Values.Where(x => !x.Parle).SelectMany(x => x.Mouv).Select(p => p.v).ToList(); double moy = tous.Count > 0 ? tous.Average() : 0, seuil = Math.Max(moy * 1.5, moy + 1.5 * Math.Sqrt(tous.Count > 0 ? tous.Average(v => (v - moy) * (v - moy)) : 0));
        if (!calme)
        {
            var forts = new List<(double t, double v, bool son)>(); double s = 0; foreach (var c in S.Clips) { if (vus.TryGetValue(c.Src, out var x) && !x.Parle) { double de = s; double Ici(double t) => de + (t - c.In) / c.Speed; bool Dans(double t) => t > c.In + .2 && t < c.Out - .2; forts.AddRange(x.Chocs.Where(Dans).Select(t => (Ici(t), seuil * 1.5, true))); forts.AddRange(x.Mouv.Where(p => p.v > Math.Max(8, seuil) && Dans(p.t)).Select(p => (Ici(p.t), p.v, false))); } s += c.Duree; }
            foreach (var (t, _, son) in forts.OrderByDescending(x => x.v)) if (nfx <= D / (nerveux ? 5 : 8)) Fx(son ? "secousse" : "zoom", t, .6);
            /* Un flash seulement entre deux vidéos différentes qui bougent toutes les deux. */
            double Bouge(Plan c) => vus.TryGetValue(c.Src, out var x) && !x.Parle && x.Mouv.Where(p => p.t >= c.In && p.t <= c.Out).Select(p => p.v).DefaultIfEmpty(0).Average() is var v ? v : 0;
            if (!S.Fx.Any(o => o.Tr != 0)) for (int i = 1; i < S.Clips.Count; i++) if (S.Clips[i].Src != S.Clips[i - 1].Src && Math.Min(Bouge(S.Clips[i]), Bouge(S.Clips[i - 1])) >= Math.Max(8, moy * .8)) Fx("flash", Debut(S.Clips[i]), .6);
        }
        if (nfx > 0) dit.Add($"{nfx} effet{(nfx > 1 ? "s" : "")} sur les moments forts"); if (D >= 6 && Libre(D - .5, .5, .7)) { S.Fx.Add(new() { Id = Id(), Seed = Graine(), Type = "fondu", T = D - .5, D = 1 }); dit.Add("fondu à la fin"); }
        /* La musique de la personne reste la seule, et s'arrête avec la vidéo. */
        if (fonds.Count > 0) { if (S.Music is not ("aucune" or "perso")) { S.Music = "aucune"; dit.Add("musique de Zapcut enlevée pour laisser la tienne"); } bool court = false; foreach (var o in fonds) if (o.T < D - 1 && o.T + o.Duree > D + .05) { o.Out = o.In + (D - o.T!.Value) * o.Speed; o.Fo = Math.Max(o.Fo, 1.5); court = true; } if (court) dit.Add("ta musique s'arrête en douceur avec la vidéo"); }
        if (S.Music == "aucune" && S.Aud.Count == 0) { bool parle = S.Clips.Any(Parle); S.Music = !parle && !calme && (nerveux || moy > 18) ? "energie" : "calme"; if (parle) S.Duck = true; dit.Add(parle ? "musique calme, qui baisse quand tu parles" : S.Music == "calme" ? "musique calme" : "musique énergique"); }

        var (n2, _) = Appliquer([.. Comprendre(q).Where(a => a.Champ("op").Texte() is "look" or "music" or "ratio")]); Sel = null; if (dit.Count == 0 && n2 == 0) { P.S = System.Text.Json.JsonSerializer.Deserialize<Montage>(avant, Json.Options)!; return "J'ai tout regardé : je n'ai rien trouvé à couper ni à ajouter. Ton montage n'a pas changé."; }
        Garder(avant); T = 0; Caler(.01); string debut = $"Montage prêt : {Fr(V())} s, dans ton ordre{(aSoi ? ", avec ce que tu avais déjà posé" : "")}. "; if (dit.Count > 0) debut += char.ToUpper(dit[0][0]) + string.Join(", ", dit)[1..] + "."; if (cible is { } voulu && V() > voulu + 1) debut += " C'est plus long que demandé : je ne coupe ni ce qui est dit, ni les plans que tu as déjà coupés."; return debut;
    }
}
