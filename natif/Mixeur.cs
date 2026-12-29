using System.IO;
namespace Zapcut;

/// La table de mixage de app/index.html : une voie par piste, la musique qui baisse quand on parle, le volume général et le limiteur.
/// Le son sort par petits morceaux, dans l'ordre : l'aperçu et l'export passent par le même code.
public sealed class Mixeur : IDisposable
{
    const int Hz = LecteurSon.Hz, Bloc = 512; static readonly string[] Voies = ["V1", "V2", "V3", "A1", "A2", "FX", "M", "G"];
    /// Un extrait à jouer. Ouvrir prépare la lecture sur un autre fil, un peu avant son tour.
    sealed class Voix { public int Voie; public long Debut, Fin; public required Func<double, double> Gain; public required Func<Func<Span<float>, int>> Ouvrir; public Task<Func<Span<float>, int>>? Prete; public bool Finie; }
    /// Ce que veut la table de mixage. Remplacé d'un bloc : la lecture ne voit jamais un réglage à moitié changé.
    sealed record Reglages(float[] Vol, float[] Cote, double[] Grave, double[] Aigu, double[] Voix, double Reste);
    readonly Projet p; readonly List<Voix> voix = []; readonly Dictionary<string, Stack<LecteurSon>> libres = []; readonly List<LecteurSon> ouverts = []; readonly double depart, duree;
    readonly float[][] bus = [.. Voies.Select(_ => new float[Bloc * 2])]; readonly float[] tmp = new float[Bloc * 2], bloc = new float[Bloc * 2]; float[] vol, cote; volatile Reglages voulus = null!; readonly Chaine?[] chaines = new Chaine?[7]; readonly float[] pic = new float[5]; readonly Limiteur lim = new(); long pos; int suivante, reste; double baisse = 1;
    /// Le premier fichier dont le son n'a pas pu être lu, sinon null.
    public volatile string? Erreur;
    /// Le plus fort de chaque voie depuis la dernière lecture, pour les niveaux de la table de mixage.
    public readonly float[] Niveaux = new float[8];

    public Mixeur(Projet p, double depart = 0)
    {
        this.p = p; this.depart = depart; var S = p.S; duree = S.Duree; Regler(); (vol, cote) = (voulus.Vol, voulus.Cote); double s = 0;
        foreach (var c in S.Clips) { Extrait(c, s, 0); s += c.Duree; } foreach (var o in S.Over) Extrait(o, o.T!.Value, o.N == 2 ? 2 : 1); foreach (var o in S.Aud) Extrait(o, o.T!.Value, o.N == 2 ? 4 : 3);
        if (!S.Piste("FXh")) foreach (var f in S.Fx) foreach (var (type, t) in Bruits(f)) if (t >= depart - 1e-9 && t < duree) { double[] b = Son(type, f.Power, f.Seed); int i = 0; Ajouter(5, t, t + b.Length / (double)Hz, _ => 1, () => x => { int n = Math.Min(x.Length / 2, b.Length - i); for (int j = 0; j < n; j++) x[2 * j] = x[2 * j + 1] = (float)b[i + j]; i += n; return n * 2; }); }
        var m = S.Music switch { "aucune" => null, "perso" => p.Perso, _ => Path.Combine(AppContext.BaseDirectory, "musique", S.Music + ".flac") };
        /* Les musiques livrées sont rangées à la moitié de leur volume. */
        if (m != null) Ajouter(6, depart, duree, t => (S.Music == "perso" ? .7 : 1.4) * (duree - depart > .6 ? Math.Clamp((duree - t) / .5, 0, 1) : 1), () => Boucle(m));
        voix.Sort((a, b) => a.Debut.CompareTo(b.Debut)); Span<float> z = stackalloc float[Limiteur.Retard * 2]; Lire(z); /* le limiteur retarde de 6 ms : l'image et le son restent ensemble */
    }
    /// Reprend les volumes du projet. À appeler sur le fil de la fenêtre, même pendant la lecture.
    public void Regler()
    {
        var S = p.S; double M(string k) => S.Mix.GetValueOrDefault(k, 0); var sept = Voies[..7]; bool seul = sept.Any(k => M(k + "s") > 0);
        voulus = new([.. Voies.Select(k => k != "G" && (S.Piste(k + "m") || seul && M(k + "s") <= 0) ? 0 : (float)(k == "M" ? S.Mvol : S.Mix.GetValueOrDefault(k, 1)))], [.. sept.Select(k => (float)M(k + "p"))], [.. sept.Select(k => M(k + "b"))], [.. sept.Select(k => M(k + "a"))], [.. sept.Select(k => M(k + "v"))], S.Duck ? S.Mix.GetValueOrDefault("D", .25) : 1);
    }

    void Ajouter(int voie, double t, double fin, Func<double, double> gain, Func<Func<Span<float>, int>> ouvrir) { long a = (long)Math.Round((t - depart) * Hz), b = (long)Math.Round((fin - depart) * Hz); if (b > 0) voix.Add(new() { Voie = voie, Debut = Math.Max(0, a), Fin = b, Gain = gain, Ouvrir = ouvrir }); }
    void Extrait(Plan o, double t, int voie)
    {
        if (p.Src[o.Src] is not { Genre: "video" or "audio", Chemin: { } f } || o.Vol <= 0) return; double p0 = Math.Max(0, depart - t);
        Ajouter(voie, t, t + o.Duree, q => o.Vol * Math.Clamp(o.Fondu(q - t), 0, 1), () => { var l = Prendre(f); if (l == null) return _ => 0; l.Aller(o.In + p0 * o.Speed); Func<Span<float>, int> lire = Math.Abs(o.Speed - 1) < 1e-6 ? l.Lire : new Etireur(o.Speed, l.Lire).Lire; return b => { int n = lire(b); if (n < b.Length) Rendre(f, l); return n; }; });
    }
    Func<Span<float>, int> Boucle(string f)
    {
        var l = Prendre(f); if (l == null) return _ => 0; double d = l.Duree; l.Aller(d > 0 ? depart % d : 0);
        return b => { int n = 0, vides = 0; while (n < b.Length && vides < 2) { int k = l.Lire(b[n..]); n += k; if (n < b.Length) { l.Aller(0); vides = k == 0 ? vides + 1 : 0; } } return n; };
    }
    /* Un montage aux silences coupés rouvre sans cesse le même fichier : les lecteurs finis resservent. */
    LecteurSon? Prendre(string f)
    {
        lock (libres) if (libres.TryGetValue(f, out var s) && s.Count > 0) return s.Pop();
        try { var l = new LecteurSon(f); lock (libres) ouverts.Add(l); return l; } catch (PisteAbsente) { return null; } catch (IOException) { Erreur ??= Path.GetFileName(f); return null; }
    }
    void Rendre(string f, LecteurSon l) { lock (libres) { if (!libres.TryGetValue(f, out var s)) libres[f] = s = new(); s.Push(l); } }

    public void Lire(Span<float> b)
    {
        while (b.Length > 0) { if (reste == 0) { Morceau(); reste = bloc.Length; } int n = Math.Min(reste, b.Length); bloc.AsSpan(bloc.Length - reste, n).CopyTo(b); reste -= n; b = b[n..]; }
    }
    void Morceau()
    {
        foreach (var x in bus) Array.Clear(x); while (suivante < voix.Count && voix[suivante].Debut < pos + Hz * 3 / 2) { var v = voix[suivante++]; v.Prete = Task.Run(v.Ouvrir); actives.Add(v); }
        foreach (var v in actives)
        {
            if (v.Debut >= pos + Bloc) continue; int i = (int)Math.Max(0, v.Debut - pos), n = (int)Math.Min(Bloc, v.Fin - pos) - i; if (n <= 0) { v.Finie = true; continue; } var x = tmp.AsSpan(0, n * 2); int lu;
            try { lu = v.Prete!.GetAwaiter().GetResult()(x); } catch (IOException e) { Erreur ??= e.Message; lu = 0; }
            double t = depart + (pos + i) / (double)Hz, g = v.Gain(t), dg = (v.Gain(t + n / (double)Hz) - g) / n; var d = bus[v.Voie]; for (int j = 0; j < lu / 2; j++, g += dg) { d[2 * (i + j)] += (float)(x[2 * j] * g); d[2 * (i + j) + 1] += (float)(x[2 * j + 1] * g); }
            v.Finie = lu < x.Length || v.Fin <= pos + Bloc;
        }
        actives.RemoveAll(v => v.Finie); var but = voulus; bool parle = false; Array.Clear(bloc);
        for (int k = 0; k < 7; k++)
        {
            var d = bus[k]; if (chaines[k] != null || but.Grave[k] != 0 || but.Aigu[k] != 0 || but.Voix[k] != 0) (chaines[k] ??= new()).Passer(d, but.Grave[k], but.Aigu[k], but.Voix[k]); float g = vol[k], dg = (but.Vol[k] - g) / Bloc, m = 0; for (int j = 0; j < Bloc; j++, g += dg) { d[2 * j] *= g; d[2 * j + 1] *= g; m = Math.Max(m, Math.Abs(d[2 * j] + d[2 * j + 1]) / 2); }
            if (m > Niveaux[k]) Niveaux[k] = m; if (k < 5) { parle |= Math.Max(m, pic[k]) > .045; pic[k] = m; } if (k == 6) { double c = parle ? but.Reste : 1, e = 1 - Math.Exp(-1 / ((c < 1 ? .06 : .45) * Hz)); for (int j = 0; j < Bloc; j++) { baisse += (c - baisse) * e; d[2 * j] *= (float)baisse; d[2 * j + 1] *= (float)baisse; } }
            if (cote[k] != 0 || but.Cote[k] != 0) { float q = cote[k], dq = (but.Cote[k] - q) / Bloc; for (int j = 0; j < Bloc; j++, q += dq) { d[2 * j] *= Math.Min(1, 1 - q); d[2 * j + 1] *= Math.Min(1, 1 + q); } }
            for (int j = 0; j < d.Length; j++) bloc[j] += d[j];
        }
        { float g = vol[7], dg = (but.Vol[7] - g) / Bloc; for (int j = 0; j < Bloc; j++, g += dg) { bloc[2 * j] *= g; bloc[2 * j + 1] *= g; Niveaux[7] = Math.Max(Niveaux[7], Math.Abs(bloc[2 * j] + bloc[2 * j + 1]) / 2); } } (vol, cote) = (but.Vol, but.Cote); lim.Passer(bloc); pos += Bloc;
    }
    readonly List<Voix> actives = [];
    public void Dispose() { foreach (var v in actives) try { v.Prete?.Wait(); } catch (AggregateException) { } foreach (var l in ouverts) l.Dispose(); ouverts.Clear(); }

    /// Les bruits d'un effet et leur instant.
    static IEnumerable<(string, double)> Bruits(Fx f)
    { if (Catalogue.Fx[f.Type].Lib is not { } l) { yield return (f.Type, f.T); yield break; } foreach (var c in l.Couches) if (c.Type == "son") yield return (c.Son!, f.T + c.Debut * f.D); else if (c.Type == "effet") yield return (c.Effet!, f.T + c.Quand!.Value); }
    /// Un souffle filtré qui s'éteint : sfx() dans l'original, avec un hasard à graine.
    static double[] Son(string type, double force, double graine)
    {
        var (d, f, v) = type switch { "explosion" => (1.5, 260, .95), "eclair" => (.7, 3800, .6), "choc" => (.6, 420, .7), "secousse" => (.35, 200, .5), "glitch" => (.25, 6000, .2), "etincelles" => (.5, 7000, .16), _ => (0.0, 0, 0.0) };
        var r = new Random((int)(graine % int.MaxValue)); var o = new double[(int)(d * Hz)]; double x1 = 0, x2 = 0, y1 = 0, y2 = 0, b0 = 0, b1 = 0, a1 = 0, a2 = 0; v *= Math.Min(1, force);
        for (int i = 0; i < o.Length; i++)
        {
            /* Passe-bas Web Audio, Q de 1 dB. La fréquence descend de 6f à f, sans dépasser la moitié de l'échantillonnage. */
            if (i % 16 == 0) { double w = 2 * Math.PI * Math.Min(f * 6 * Math.Pow(1 / 6.0, Math.Min(1, i / (d * .4 * Hz))) / Hz, .5), al = Math.Sin(w) / (2 * Math.Pow(10, 1 / 20.0)), c = Math.Cos(w), a0 = 1 + al; b1 = (1 - c) / a0; b0 = b1 / 2; a1 = -2 * c / a0; a2 = (1 - al) / a0; }
            double x = (r.NextDouble() * 2 - 1) * Math.Pow(1 - i / (double)o.Length, 2.6), y = b0 * x + b1 * x1 + b0 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = x; y2 = y1; y1 = y; o[i] = y * v;
        }
        return o;
    }
}

/// Change la vitesse sans changer la voix (WSOLA) : des fenêtres de 20 ms se recouvrent, posées là où elles se ressemblent.
sealed class Etireur(double vitesse, Func<Span<float>, int> lire)
{
    const int Pas = 480, Cherche = 360; readonly List<float> src = []; long base0; double k; long avant = -1; readonly float[] queue = new float[Pas * 2], pret = new float[Pas * 2]; int reste; bool fini; long total = long.MaxValue; readonly float[] lu = new float[4096];
    public int Lire(Span<float> b)
    {
        int n = 0; while (n < b.Length) { if (reste == 0 && !Suite()) break; int q = Math.Min(reste, b.Length - n); pret.AsSpan(pret.Length - reste, q).CopyTo(b[n..]); reste -= q; n += q; } return n;
    }
    float V(long i, int c) { i = (i - base0) * 2 + c; return i >= 0 && i < src.Count ? src[(int)i] : 0; }
    float M(long i) => V(i, 0) + V(i, 1);
    bool Suite()
    {
        long vise = (long)Math.Round(k * Pas * vitesse); if (vise >= total) return false; k++;
        while (!fini && base0 + src.Count / 2 < Math.Max(vise, avant) + Cherche + Pas * 3) { int n = lire(lu); src.AddRange(lu.AsSpan(0, n)); if (n < lu.Length) { fini = true; total = base0 + src.Count / 2; } }
        long p = vise;
        if (avant >= 0)
        {
            /* On cherche la suite la plus proche de ce qui aurait dû venir : gros pas d'abord, puis au plus près. */
            long suite = avant + Pas; double Note(long q, int e) { double s = 0, w = 1e-9; for (int i = 0; i < Pas; i += e) { double x = M(q + i); s += x * M(suite + i); w += x * x; } return s / Math.Sqrt(w); }
            double top = double.MinValue; for (int d = -Cherche; d <= Cherche; d += 6) if (vise + d >= 0 && Note(vise + d, 4) is var s && s > top) { top = s; p = vise + d; } long c0 = p; top = double.MinValue; for (long q = Math.Max(0, c0 - 6); q <= c0 + 6; q++) if (Note(q, 1) is var s && s > top) { top = s; p = q; }
        }
        for (int i = 0; i < Pas; i++) { float w = avant < 0 ? 1 : (float)(.5 - .5 * Math.Cos(Math.PI * (i + .5) / Pas)), f = (float)(.5 + .5 * Math.Cos(Math.PI * (i + .5) / Pas)); for (int c = 0; c < 2; c++) { pret[2 * i + c] = queue[2 * i + c] + V(p + i, c) * w; queue[2 * i + c] = V(p + Pas + i, c) * f; } }
        avant = p; reste = pret.Length; long garde = Math.Min(avant, (long)(k * Pas * vitesse) - Cherche) - 8 - base0; if (garde > 8192) { src.RemoveRange(0, (int)garde * 2); base0 += garde; } return true;
    }
}

/// Le DynamicsCompressor de Chromium, avec les réglages de Zapcut (seuil -3 dB, rapport 20, 2 ms, 120 ms) : même volume que la version actuelle.
sealed class Limiteur
{
    public const int Retard = (int)(.006 * Hz); const int Hz = LecteurSon.Hz; static readonly double Seuil = Lin(-3), Sortie = Math.Pow(1 / Courbe(1), .6); readonly float[] file = new float[Retard * 2]; int i; double detecte = 1, gain = 1, attaque = -1;
    static double Lin(double db) => Math.Pow(10, db / 20); static double Db(double v) => 20 * Math.Log10(v); static double Courbe(double x) => x < Seuil ? x : Lin(-3 + (Db(x) + 3) / 20);
    static readonly double[] Relache = Zones(.12 * Hz);
    static double[] Zones(double r) { double a = r * .09, b = r * .16, c = r * .42, d = r * .98; return [a, -1.5788320352845888 * a + 2.3305837032074286 * b - .9141194204840429 * c + .1623677525612032 * d, .5334142869106424 * a - 1.272736789213631 * b + .9258856042207512 * c - .18656310191776226 * d, .08783463138207234 * a - .1694162967925622 * b + .08588057951595272 * c - .00429891410546283 * d, -.042416883008123074 * a + .1115693827987602 * b - .09764676325265872 * c + .028494263462021576 * d]; }
    public void Passer(Span<float> s)
    {
        for (int o = 0; o < s.Length; o += 64)
        {
            double vise = Math.Asin(Math.Clamp(detecte, 0, 1)) / (Math.PI / 2), taux; bool lache = vise > gain; double ecart = Db(gain / Math.Max(vise, 1e-12));
            if (lache) { attaque = -1; double x = .25 * (Math.Clamp(double.IsFinite(ecart) ? ecart : -1, -12, 0) + 12), y = Relache[0] + x * (Relache[1] + x * (Relache[2] + x * (Relache[3] + x * Relache[4]))); taux = Lin(5 / y); }
            else { if (double.IsFinite(ecart) && (attaque == -1 || attaque < ecart)) attaque = ecart; taux = 1 - Math.Pow(.25 / Math.Max(.5, attaque), 1 / (.002 * Hz)); }
            for (int j = o; j < Math.Min(o + 64, s.Length); j += 2)
            {
                double e = Math.Max(Math.Abs(s[j]), Math.Abs(s[j + 1])), at = e <= .0001 ? 1 : Courbe(e) / e, r = at > detecte ? Lin(Math.Max(2, -Db(at)) / (.0025 * Hz)) - 1 : 1; detecte = Math.Min(1, detecte + (at - detecte) * r);
                gain = lache ? Math.Min(1, gain * taux) : gain + (vise - gain) * taux; float g = (float)(Sortie * Math.Sin(Math.PI / 2 * gain)); (s[j], file[i]) = (file[i] * g, s[j]); (s[j + 1], file[i + 1]) = (file[i + 1] * g, s[j + 1]); i = (i + 2) % file.Length;
            }
        }
    }
}
