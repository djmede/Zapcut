using HarfBuzzSharp;
using SkiaSharp;
using SkiaSharp.HarfBuzz;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
namespace Zapcut;

/// Un texte mis en forme : espacement entre lettres, accents, emojis et autres écritures compris.
/// shortcut: un texte qui mélange deux sens de lecture sur une ligne garde l'ordre des morceaux, à revoir si l'arabe mêlé au français est demandé.
public sealed class Ecrit
{
    static SKTypeface Rubik(int n) => SKTypeface.FromFile(Path.Combine(AppContext.BaseDirectory, "polices", $"rubik-{n}.ttf")) ?? throw new IOException("Police Rubik absente. Réinstalle Zapcut.");
    public static readonly SKTypeface R500 = Rubik(500), R700 = Rubik(700), R900 = Rubik(900), Machine = SKTypeface.FromFamilyName("Consolas", SKFontStyle.Bold), Emoji = SKTypeface.FromFamilyName("Segoe UI Emoji");
    static readonly ConcurrentDictionary<(SKTypeface, int), SKTypeface> secours = new(); [ThreadStatic] static Dictionary<SKTypeface, Font>? formes;
    /* À l'échelle de la police : pas d'arrondi des largeurs. */
    static Font Forme(SKTypeface f) { formes ??= []; if (formes.TryGetValue(f, out var h)) return h; using var b = f.OpenStream(out int i).ToHarfBuzzBlob(); using var face = new Face(b, i); h = new(face); h.SetFunctionsOpenType(); return formes[f] = h; }
    /// textBaseline = middle : milieu de la lettre selon la table OS/2 de la police.
    static double Centre(SKTypeface f) { var t = f.GetTableData(0x4f532f32); if (t is not { Length: >= 72 }) return .3; double a = BinaryPrimitives.ReadInt16BigEndian(t.AsSpan(68)), d = -BinaryPrimitives.ReadInt16BigEndian(t.AsSpan(70)); return a + d > 0 ? (a - d) / (a + d) / 2 : .3; }
    readonly List<(SKTextBlob b, float x)> l = []; public readonly double Largeur; readonly float milieu;

    Ecrit(string s, SKTypeface f, float z)
    {
        using var fa = new SKFont(f, z); var morceaux = new List<(SKTypeface f, string s)>(); var g = StringInfo.GetTextElementEnumerator(s);
        while (g.MoveNext())
        {
            var t = g.GetTextElement(); int cp = char.IsSurrogate(t[0]) && t.Length < 2 ? 0xfffd : char.ConvertToUtf32(t, 0);
            var q = fa.ContainsGlyph(cp) ? f : secours.GetOrAdd((f, cp), k => SKFontManager.Default.MatchCharacter(null, f.FontStyle, null, cp) ?? f);
            if (morceaux.Count > 0 && (morceaux[^1].f == q || t == " ")) morceaux[^1] = (morceaux[^1].f, morceaux[^1].s + t); else morceaux.Add((q, t));
        }
        float x = 0; if (s.Any(c => c is >= '\u0590' and <= '\u08ff')) morceaux.Reverse();
        foreach (var (q, t) in morceaux)
        {
            using var font = new SKFont(q, z) { Subpixel = true, Edging = SKFontEdging.Antialias, Hinting = SKFontHinting.None }; using var tampon = new HarfBuzzSharp.Buffer(); tampon.AddUtf16(t); tampon.GuessSegmentProperties(); Forme(q).Shape(tampon);
            float u = z / q.UnitsPerEm, X = 0; var g2 = tampon.GetGlyphInfoSpan(); var pos = tampon.GetGlyphPositionSpan(); var ids = new ushort[g2.Length]; var pts = new SKPoint[g2.Length];
            for (int i = 0; i < ids.Length; i++) { ids[i] = (ushort)g2[i].Codepoint; pts[i] = new(X + pos[i].XOffset * u, -pos[i].YOffset * u); X += pos[i].XAdvance * u; }
            if (ids.Length > 0) { using var b = new SKTextBlobBuilder(); b.AddPositionedRun(ids, font, pts); l.Add((b.Build()!, x)); } x += X;
        }
        Largeur = x; milieu = (float)(Centre(f) * z);
    }
    /* Un même mot revient à chaque image : on garde les derniers. */
    static readonly ConcurrentDictionary<(string, SKTypeface, float), Ecrit> faits = new();
    public static Ecrit De(string s, SKTypeface f, double z) { if (faits.Count > 800) faits.Clear(); return faits.GetOrAdd((s, f, (float)z), k => new(k.Item1, k.Item2, k.Item3)); }
    public double Milieu => milieu;
    public void Dessiner(SKCanvas c, float x, float y, SKPaint p) { foreach (var (b, dx) in l) c.DrawText(b, x + dx, y, p); }
}
