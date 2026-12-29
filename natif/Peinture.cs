using SkiaSharp;
using System.Collections.Concurrent;
using System.Globalization;
using static System.Math;
namespace Zapcut;

/// Portage du dessin de app/index.html : compose(), paint(), peindre(), camera(), grade(), drawText(), drawSub(), put(). Mêmes formules, même ordre de tirage au hasard.
public static class Peinture
{
    const double TAU = PI * 2;
    static double Clamp(double v, double a, double b) => Min(b, Max(a, v));
    static SKBlendMode Fusion(string? f) => f switch { "lumiere" => SKBlendMode.Plus, "ecran" => SKBlendMode.Screen, "produit" => SKBlendMode.Multiply, _ => SKBlendMode.SrcOver };

    /// Même hasard à graine que rng() : la même seconde donne toujours la même image.
    static Func<double> Hasard(double graine) { int s = unchecked((int)(long)graine); return () => { unchecked { s += 0x6D2B79F5; int t = (s ^ (int)((uint)s >> 15)) * (1 | s); t = t + (t ^ (int)((uint)t >> 7)) * (61 | t) ^ t; return (uint)(t ^ (int)((uint)t >> 14)) / 4294967296.0; } }; }

    static SKImage Carre(Action<Cx> f, int l = 128, int h = 128) { using var s = SKSurface.Create(new SKImageInfo(l, h, SKColorType.Bgra8888, SKAlphaType.Premul)); s.Canvas.Clear(); using var c = new Cx(s); f(c); return s.Snapshot(); }
    static SKImage Tache(params (double, string)[] st) => Carre(c => { c.Radial(64, 64, 0, 64, [.. st.Select(x => (x.Item1, Cx.Couleur(x.Item2)))]); c.Rect(0, 0, 128, 128); });
    static readonly SKImage FEU = Tache((0, "#fffbe0"), (.25, "#ffd05a"), (.55, "#ff6a1fbb"), (1, "#c4200000")), FUMEE = Tache((0, "#2b2522dd"), (.6, "#2b252277"), (1, "#2b252200")), BRUME = Tache((0, "#ffffffcc"), (1, "#ffffff00")), LUEUR = Tache((0, "#fff"), (.3, "#fff6d8aa"), (1, "#ffb84000"));
    static readonly ConcurrentDictionary<string, SKImage> emojis = new();
    static SKImage Emo(string t) { if (emojis.Count > 60) emojis.Clear(); return emojis.GetOrAdd(t, k => Carre(c => { var e = Ecrit.De(k, Ecrit.Emoji, 96); c.Texte(e, 64 - e.Largeur / 2, 70 + e.Milieu); })); }

    static void Blob(Cx c, SKImage im, double x, double y, double r, double a) { if (a > .01 && r > 0) { c.Alpha = Min(1, a); c.Image(im, x - r, y - r, r * 2, r * 2); } }
    static (double, double) P2(double x, double y) => (x, y);

    static (double, double)[] Foudre(Cx c, Func<double> r, double x0, double y0, double x1, double y1, double w, double s)
    {
        const int n = 14; var p = new (double, double)[n + 1]; p[0] = (x0, y0); for (int i = 1; i < n; i++) { double q = i / (double)n; p[i] = P2(x0 + (x1 - x0) * q + (r() - .5) * 110 * s, y0 + (y1 - y0) * q + (r() - .5) * 24 * s); } p[n] = (x1, y1);
        foreach (var (m, col) in new[] { (9, "#4aa8ff30"), (4, "#8fd0ff70"), (1, "#ffffff") }) { c.Trait = col; c.Epais = w * m * s; c.Ligne(p); } return p;
    }

    static void Forme(Cx c, string k, double z, string col)
    {
        c.Fond = c.Trait = col; using var b = new SKPathBuilder(); void M(double x, double y) => b.MoveTo((float)x, (float)y);
        void Plein() { using var p = b.Detach(); c.Chemin(p); } (double, double)[] Pointes(int n, double creux) => [.. Enumerable.Range(0, n).Select(i => { double a = n == 10 ? i * PI / 5 - PI / 2 : i * PI / 4, r = i % 2 == 1 ? z * creux : z * .5; return P2(Cos(a) * r, Sin(a) * r); })];
        switch (k)
        {
            case "carre": c.Rect(-z / 2, -z / 2, z, z); return;
            case "trait": c.Epais = Max(1, z * .035); c.Ligne((-z / 2, 0), (z / 2, 0)); return;
            case "etoile": c.Poly(false, Pointes(10, .22)); return;
            case "eclat": c.Poly(false, Pointes(8, .07)); return;
            case "coeur": M(0, z * .42); b.CubicTo(new((float)(-z * .75), (float)(-z * .05)), new((float)(-z * .38), (float)(-z * .55)), new(0, (float)(-z * .2))); b.CubicTo(new((float)(z * .38), (float)(-z * .55)), new((float)(z * .75), (float)(-z * .05)), new(0, (float)(z * .42))); Plein(); return;
            case "petale": M(-z / 2, 0); b.QuadTo(new(0, (float)(-z * .42)), new((float)(z / 2), 0)); b.QuadTo(new(0, (float)(z * .3)), new((float)(-z / 2), 0)); Plein(); return;
            case "bulle": c.FondF = Cx.Couleur(col, .12); c.Ovale(0, 0, z / 2, z / 2); c.Epais = Max(1, z * .05); c.Ovale(0, 0, z / 2, z / 2, true); c.Fond = col; c.Ovale(-z * .16, -z * .18, z * .09, z * .09); return;
            case "halo": c.Radial(0, 0, 0, z / 2, (0, Cx.Couleur(col)), (.3, Cx.Couleur(col, .6)), (1, Cx.Couleur(col, 0))); c.Ovale(0, 0, z / 2, z / 2); return;
            default: c.Ovale(0, 0, z / 2, z / 2); return;
        }
    }

    static double? Phase(Couche o, double p, double d) { double q = (Clamp(p / d, 0, 1) - o.Debut) / (o.Fin - o.Debut); return q < 0 || q > 1 ? null : q; }

    /// Un effet de bibliothèque : ses couches, dans l'ordre.
    static void Couches(Cx c, double W, double H, Fx f, EffetLib F, double p, double s)
    {
        double k = f.Power, X0 = f.X * W, Y0 = f.Y * H, R = double.Hypot(W, H) / 2;
        for (int n = 0; n < F.Couches.Count; n++)
        {
            var o = F.Couches[n]; if (Phase(o, p, f.D) is not { } q) continue; c.Save(); c.Op = Fusion(o.Fusion); double V(Valeur? v) => v!.A(q);
            switch (o.Type)
            {
                case "couleur": c.Alpha = Clamp(V(o.Opacite) * Min(1, k), 0, 1); c.Fond = o.Couleur!; c.Rect(0, 0, W, H); break;
                case "halo": { double a = Clamp(V(o.Opacite) * k, 0, 1), r = Max(1, V(o.Rayon) * R), x = o.X == null ? X0 : V(o.X) * W, y = o.Y == null ? Y0 : V(o.Y) * H; c.Radial(x, y, 0, r, (0, Cx.Couleur(o.Couleur!, a)), (.4, Cx.Couleur(o.Couleur!, a * .45)), (1, Cx.Couleur(o.Couleur!, 0))); c.Rect(0, 0, W, H); break; }
                case "anneau": c.Alpha = V(o.Opacite); c.Trait = o.Couleur!; c.Epais = V(o.Epaisseur) * s * k; if (V(o.Epaisseur) > 0) { double r = Max(0, V(o.Rayon) * R); c.Ovale(X0, Y0, r, r, true); } break;
                case "barres": { c.Fond = o.Couleur!; double t = V(o.Taille); if (t > 0) { if (o.Sens == "vertical") { c.Rect(0, 0, W * t + 1, H); c.Rect(W - W * t - 1, 0, W * t + 2, H); } else { c.Rect(0, 0, W, H * t + 1); c.Rect(0, H - H * t - 1, W, H * t + 2); } } break; }
                case "vignette": { double r = V(o.Rayon) * R, a = Clamp(V(o.Opacite) * Min(1.2, k), 0, 1); c.Radial(X0, Y0, r * .75, Max(r * 1.35, 1), (0, Cx.Couleur(o.Couleur!, 0)), (1, Cx.Couleur(o.Couleur!, a))); c.Rect(0, 0, W, H); break; }
                case "effet": { double l = p - o.Quand!.Value; c.Restore(); c.Save(); if (l >= 0 && l < o.Duree && o.Effet != "glitch") Peindre(c, W, H, Interne(o, f, k), l, s); break; }
                case "particules": Particules(c, W, H, f, o, n, q, s, k, X0, Y0); break;
            }
            c.Restore();
        }
    }
    static Fx Interne(Couche o, Fx f, double k) => new() { Id = f.Id, Seed = f.Seed, Type = o.Effet!, D = o.Duree!.Value, Power = Clamp(o.Force!.Fixe * k, .2, 2), X = o.X!.Fixe, Y = o.Y!.Fixe };

    static void Particules(Cx c, double W, double H, Fx f, Couche o, int n, double q, double s, double k, double X0, double Y0)
    {
        var r = Hasard(Graine(f) + n * 7919); int N = (int)Min(600, Floor(o.Nombre!.Value * k + .5)); var im = o.Emoji != "" ? Emo(o.Emoji!) : null; double D = f.D * (o.Fin - o.Debut), t = q * D; var cs = o.Couleurs!.Length > 0 ? o.Couleurs : ["#ffffff"];
        double Mx(Valeur v) { var (a, b) = v.Plage!.Value; return a + (b - a) * r(); }
        for (int i = 0; i < N; i++)
        {
            double vie = Mx(o.Vie!), nait = o.Rafale == true ? r() * .06 : r() * Max(0, D - vie * .4) - (o.Depuis == "partout" ? vie * .3 : 0), v = Mx(o.Vitesse!) * s, an = (o.Angle!.Value + (r() - .5) * o.Ouverture!.Value) * PI / 180, z = Mx(o.Taille!) * s, u = r(), w = r(), ph = r() * TAU, sg = r() < .5 ? -1 : 1, l = t - nait; var cl = cs[i % cs.Length];
            if (l < 0 || l > vie) continue; double x, y, dir = 1;
            switch (o.Depuis) { case "point": x = X0; y = Y0; break; case "haut": x = u * W * 1.2 - W * .1; y = -z; break; case "bas": x = u * W; y = H + z; break; case "cotes": x = sg > 0 ? W + z : -z; y = u * H; dir = sg > 0 ? -1 : 1; break; default: x = u * W; y = w * H; break; }
            double vx = Cos(an) * v * dir, vy = Sin(an) * v, g = o.Gravite!.Value * s, px = x + vx * l + Sin(l * 2.2 + ph) * o.Balance!.Value * s, py = y + vy * l + .5 * g * l * l, b = l / vie, a = o.Opacite!.A(q) * Min(1, Min(b * 8, (1 - b) * (o.Forme == "eclat" ? 2 : 4))); if (a <= .01) continue;
            c.Save(); c.Alpha = Clamp(a, 0, 1);
            if (o.Forme == "trainee" && im == null) { double e = Max(0, l - .05); c.Trait = cl; c.Rond = true; c.Epais = z; c.Ligne((x + vx * e, y + vy * e + .5 * g * e * e), (px, py)); }
            else { c.Translate(px, py); c.Rotate(o.Forme == "trait" && im == null ? Atan2(vy + g * l, vx) : o.Tourne != 0 ? ph + l * o.Tourne!.Value * sg * PI / 180 * (.5 + w) : 0); if (im != null) c.Image(im, -z * .67, -z * .67, z * 1.34, z * 1.34); else Forme(c, o.Forme!, o.Forme == "eclat" ? z * Sin(b * PI) : z, cl); }
            c.Restore();
        }
    }
    static double Graine(Fx f) => f.Seed != 0 ? f.Seed : f.Id;
    static double Decalage(Fx f, EffetLib F, double p) => F.Couches.Sum(o => o.Type == "decalage" ? Phase(o, p, f.D) is { } q ? o.Force!.A(q) : 0 : o.Type == "effet" && o.Effet == "glitch" && p >= o.Quand && p < o.Quand + o.Duree ? 18 * o.Force!.Fixe : 0);

    static (double z, double x, double y, double r) Camera(Fx f, double p, double s)
    {
        double k = f.Power, z = 1, x = 0, y = 0, r = 0;
        if (Catalogue.Fx[f.Type].Lib is { } F)
        {
            foreach (var c in F.Couches)
            {
                if (c.Type == "effet") { double l = p - c.Quand!.Value; if (l >= 0 && l < c.Duree) { var e = Camera(Interne(c, f, k), l, s); z *= e.z; x += e.x; y += e.y; r += e.r; } continue; }
                if (c.Type != "camera" || Phase(c, p, f.D) is not { } q) continue; double h = c.Secousse!.A(q) * k * 26 * s; z *= 1 + (c.Zoom!.A(q) - 1) * k; x += Sin(p * 71) * h; y += Cos(p * 83) * h; r += c.Rotation!.A(q) * k * PI / 180; if (h != 0) z += h / (26 * s) * .05;
            }
            return (Clamp(z, .2, 8), x, y, r);
        }
        if (f.Type == "zoom") z = 1 + .65 * k * Pow(Sin(Clamp(p / f.D, 0, 1) * PI), .7);
        double sh = f.Type switch { "secousse" => 1 - p / f.D, "explosion" => Max(0, 1 - p / .8) * 1.2, "choc" => Max(0, 1 - p / .4) * .7, "eclair" => Max(0, 1 - p / .3) * .5, _ => 0 };
        if (sh > 0) { double a = sh * k * 26 * s; x = Sin(p * 71) * a; y = Cos(p * 83) * a; r = Sin(p * 59) * .018 * sh * k; z += .05 * sh * k; }
        return (z, x, y, r);
    }

    static void Peindre(Cx c, double W, double H, Fx f, double p, double s)
    {
        if (Catalogue.Fx[f.Type].Lib is { } F) { Couches(c, W, H, f, F, p, s); return; }
        double k = f.Power, x = f.X * W, y = f.Y * H, q = Clamp(p / f.D, 0, 1); var r = Hasard(Graine(f)); c.Save(); c.Rond = true;
        switch (f.Type)
        {
            case "explosion":
                {
                    double z = k * s;
                    for (int i = 0; i < 34; i++) { double a = r() * TAU, v = 60 + r() * 230, l = p - r() * .25; if (l < 0) continue; double e = 1 - Exp(-l * 3.2); Blob(c, FUMEE, x + Cos(a) * v * e * z, y + (Sin(a) * v * e * .8 - l * 70) * z, (50 + 110 * e * (.5 + r() * .5)) * z, .85 * (1 - q) * Min(1, l * 5)); }
                    c.Op = SKBlendMode.Plus; Blob(c, LUEUR, x, y, 620 * z * (.6 + p), Max(0, 1 - p * 1.6));
                    for (int i = 0; i < 46; i++) { double a = r() * TAU, v = 30 + r() * 270, l = p - r() * .12, vie = .45 + r() * .65, b = l / vie; if (l < 0 || b > 1) continue; double e = 1 - Exp(-l * 5); Blob(c, FEU, x + Cos(a) * v * e * z, y + (Sin(a) * v * e * .85 - l * 60) * z, (34 + 90 * r()) * (1 - b * .55) * z * Min(1, .4 + l * 6), (1 - b) * .9); }
                    for (int i = 0; i < 60; i++)
                    {
                        double a = r() * TAU, v = 250 + r() * 900, l = p, vie = .5 + r() * .9; if (l > vie) continue; (double, double) T(double t) => (x + Cos(a) * v * (1 - Exp(-t * 2.2)) / 2.2 * z * 1.6, y + (Sin(a) * v * (1 - Exp(-t * 2.2)) / 2.2 * 1.6 - 60 * t + 350 * t * t) * z);
                        c.Alpha = 1 - l / vie; c.Trait = i % 3 != 0 ? "#ffc15a" : "#fff3cf"; c.Epais = (1.5 + r() * 3) * s; c.Ligne(T(Max(0, l - .035)), T(l));
                    }
                    if (p < .6) { c.Alpha = 1 - p / .6; c.Trait = "#fff0d0"; c.Epais = (26 * (1 - p / .6) + 1) * s; c.Ovale(x, y, p * 1250 * z, p * 1250 * z * .62, true); }
                    if (p < .13) { c.Alpha = (1 - p / .13) * .9; c.Fond = "#fff"; c.Rect(0, 0, W, H); }
                    break;
                }
            case "eclair":
                {
                    double n = Floor(p / .07), a = 1 - q; var rr = Hasard(Graine(f) + n * 131); bool on = n % 3 != 2; c.Op = SKBlendMode.Plus; c.Alpha = (on ? .38 : .08) * a * k; c.Fond = "#a9d8ff"; c.Rect(0, 0, W, H);
                    if (on) { c.Alpha = Min(1, a * 1.6); var pt = Foudre(c, rr, x + (rr() - .5) * 260 * s, -10, x, y, 4.5 * k, s); for (int i = 0; i < 3; i++) { var (bx, by) = pt[3 + (int)Floor(rr() * 8)]; Foudre(c, rr, bx, by, bx + (rr() - .5) * 380 * s, by + (90 + rr() * 160) * s, 1.8 * k, s); } Blob(c, LUEUR, x, y, 170 * s * k, a); }
                    break;
                }
            case "choc":
                c.Op = SKBlendMode.Plus; for (int i = 0; i < 3; i++) { double l = p - i * .09; if (l < 0) continue; double e = 1 - Pow(1 - Clamp(l / (f.D - .18), 0, 1), 2); c.Alpha = (1 - e) * (1 - i * .25); c.Trait = i > 0 ? "#8fe6ff" : "#fff"; c.Epais = (44 * (1 - e) + 2) * s * k; c.Ovale(x, y, e * 760 * s * k, e * 760 * s * k, true); }
                Blob(c, LUEUR, x, y, 260 * s * k, 1 - q * 2); break;
            case "flash": c.Alpha = Min(1, Pow(1 - q, 1.4) * k); c.Fond = "#fff"; c.Rect(0, 0, W, H); break;
            case "fondu": c.Alpha = Pow(Max(0, Sin(q * PI)), .6); c.Fond = "#000"; c.Rect(0, 0, W, H); break;
            case "vitesse":
                {
                    double env = Min(1, Min(q * 6, (1 - q) * 6)), R = double.Hypot(W, H) / 2; var rr = Hasard(Floor(p * 22) * 97 + f.Id % 999); c.Translate(W / 2, H / 2); c.Alpha = env * .85; c.Fond = "#fff";
                    for (int i = 0; i < 70; i++) { double a = rr() * TAU, i0 = R * (.55 + rr() * .3) / (.6 + .4 * k), w = .004 + rr() * .014 * k; c.Poly(false, (Cos(a) * i0, Sin(a) * i0), (Cos(a - w) * R * 1.1, Sin(a - w) * R * 1.1), (Cos(a + w) * R * 1.1, Sin(a + w) * R * 1.1)); }
                    break;
                }
            case "etincelles":
                c.Op = SKBlendMode.Plus; for (int i = 0, N = (int)Floor(150 * k + .5); i < N; i++)
                {
                    double st = r() * f.D * .65, a = -PI / 2 + (r() - .5) * 2.4, v = 300 + r() * 620, l = p - st, vie = .35 + r() * .5; if (l < 0 || l > vie) continue; (double, double) T(double t) => (x + Cos(a) * v * t * s, y + (Sin(a) * v * t + 650 * t * t) * s);
                    c.Alpha = 1 - l / vie; c.Trait = i % 2 == 1 ? "#ffb13d" : "#fff2c0"; c.Epais = (1.5 + r() * 2.5) * s; c.Ligne(T(Max(0, l - .04)), T(l));
                }
                if (q < .7) Blob(c, LUEUR, x, y, (70 + 30 * Sin(p * 60)) * s * k, .9); break;
            case "confettis":
                {
                    string[] C = ["#ff6f4e", "#ffd27a", "#8fd8e8", "#fff", "#3fbf9b", "#f27fa5"];
                    for (int i = 0, N = (int)Floor(170 * k + .5); i < N; i++) { bool cote = i % 2 == 1; double x0 = cote ? W * 1.02 : -W * .02, v = .45 + r() * .75, up = .7 + r() * .7, sp = r() * 9 + 4, ph = r() * 6, sz = (9 + r() * 10) * s, dr = 1 - Exp(-p * 2.4), X = x0 + (cote ? -1 : 1) * v * W * .8 * dr + Sin(p * 3 + ph) * 14 * s, Y = H * .85 - up * H * dr + H * .42 * p * p * .55; c.Alpha = Min(1, (1 - q) * 4); c.Save(); c.Translate(X, Y); c.Rotate(ph + p * sp * .5); c.Scale(1, Cos(p * sp + ph)); c.Fond = C[i % 6]; c.Rect(-sz / 2, -sz / 3, sz, sz * .66); c.Restore(); }
                    break;
                }
            case "neige": { double env = Min(1, Min(p * 2, (f.D - p) * 2)); for (int i = 0, N = (int)Floor(170 * k + .5); i < N; i++) { double dep = .3 + r() * .7, X = (r() * 1.2 + Sin(p * .8 + i) * .02 + p * .03 * dep) % 1.1 * W, Y = (r() + p * .22 * dep) % 1.05 * H; Blob(c, BRUME, X, Y, (4 + 13 * dep * dep) * s, env * (.5 + dep * .5)); } break; }
            case "fumee": { double env = Min(1, Min(p * 1.6, (f.D - p) * 1.6)) * Min(1, k); for (int i = 0; i < 26; i++) { double X = ((r() * 1.4 + p * (.05 + r() * .06)) % 1.4 - .2) * W, Y = H * (.62 + r() * .42), R = (150 + r() * 190) * s; Blob(c, BRUME, X, Y + Sin(p + i) * 12 * s, R, env * .42); } break; }
            case "vhs":
                {
                    var rr = Hasard(Floor(p * 18) * 53); c.Alpha = .2; c.Fond = "#000"; for (double i = 0; i < H; i += Max(2, 4 * s)) c.Rect(0, i, W, Max(1, 1.6 * s)); c.Alpha = .5; c.Fond = "#fff"; for (int i = 0; i < 26 * k; i++) c.Rect(rr() * W, rr() * H, (10 + rr() * 80) * s, 1.6 * s);
                    c.Alpha = .16; double b = (p * .35 % 1.2 - .1) * H; c.Rect(0, b, W, 50 * s); c.Alpha = .95; c.Texte(Ecrit.De("PLAY", Ecrit.Machine, 34 * s), 44 * s, 64 * s); c.Poly(false, (138 * s, 38 * s), (162 * s, 52 * s), (138 * s, 66 * s)); break;
                }
        }
        c.Restore();
    }

    static readonly SKColorFilter[] RVB = [.. Enumerable.Range(0, 3).Select(i => { var m = new float[20]; m[i * 6] = 1; m[19] = 1; return SKColorFilter.CreateColorMatrix(m); })];
    /// Sépare le rouge, le vert et le bleu, et rend l'image d'avant.
    static SKImage Separer(Cx c, double W, double H, double a) { var src = c.Surface.Snapshot(); c.Save(); c.Op = SKBlendMode.SrcOver; c.Alpha = 1; c.Fond = "#000"; c.Rect(0, 0, W, H); c.Op = SKBlendMode.Plus; for (int i = 0; i < 3; i++) c.Image(src, (i - 1) * a, 0, W, H, RVB[i]); c.Restore(); return src; }

    static void Ambiance(Cx c, double W, double H, string l)
    {
        void F(SKBlendMode op, string col, double a) { c.Op = op; c.Alpha = a; c.Fond = col; c.Rect(0, 0, W, H); } c.Save();
        if (l == "nb") { F(SKBlendMode.Saturation, "#808080", 1); F(SKBlendMode.SoftLight, "#fff", .25); }
        if (l == "chaud") { F(SKBlendMode.SoftLight, "#ff9a3d", .55); F(SKBlendMode.Multiply, "#fff0d8", .6); }
        if (l == "froid") { F(SKBlendMode.SoftLight, "#2f8bff", .55); F(SKBlendMode.Multiply, "#dcefff", .6); }
        if (l == "retro") { F(SKBlendMode.Saturation, "#808080", .45); F(SKBlendMode.SoftLight, "#e0a050", .6); F(SKBlendMode.Lighten, "#3a2a3c", .8); }
        if (l is "cinema" or "retro") { if (l == "cinema") { F(SKBlendMode.SoftLight, "#0d5f6a", .6); F(SKBlendMode.Overlay, "#ffb98a", .18); } c.Op = SKBlendMode.SrcOver; c.Alpha = .85; c.Radial(W / 2, H / 2, Min(W, H) * .4, double.Hypot(W, H) * .56, (0, Cx.Couleur("#0000")), (1, Cx.Couleur("#000c"))); c.Rect(0, 0, W, H); }
        if (l == "cinema" && W > H) foreach (var y in new[] { 0, H * .905 }) { c.Alpha = 1; c.Fond = "#000"; c.Rect(0, y, W, H * .095 + 1); }
        c.Restore();
    }

    static void SousTitre(Cx c, double W, double H, Titre x, double p, StyleSub u)
    {
        double s = Min(W, H) / 720, z = (u.Long ? 44 : 64) * u.Size * s; var ms = u.Maj ? [.. x.Mots!.Select(m => m with { Mot = m.Mot.ToUpper(CultureInfo.GetCultureInfo("fr-FR")) })] : x.Mots!; if (ms.Count == 0) return; int k = ms.FindLastIndex(m => p >= m.Debut - .02);
        var liste = u.Style == "mot" ? k < 0 ? [] : [ms[k]] : ms; List<(List<(MotDit m, Ecrit e)> l, double w)> L = []; double sp = 0;
        void Placer() { sp = z * .27; L = []; List<(MotDit, Ecrit)> l = []; double w = 0; foreach (var m in liste) { var e = Ecrit.De(m.Mot, Ecrit.R900, z); double n = e.Largeur; if (l.Count > 0 && w + sp + n > W * .86) { L.Add((l, w)); l = []; w = 0; } w += (l.Count > 0 ? sp : 0) + n; l.Add((m, e)); } if (l.Count > 0) L.Add((l, w)); }
        Placer(); while (L.Any(l => l.w > W * .92) && z > 10) { z *= .9; Placer(); }
        c.Save(); c.Rond = true; double lh = z * 1.24, Y = Clamp(u.Y * H, lh * L.Count / 2 + z * .3, H - lh * L.Count / 2 - z * .3);
        for (int j = 0; j < L.Count; j++)
        {
            var (l, w) = L[j]; double X = (W - w) / 2, y = Y + (j - (L.Count - 1) / 2.0) * lh; if (u.Style == "boite") { c.Fond = "#0b1a1dd9"; c.Coins(X - z * .35, y - lh / 2, w + z * .7, lh + 1, z * .18); }
            foreach (var (m, t) in l)
            {
                double n = t.Largeur; bool on = k >= 0 && ReferenceEquals(m, ms[k]) && u.Style != "simple"; double e = on ? Clamp((p - m.Debut) / .12, 0, 1) : 1, q = on ? 1 + .12 * Sin(e * PI) + (u.Style is "surligne" or "mot" ? .05 * e : 0) : 1;
                c.Save(); c.Translate(X + n / 2, y); c.Scale(q, q); if (u.Style != "boite") { c.Epais = z * .2; c.Trait = "#0b1a1d"; c.Texte(t, -n / 2, t.Milieu, true); } c.Fond = on ? u.Color : "#fff"; c.Texte(t, -n / 2, t.Milieu); c.Restore(); X += n + sp;
            }
        }
        c.Restore();
    }

    static void Texte(Cx c, double W, double H, Titre x, double p, StyleSub sub)
    {
        if (x.Mots != null) { SousTitre(c, W, H, x, p, sub); return; }
        double q = Min(1, p / .28), o = Min(1, (x.D - p) / .2), s = Min(W, H) / 720, z = (x.Style == "doux" ? 62 : x.Style == "machine" ? 54 : 92) * x.Size * s; var str = x.Text; if (x.Style == "machine") str = str[..Min(str.Length, (int)Ceiling(p * 18))]; if (str == "") return;
        var f = x.Style == "machine" ? Ecrit.Machine : x.Style == "doux" ? Ecrit.R500 : Ecrit.R900; double Large(string t) => Ecrit.De(t, f, z).Largeur;
        List<string> Lignes() { List<string> l = []; foreach (var par in str.Split('\n')) { var a = ""; foreach (var w in par.Split(' ')) { var n = a != "" ? a + " " + w : w; if (Large(n) > W * .88 && a != "") { l.Add(a); a = w; } else a = n; } l.Add(a); } return l; }
        var L = Lignes(); while (L.Max(Large) > W * .92 && z > 12) { z *= .9; L = Lignes(); }
        var Q = x.Tr(p); double X = Q.X * W, Y = Q.Y * H, k = 1, al;
        if (x.Style == "impact") { k = 1 + Pow(1 - q, 2) * 1.6; al = q * o; } else if (x.Style == "doux") { Y += (1 - q) * 30 * s; al = q * o; } else { al = o; if (x.Style == "secoue") { X += Sin(p * 61) * 7 * s; Y += Cos(p * 73) * 7 * s; } }
        c.Save(); c.Alpha = al * Clamp(Q.O, 0, 1); c.Translate(X, Y); c.Rotate(Q.R * PI / 180); c.Scale(k * Q.Z, k * Q.Z); if (x.Style == "secoue") c.Rotate(Sin(p * 31) * .03); c.Rond = true;
        for (int i = 0; i < L.Count; i++) { var e = Ecrit.De(L[i], f, z); double y = (i - (L.Count - 1) / 2.0) * z * 1.08 + e.Milieu; c.Epais = z * .16; c.Trait = "#0b1a1d"; c.Texte(e, -e.Largeur / 2, y, true); c.Fond = x.Color; c.Texte(e, -e.Largeur / 2, y); }
        c.Restore();
    }

    static SKColorFilter Matrice(params float[] m) => SKColorFilter.CreateColorMatrix(m);
    static SKColorFilter? Reglages(Plan o)
    {
        if (o.Lu == 1 && o.Co == 1 && o.Sa == 1) return null; float l = (float)o.Lu, k = (float)o.Co, d = .5f - .5f * k, s = (float)o.Sa;
        var a = Matrice(l, 0, 0, 0, 0, 0, l, 0, 0, 0, 0, 0, l, 0, 0, 0, 0, 0, 1, 0); var b = Matrice(k, 0, 0, 0, d, 0, k, 0, 0, d, 0, 0, k, 0, d, 0, 0, 0, 1, 0);
        var c = Matrice(.213f + .787f * s, .715f - .715f * s, .072f - .072f * s, 0, 0, .213f - .213f * s, .715f + .285f * s, .072f - .072f * s, 0, 0, .213f - .213f * s, .715f - .715f * s, .072f + .928f * s, 0, 0, 0, 0, 0, 1, 0);
        return SKColorFilter.CreateCompose(c, SKColorFilter.CreateCompose(b, a));
    }
    /// Pose un plan sur l'image : cadrage, position, couleurs, flou, forme, fondu.
    static void Poser(Cx c, double W, double H, Plan o, double p, SKImage im, bool photo, bool principal)
    {
        var q = o.Tr(p); bool cote = o.Rot % 2 == 1; double w = im.Width, h = im.Height, kx = W / (cote ? h : w), ky = H / (cote ? w : h), k = (principal && o.Fit != "entier" ? Max(kx, ky) : Min(kx, ky)) * q.Z * (principal && photo && o.Kf.Count == 0 ? 1 + .05 * p / o.Duree : 1), a = Clamp(q.O * o.Fondu(p), 0, 1); if (a <= 0) return;
        c.Save(); c.Alpha = a; c.Translate(q.X * W, q.Y * H); c.Rotate(q.R * PI / 180); if (o.Flip) c.Scale(-1, 1); c.Rotate(o.Rot * PI / 2); if (!string.IsNullOrEmpty(o.Bm)) c.Op = Fusion(o.Bm); double X = w * k, Y = h * k;
        if (o.Shape != "") { using var b = new SKPathBuilder(); if (o.Shape == "rond") b.AddCircle(0, 0, (float)(Min(X, Y) / 2)); else { float r = (float)(Min(X, Y) * .1); b.AddRoundRect(SKRect.Create((float)(-X / 2), (float)(-Y / 2), (float)X, (float)Y), r, r); } using var path = b.Detach(); c.K.ClipPath(path, SKClipOperation.Intersect, true); }
        using var regl = Reglages(o);
        if (o.Fl > 0) { /* Le flou se mesure sur l'image finale, quel que soit le zoom. */ float g = (float)(o.Fl * Min(W, H) / 720); using var flou = SKImageFilter.CreateBlur(g, g); c.Save(); var m = c.K.TotalMatrix; c.K.ResetMatrix(); c.Calque(flou); c.K.SetMatrix(m); c.Image(im, -X / 2, -Y / 2, X, Y, regl); c.K.Restore(); c.Restore(); }
        else c.Image(im, -X / 2, -Y / 2, X, Y, regl);
        c.Restore();
    }

    /// Dessine une image complète du montage à l'instant t. L'aperçu, les vignettes et l'export passent tous par ici.
    /// « image » donne l'image d'un plan à un instant de sa source, et dit si c'est une photo ; null si elle n'est pas prête.
    public static void Composer(Cx c, int L, int Ht, Montage S, double t, Func<Plan, double, (SKImage im, bool photo)?> image)
    {
        double W = L, H = Ht, s = Min(W, H) / 720, z = 1, dx = 0, dy = 0, ro = 0, ax = .5, ay = .5; var act = S.Piste("FXh") ? [] : S.Fx.Where(f => t >= f.T && t < f.T + f.D).ToList();
        foreach (var f in act) { var o = Camera(f, t - f.T, s); z *= o.z; dx += o.x; dy += o.y; ro += o.r; if (f.Type == "zoom") { ax = f.X; ay = f.Y; } }
        c.Save(); c.Alpha = 1; c.Op = SKBlendMode.SrcOver; c.Fond = "#000"; c.Rect(0, 0, W, H); c.Save(); c.Translate(ax * W + dx, ay * H + dy); c.Scale(z, z); c.Rotate(ro); c.Translate(-ax * W, -ay * H);
        void Plan(Plan o, double p, bool principal) { if (image(o, o.In + p * o.Speed) is { } g) Poser(c, W, H, o, p, g.im, g.photo, principal); }
        if (!S.Piste("V1h") && S.A(t) is { } a) Plan(a.c, t - a.s, true); foreach (var n in new[] { 1, 2 }) if (!S.Piste($"V{n + 1}h")) foreach (var o in S.Over) if ((o.N ?? 1) == n && t >= o.T && t < o.T + o.Duree) Plan(o, t - o.T!.Value, false);
        c.Restore(); if (S.Look != "aucun") Ambiance(c, W, H, S.Look);
        foreach (var f in act)
        {
            double p = t - f.T;
            if (f.Type == "glitch") { var r = Hasard(Floor(p * 20) * 31 + 7); double d = (6 + r() * 26) * f.Power * s; using var src = Separer(c, W, H, d); for (int i = 0; i < 9; i++) { double y = r() * H, h = (8 + r() * 70) * s, x = (r() - .5) * 190 * s * f.Power; h = Min(h, H - y); c.Morceau(src, SKRect.Create(0, (float)y, (float)W, (float)h), SKRect.Create((float)x, (float)y, (float)W, (float)h)); } }
            else if (f.Type == "vhs") Separer(c, W, H, 5 * s * f.Power).Dispose(); else if (Catalogue.Fx[f.Type].Lib is { } F) { double d = Decalage(f, F, p); if (d > .5) Separer(c, W, H, d * s * f.Power).Dispose(); }
        }
        static bool Dessus(Fx f) => f.Type is "flash" or "fondu"; foreach (var f in act) if (!Dessus(f)) Peindre(c, W, H, f, t - f.T, s);
        if (!S.Piste("Th")) foreach (var x in S.Texts) if (t >= x.T && t < x.T + x.D) Texte(c, W, H, x, t - x.T, S.Sub); foreach (var f in act) if (Dessus(f)) Peindre(c, W, H, f, t - f.T, s);
        c.Restore(); c.Fini();
    }

    /// drawDemo() : la petite scène d'exemple, dessinée par le code.
    public static SKImage Demo(double t) => Carre(c =>
    {
        (double a, double b)[] sauts = [(2.4, 3.5), (6, 7)]; c.Lineaire(0, 560, (0, Cx.Couleur("#27607a")), (.55, Cx.Couleur("#f09a7b")), (1, Cx.Couleur("#ffd9a0"))); c.Rect(0, 0, 1280, 720); c.Fond = "#fff1c9"; c.Ovale(860, 350, 95, 95);
        void Ciel(double sp, string col, double b, double g) { c.Fond = col; for (int i = 0; i < 16; i++) { var r = Hasard(g + i * 77); double w = 70 + r() * 70, h = 60 + r() * b, x = (i * 120 - t * sp) % 1920; if (x < -150) x += 1920; c.Rect(x, 560 - h, w, h + 5); } } Ciel(25, "#d98a78", 210, 5); Ciel(60, "#8d5a63", 150, 91);
        c.Fond = "#3b3f4d"; c.Rect(0, 555, 1280, 165); c.Fond = "#565b6c"; c.Rect(0, 555, 1280, 10); c.Fond = "#6d7387"; for (int i = 0; i < 9; i++) { double x = (i * 200 - t * 430) % 1800; if (x < -120) x += 1800; c.Rect(x, 655, 100, 8); }
        const double X = 570; double y = 598, rot = 0, air = 0;
        foreach (var (a, b) in sauts)
        {
            double x = X + (a - t) * 430; c.Fond = "#e9ddc8"; using (var p = new SKPathBuilder()) { p.MoveTo((float)(x - 190), 602); p.QuadTo(new((float)(x - 60), 600), new((float)(x + 5), 520)); p.LineTo((float)(x + 5), 602); using var q = p.Detach(); c.Chemin(q); } c.Fond = "#b3a48b"; c.Rect(x + 5, 520, 14, 82);
            if (t > a && t < b) { double p = (t - a) / (b - a); y = 598 - 78 * (1 - p) - 4 * 190 * p * (1 - p); rot = -.35 + p * .35 + Sin(p * PI) * -.25; air = Sin(p * PI); } else if (t > a - .42 && t <= a) { double p = (t - a + .42) / .42; y = 598 - 78 * p * p; rot = -.5 * p; }
        }
        c.Fond = "#0004"; c.Ovale(X, 612, 70 - air * 30, 9); c.Save(); c.Translate(X, y - 14); c.Rotate(rot); c.Rond = true;
        void L(string col, double w, params (double, double)[] p) { c.Trait = col; c.Epais = w; c.Ligne(p); } L("#ff6f4e", 9, (-68, -10), (-48, 0), (48, 0), (68, -10)); c.Fond = "#fff"; c.Ovale(-38, 9, 8, 8); c.Ovale(38, 9, 8, 8);
        double d = air * 26 + Sin(t * 7) * 3; var hanche = (-4.0, -78 + d); L("#1f3354", 20, (-34, -10), (-40, -46 + d / 2), hanche); L("#29447a", 20, (34, -10), (36, -50 + d / 2), hanche); L("#fff", 11, (-40, -8), (-24, -8)); L("#fff", 11, (28, -8), (46, -8));
        L("#167a7f", 15, (8, -126 + d), (-40, -120 + d - air * 30), (-66, -138 + d - air * 46)); L("#1fa3a3", 34, hanche, (8, -122 + d)); L("#1b8f92", 15, (10, -126 + d), (46, -108 + d), (70, -128 + d - air * 30));
        c.Fond = "#8a5434"; c.Ovale(18, -162 + d, 20, 20); c.Fond = "#ffd27a"; using (var p = new SKPathBuilder()) { p.AddArc(SKRect.Create(-3, (float)(-187 + d), 42, 42), 180, 180); using var q = p.Detach(); c.Chemin(q); } c.Rect(18, -170 + d, 34, 7); c.Restore();
    }, 1280, 720);
}
