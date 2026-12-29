using SkiaSharp;
namespace Zapcut;

/// Les commandes du canvas utilisées par le dessin actuel, au-dessus de Skia. Le dessin se recopie ainsi formule par formule.
public sealed class Cx(SKSurface surface) : IDisposable
{
    public readonly SKSurface Surface = surface; public readonly SKCanvas K = surface.Canvas; readonly SKPaint p = new() { IsAntialias = true }; readonly Stack<Etat> pile = new(); Etat e = new() { Alpha = 1, Op = SKBlendMode.SrcOver, Fond = Couleur("#000"), Trait = Couleur("#000"), Epais = 1 };
    struct Etat { public double Alpha, Epais; public SKBlendMode Op; public SKColorF Fond, Trait; public SKShader? Degrade; public bool Rond; }
    public static readonly SKSamplingOptions Lisse = new(SKFilterMode.Linear);

    public static SKColorF Couleur(string h)
    {
        if (h.Length <= 5) h = "#" + string.Concat(h.Skip(1).Select(x => $"{x}{x}")); uint v = Convert.ToUInt32(h[1..], 16); if (h.Length == 7) v = v << 8 | 255;
        return new((v >> 24) / 255f, (v >> 16 & 255) / 255f, (v >> 8 & 255) / 255f, (v & 255) / 255f);
    }
    /// rgba() : l'opacité est arrondie sur 255 comme dans l'original.
    public static SKColorF Couleur(string h, double a) { var c = Couleur(h); return c.WithAlpha((float)(Math.Floor(Math.Clamp(a, 0, 1) * 255 + .5) / 255)); }

    public double Alpha { get => e.Alpha; set { if (value is >= 0 and <= 1) e.Alpha = value; } }
    public SKBlendMode Op { set => e.Op = value; } public string Fond { set { e.Fond = Couleur(value); e.Degrade = null; } } public SKColorF FondF { set { e.Fond = value; e.Degrade = null; } } public string Trait { set => e.Trait = Couleur(value); }
    public double Epais { get => e.Epais; set { if (value > 0) e.Epais = value; } } public bool Rond { set => e.Rond = value; }
    public void Save() { K.Save(); pile.Push(e); } public void Restore() { K.Restore(); e = pile.Pop(); }
    public void Translate(double x, double y) => K.Translate((float)x, (float)y); public void Scale(double x, double y) => K.Scale((float)x, (float)y); public void Rotate(double r) => K.RotateRadians((float)r);
    public void Radial(double x, double y, double r0, double r1, params (double p, SKColorF c)[] st)
    {
        /* Skia veut un seul cercle : le petit rayon devient un décalage des étapes. */
        var c = new SKPoint((float)x, (float)y); var pos = st.Select(s => (float)((r0 + s.p * (r1 - r0)) / r1)).ToArray();
        Shader(SKShader.CreateRadialGradient(c, (float)r1, [.. st.Select(s => s.c)], SKColorSpace.CreateSrgb(), pos, SKShaderTileMode.Clamp));
    }
    public void Lineaire(double y0, double y1, params (double p, SKColorF c)[] st) => Shader(SKShader.CreateLinearGradient(new(0, (float)y0), new(0, (float)y1), [.. st.Select(s => s.c)], SKColorSpace.CreateSrgb(), [.. st.Select(s => (float)s.p)], SKShaderTileMode.Clamp));
    void Shader(SKShader s) { shaders.Add(s); e.Degrade = s; } readonly List<SKShader> shaders = [];

    SKPaint P(bool trait)
    {
        var c = trait ? e.Trait : e.Fond; p.Shader = trait ? null : e.Degrade; p.ColorF = p.Shader != null ? new(0, 0, 0, (float)e.Alpha) : c.WithAlpha((float)(c.Alpha * e.Alpha)); p.BlendMode = e.Op; p.ColorFilter = null;
        p.IsStroke = trait; p.StrokeWidth = (float)e.Epais; p.StrokeCap = e.Rond ? SKStrokeCap.Round : SKStrokeCap.Butt; p.StrokeJoin = e.Rond ? SKStrokeJoin.Round : SKStrokeJoin.Miter; p.StrokeMiter = 10; return p;
    }
    public void Rect(double x, double y, double w, double h) => K.DrawRect(new SKRect((float)Math.Min(x, x + w), (float)Math.Min(y, y + h), (float)Math.Max(x, x + w), (float)Math.Max(y, y + h)), P(false));
    public void Ovale(double x, double y, double rx, double ry, bool trait = false) => K.DrawOval((float)x, (float)y, (float)rx, (float)ry, P(trait));
    public void Chemin(SKPath c, bool trait = false) => K.DrawPath(c, P(trait));
    public void Coins(double x, double y, double w, double h, double r) => K.DrawRoundRect((float)x, (float)y, (float)w, (float)h, (float)r, (float)r, P(false));
    public void Ligne(params (double x, double y)[] l) { using var b = new SKPathBuilder(); b.MoveTo((float)l[0].x, (float)l[0].y); foreach (var (x, y) in l.Skip(1)) b.LineTo((float)x, (float)y); using var c = b.Detach(); Chemin(c, true); }
    public void Poly(bool trait, params (double x, double y)[] l) { using var b = new SKPathBuilder(); b.MoveTo((float)l[0].x, (float)l[0].y); foreach (var (x, y) in l.Skip(1)) b.LineTo((float)x, (float)y); b.Close(); using var c = b.Detach(); Chemin(c, trait); }
    public void Image(SKImage i, double x, double y, double w, double h, SKColorFilter? f = null) { var q = P(false); q.Shader = null; q.ColorF = new(0, 0, 0, (float)e.Alpha); q.ColorFilter = f; K.DrawImage(i, SKRect.Create((float)x, (float)y, (float)w, (float)h), Lisse, q); }
    public void Morceau(SKImage i, SKRect de, SKRect vers) { var q = P(false); q.Shader = null; q.ColorF = new(0, 0, 0, (float)e.Alpha); K.DrawImage(i, de, vers, Lisse, q); }
    public void Texte(Ecrit t, double x, double y, bool trait = false) => t.Dessiner(K, (float)x, (float)y, P(trait));
    /// Un calque : tout ce qui suit est fusionné d'un coup, avec le flou demandé, jusqu'au Restore() du canvas.
    public void Calque(SKImageFilter f) { var q = P(false); q.Shader = null; q.ColorF = new(0, 0, 0, (float)e.Alpha); q.ImageFilter = f; K.SaveLayer(q); q.ImageFilter = null; e.Alpha = 1; e.Op = SKBlendMode.SrcOver; }
    /// À appeler entre deux images : libère les dégradés.
    public void Fini() { foreach (var s in shaders) s.Dispose(); shaders.Clear(); e.Degrade = null; }
    public void Dispose() { Fini(); p.Dispose(); }
}
