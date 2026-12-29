namespace Zapcut;

/// Les réglages de son d'une piste de la table de mixage : graves, aigus et voix claire. À zéro, le son passe sans être touché.
sealed class Chaine
{
    /// Un filtre du second ordre (formules RBJ), une mémoire par oreille.
    sealed class Filtre
    {
        double b0 = 1, b1, b2, a1, a2; readonly double[] m = new double[4];
        public void Regler(char genre, double f, double db)
        {
            double w = 2 * Math.PI * f / LecteurSon.Hz, c = Math.Cos(w), A = Math.Pow(10, db / 40), al = Math.Sin(w) / Math.Sqrt(2), r = 2 * Math.Sqrt(A) * al, a0;
            (b0, b1, b2, a0, a1, a2) = genre switch
            {
                'g' => (A * (A + 1 - (A - 1) * c + r), 2 * A * (A - 1 - (A + 1) * c), A * (A + 1 - (A - 1) * c - r), A + 1 + (A - 1) * c + r, -2 * (A - 1 + (A + 1) * c), A + 1 + (A - 1) * c - r),
                'a' => (A * (A + 1 + (A - 1) * c + r), -2 * A * (A - 1 + (A + 1) * c), A * (A + 1 + (A - 1) * c - r), A + 1 - (A - 1) * c + r, 2 * (A - 1 - (A + 1) * c), A + 1 - (A - 1) * c - r),
                'p' => (1 + al * A, -2 * c, 1 - al * A, 1 + al / A, -2 * c, 1 - al / A),
                _ => ((1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + al, -2 * c, 1 - al)
            };
            b0 /= a0; b1 /= a0; b2 /= a0; a1 /= a0; a2 /= a0;
        }
        public float Passer(float x, int c) { double y = b0 * x + m[c]; m[c] = b1 * x - a1 * y + m[c + 2]; m[c + 2] = b2 * x - a2 * y; return (float)y; }
    }
    readonly Filtre grave = new(), aigu = new(), souffle = new(), presence = new(); double g, a, voix, env;
    public Chaine() { souffle.Regler('h', 90, 0); presence.Regler('p', 3000, 3); }
    /// Un curseur bougé pendant la lecture avance d'au plus 1 dB par morceau (10 ms) : pas de clic.
    public void Passer(float[] d, double veutG, double veutA, double veutVoix)
    {
        if (g != veutG) grave.Regler('g', 150, g += Math.Clamp(veutG - g, -1, 1)); if (a != veutA) aigu.Regler('a', 5000, a += Math.Clamp(veutA - a, -1, 1));
        if (g != 0 || a != 0) for (int i = 0; i < d.Length; i++) d[i] = aigu.Passer(grave.Passer(d[i], i & 1), i & 1);
        double pas = Math.Clamp(veutVoix - voix, -.1, .1) / (d.Length / 2); if (voix == 0 && pas == 0) return;
        /* Voix claire : sans grondement, un peu de présence, puis un compresseur (-22 dB, 3 pour 1) qui remonte ce qui est dit doucement. */
        for (int i = 0; i < d.Length; i += 2)
        {
            float l = presence.Passer(souffle.Passer(d[i], 0), 0), r = presence.Passer(souffle.Passer(d[i + 1], 1), 1); double e = Math.Max(Math.Abs(l), Math.Abs(r)); env += (e - env) * (e > env ? .0042 : .00017);
            double k = 1.78 * (env > .0794 ? Math.Pow(env / .0794, -2 / 3.0) : 1); voix += pas; d[i] += (float)((l * k - d[i]) * voix); d[i + 1] += (float)((r * k - d[i + 1]) * voix);
        }
        if (Math.Abs(voix - veutVoix) < 1e-6) voix = veutVoix;
    }
}
