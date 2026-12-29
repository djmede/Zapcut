using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
namespace Zapcut;

public sealed class Cle { public double P { get; set; } public double X { get; set; } = .5; public double Y { get; set; } = .5; public double Z { get; set; } = 1; public double R { get; set; } public double O { get; set; } = 1; }

/// Position, échelle, rotation et opacité, avec ou sans images clés.
public abstract class Posable
{
    static long suivant; public double Id { get; set; } = Interlocked.Increment(ref suivant);
    public double X { get; set; } = .5; public double Y { get; set; } = .5; public double Z { get; set; } = 1; public double R { get; set; } public double Op { get; set; } = 1; public List<Cle> Kf { get; set; } = [];
    public Cle Tr(double p)
    {
        if (Kf.Count == 0) return new() { X = X, Y = Y, Z = Z, R = R, O = Op }; if (p <= Kf[0].P) return Kf[0]; if (p >= Kf[^1].P) return Kf[^1];
        int i = Kf.FindIndex(q => q.P > p); Cle a = Kf[i - 1], b = Kf[i]; double u = (p - a.P) / (b.P - a.P); u = u * u * (3 - 2 * u); double M(double x, double y) => x + (y - x) * u;
        return new() { X = M(a.X, b.X), Y = M(a.Y, b.Y), Z = M(a.Z, b.Z), R = M(a.R, b.R), O = M(a.O, b.O) };
    }
}
/// Un plan de V1 (sans t : collé au précédent), une incrustation V2/V3 ou un son A1/A2 (avec t et n).
public sealed class Plan : Posable
{
    public string Src { get; set; } = ""; public double? T { get; set; } public double In { get; set; } public double Out { get; set; } public double Speed { get; set; } = 1; public double Vol { get; set; } = 1; public int? N { get; set; } public string? Bm { get; set; } public string? Fit { get; set; }
    public double Lu { get; set; } = 1; public double Co { get; set; } = 1; public double Sa { get; set; } = 1; public double Fl { get; set; } public double Fi { get; set; } public double Fo { get; set; } public string Shape { get; set; } = ""; public int Rot { get; set; } public bool Flip { get; set; }
    [JsonIgnore] public double Duree => (Out - In) / Speed;
    public double Fondu(double p) => Math.Min(1, Math.Min(Fi > 0 ? p / Fi : 1, Fo > 0 ? (Duree - p) / Fo : 1));
}
public sealed class Fx { public double Id { get; set; } public double Seed { get; set; } public string Type { get; set; } = ""; public double T { get; set; } public double D { get; set; } public double Power { get; set; } = 1; public int Tr { get; set; } public double X { get; set; } = .5; public double Y { get; set; } = .6; }
[JsonConverter(typeof(Conv))]
public sealed record MotDit(double Debut, double Fin, string Mot)
{
    sealed class Conv : JsonConverter<MotDit>
    {
        public override MotDit Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) { var e = JsonElement.ParseValue(ref r); return new(e[0].GetDouble(), e[1].GetDouble(), e[2].GetString()!); }
        public override void Write(Utf8JsonWriter w, MotDit m, JsonSerializerOptions o) { w.WriteStartArray(); w.WriteNumberValue(m.Debut); w.WriteNumberValue(m.Fin); w.WriteStringValue(m.Mot); w.WriteEndArray(); }
    }
}
public sealed class Titre : Posable { public List<MotDit>? Mots { get; set; } public string Text { get; set; } = ""; public double T { get; set; } public double D { get; set; } public string Style { get; set; } = "impact"; public double Size { get; set; } = 1; public string Color { get; set; } = "#ffffff"; }
public sealed class StyleSub { public string Style { get; set; } = "surligne"; public string Color { get; set; } = "#ffd27a"; public double Size { get; set; } = 1; public double Y { get; set; } = .78; public bool Maj { get; set; } public bool Long { get; set; } }

/// L'objet S de app/index.html, avec les mêmes noms : le fichier s'ouvre dans les deux versions.
public sealed class Montage
{
    public string Ratio { get; set; } = "16:9"; public string Look { get; set; } = "aucun"; public string Music { get; set; } = "aucune"; public double Mvol { get; set; } = .6; public bool Duck { get; set; } public bool Hd { get; set; }
    public List<Plan> Clips { get; set; } = []; public List<Plan> Over { get; set; } = []; public List<Plan> Aud { get; set; } = []; public List<Fx> Fx { get; set; } = []; public List<Titre> Texts { get; set; } = []; public StyleSub Sub { get; set; } = new();
    public Dictionary<string, int> Trk { get; set; } = []; public Dictionary<string, double> Mix { get; set; } = []; public List<double>? Marques { get; set; }
    public bool Piste(string k) => Trk.GetValueOrDefault(k) != 0;
    [JsonIgnore] public double Duree => new[] { Clips.Sum(c => c.Duree) }.Concat(Over.Concat(Aud).Select(o => o.T!.Value + o.Duree)).Max();
    [JsonIgnore] public (int L, int H) Taille { get { var (l, h) = Ratio switch { "9:16" => (720, 1280), "1:1" => (900, 900), _ => (1280, 720) }; return Hd ? (l * 3 / 2, h * 3 / 2) : (l, h); } }
    public (Plan c, double s)? A(double t) { double s = 0; for (int i = 0; i < Clips.Count; i++) { double l = Clips[i].Duree; if (t < s + l || i == Clips.Count - 1 && t < s + l + .002) return (Clips[i], s); s += l; } return null; }
}
public sealed record Source(string Genre, double Duree, string? Nom = null, string? Chemin = null, bool SonSeul = false, double Forme = 0);

public sealed partial class Projet
{
    public Montage S = new(); public Dictionary<string, Source> Src = new() { ["demo"] = Exemple }; public string? Perso; public List<string> Perdus = [];
    /// La source « demo » : la vidéo d'exemple une fois lancé, sinon la petite scène dessinée.
    public static Source Exemple = new("demo", 8, "Exemple");
    /// Le montage du premier lancement.
    public static Projet Depart() => new() { S = new() { Music = "energie", Clips = [new() { Src = "demo", Out = 2.6 }, new() { Src = "demo", In = 2.6, Out = 3.3, Speed = .4 }, new() { Src = "demo", In = 3.3, Out = 8 }], Fx = [new() { Id = new Titre().Id, Seed = 11, Type = "zoom", T = 2.4, D = 1.7, Power = .7, X = .45, Y = .4 }, new() { Id = new Titre().Id, Seed = 12, Type = "explosion", T = 4.5, D = 1.9, X = .24, Y = .76 }, new() { Id = new Titre().Id, Seed = 13, Type = "eclair", T = 7.1, D = .7, X = .72, Y = .74 }], Texts = [new() { Text = "PLEIN GAZ", T = 2.8, D = 1.6, Y = .2, Color = "#ffd27a" }] } };
    [GeneratedRegex("^s[0-9]+\\z")] private static partial Regex CleSrc();
    static readonly string[] Pistes = ["Th", "FXh", "V1h", "V2h", "V3h", "V1m", "V2m", "V3m", "A1m", "A2m", "Mm", "FXm"], Voies = ["V1", "V2", "V3", "A1", "A2", "FX", "G"];
    /// Les réglages de la table de mixage, avec leurs bornes : volume, côté (p), graves (b), aigus (a), voix claire (v), seul (s), et ce qui reste de la musique quand on parle (D).
    static readonly (string k, double normal, double min, double max)[] Mixage = [.. Voies.Select(k => (k, 1.0, 0.0, 1.5)), .. Voies.Where(k => k != "G").Append("M").SelectMany(k => new[] { (k + "p", 0.0, -1.0, 1.0), (k + "b", 0, -12, 12), (k + "a", 0, -12, 12), (k + "v", 0, 0, 1), (k + "s", 0, 0, 1) }), ("D", .25, 0, .8)];

    /// Ouvre un projet. « reseau » demande l'accord avant de toucher un fichier d'un autre ordinateur ; null si la personne refuse.
    public static Projet? Ouvrir(string fichier, Func<IReadOnlyList<string>, bool> reseau)
    {
        JsonDocument d; try { d = JsonDocument.Parse(File.ReadAllBytes(fichier).AsMemory() is var m && m.Span.StartsWith("\uFEFF"u8) ? m[3..] : m); } catch (JsonException) { throw new IOException("Ce fichier n'est pas un projet Zapcut."); }
        using (d)
        {
            var p = d.RootElement; if (!p.Champ("S").Vrai() || !p.Champ("src").Objet()) throw new IOException("Ce fichier n'est pas un projet Zapcut.");
            var loin = p.Champ("src").EnumerateObject().Select(x => x.Value.Champ("path").Texte()).Append(p.Champ("perso").Champ("path").Texte()).OfType<string>().Where(x => x.Length > 1 && x[0] is '\\' or '/' && x[1] is '\\' or '/').Distinct().ToList();
            return loin.Count > 0 && !reseau(loin) ? null : Lire(p, Medias.Examiner);
        }
    }
    public static Projet Lire(JsonElement p, Func<string, string, bool, Source?> examiner)
    {
        var r = new Projet(); Catalogue.Emporter(p.Champ("fxd"));
        foreach (var x in p.Champ("src").EnumerateObject().Take(500))
        {
            var nom = x.Value.Champ("name").Texte() ?? x.Name; var s = CleSrc().IsMatch(x.Name) ? examiner(x.Value.Champ("path").Texte() ?? "", x.Name, x.Value.Champ("as").Texte() == "audio") : null;
            if (s != null) r.Src[x.Name] = s with { Nom = nom }; else r.Perdus.Add(nom);
        }
        if (p.Champ("perso").Champ("path").Texte() is { } m && examiner(m, "perso", true) is { Genre: "audio" }) r.Perso = m;
        r.S = Valider(p.Champ("S"), r.Src, r.Perso != null); return r;
    }

    /// restore() : chaque champ est vérifié et borné. Tout nouveau champ doit passer ici.
    internal static Montage Valider(JsonElement o, Dictionary<string, Source> src, bool perso)
    {
        List<Cle> Kfs(JsonElement k) => [.. k.Liste().Take(200).Select(q => new Cle { P = q.Champ("p").Num(0, 0, 1e5), X = q.Champ("x").Num(.5, -3, 3), Y = q.Champ("y").Num(.5, -3, 3), Z = q.Champ("z").Num(1, .01, 20), R = q.Champ("r").Num(0, -3600, 3600), O = q.Champ("o").Num(1, 0, 1) }).OrderBy(q => q.P)];
        void Pose(Posable q, JsonElement c) { q.X = c.Champ("x").Num(.5, -3, 3); q.Y = c.Champ("y").Num(.5, -3, 3); q.Z = c.Champ("z").Num(1, .01, 20); q.R = c.Champ("r").Num(0, -3600, 3600); q.Op = c.Champ("op").Num(1, 0, 1); q.Kf = Kfs(c.Champ("kf")); }
        Source? De(JsonElement c) => c.Champ("src").Texte() is { } k ? src.GetValueOrDefault(k) : null;
        Plan P(JsonElement c, double D)
        {
            double i = c.Champ("in").Num(0, 0, D - .1); var q = new Plan { Src = c.Champ("src").Texte()!, In = i, Out = c.Champ("out").Num(i + 1, i + .1, D), Speed = c.Champ("speed").Num(1, .25, 4), Lu = c.Champ("lu").Num(1, 0, 4), Co = c.Champ("co").Num(1, 0, 4), Sa = c.Champ("sa").Num(1, 0, 4), Fl = c.Champ("fl").Num(0, 0, 60),
                Fi = c.Champ("fi").Num(0, 0, 60), Fo = c.Champ("fo").Num(0, 0, 60), Shape = c.Champ("shape").Parmi("", "rond", "arrondi"), Rot = (int)Math.Floor(c.Champ("rot").Num(0, 0, 3) + .5), Flip = c.Champ("flip").Vrai() };
            Pose(q, c); return q;
        }
        List<Plan> Ext(string k, bool son) => [.. o.Champ(k).Liste().Where(c => De(c) is { } m && m.Genre == "audio" == son).Select(c => { var m = De(c)!; var q = P(c, m.Genre == "image" ? 600 : m.Duree); q.T = c.Champ("t").Num(0, 0, 1e5); if (son) q.Speed = 1; q.Vol = c.Champ("vol").Num(1, 0, 1.5); q.N = c.Champ("n").Nb(1, 1, 2) == 2 && c.Champ("n").GetDouble() == 2 ? 2 : 1; q.Bm = c.Champ("bm").Parmi("", "ecran", "produit"); return q; })];
        string? T(JsonElement x) => x.ValueKind switch { JsonValueKind.String => x.Texte(), JsonValueKind.Number => x.GetDouble().ToString("R", System.Globalization.CultureInfo.InvariantCulture).Replace('E', 'e'), JsonValueKind.True => "true", JsonValueKind.Object => "[object Object]", _ => null };
        JsonElement sub = o.Champ("sub"), mix = o.Champ("mix"), trk = o.Champ("trk"); var mu = o.Champ("music").Parmi("aucune", "energie", "calme", "suspense", "perso");
        return new()
        {
            Over = Ext("over", false), Aud = Ext("aud", true), Trk = Pistes.ToDictionary(k => k, k => trk.Champ(k).Vrai() ? 1 : 0), Hd = o.Champ("hd").Vrai(), Ratio = o.Champ("ratio").Parmi("16:9", "9:16", "1:1"), Look = o.Champ("look").Parmi("aucun", "cinema", "chaud", "froid", "nb", "retro"),
            Music = mu == "perso" && !perso ? "aucune" : mu, Mvol = o.Champ("mvol").Num(.6, 0, 1.5), Duck = o.Champ("duck").Vrai(), Mix = Mixage.Where(r => mix.Champ(r.k).ValueKind != JsonValueKind.Undefined).ToDictionary(r => r.k, r => mix.Champ(r.k).Num(r.normal, r.min, r.max)),
            Marques = o.Champ("marques").Liste().Take(500).Select(m => m.Num(-1, -1, 1e5)).Where(m => m >= 0).Order().ToList() is { Count: > 0 } ma ? ma : null,
            Clips = [.. o.Champ("clips").Liste().Where(c => De(c) is { Genre: not "audio" }).Select(c => { var q = P(c, De(c)!.Duree); q.Vol = c.Champ("vol").Num(1, 0, 1); q.Fit = c.Champ("fit").Parmi("", "entier"); return q; })],
            Fx = [.. o.Champ("fx").Liste().Where(f => f.Champ("type").Texte() is { } k && Catalogue.Fx.ContainsKey(k)).Select(f => new Fx { Id = new Titre().Id, Seed = (f.Champ("seed").Vrai() ? f.Champ("seed") : f.Champ("id")).Num(1, 1, 1e12), Type = f.Champ("type").Texte()!, T = f.Champ("t").Num(0, 0, 1e5), D = f.Champ("d").Num(1, .1, 1e5), Power = f.Champ("power").Num(1, .2, 2), Tr = f.Champ("tr").Vrai() ? 1 : 0, X = f.Champ("x").Num(.5, 0, 1), Y = f.Champ("y").Num(.6, 0, 1) })],
            Sub = new() { Style = sub.Champ("style").Parmi("surligne", "boite", "mot", "simple"), Color = sub.Champ("color").Coul("#ffd27a"), Size = sub.Champ("size").Num(1, .4, 2), Y = sub.Champ("y").Num(.78, .05, .95), Maj = sub.Champ("maj").Vrai(), Long = sub.Champ("long").Vrai() },
            Texts = [.. o.Champ("texts").Liste().Where(x => x.Champ("text").Vrai() && T(x.Champ("text")) != null).Select(x => { var s = T(x.Champ("text"))!; var q = new Titre { Mots = x.Champ("mots").ValueKind == JsonValueKind.Array ? [.. x.Champ("mots").Liste().Take(40).Where(m => m.ValueKind == JsonValueKind.Array).Select(m => { var l = m.EnumerateArray().Take(3).ToList(); JsonElement I(int i) => l.Count > i ? l[i] : default; return new MotDit(I(0).Num(0, 0, 60), I(1).Num(0, 0, 60), I(2).Mot("…", 40)); })] : null,
                Text = s.Length > 140 ? s[..140] : s, T = x.Champ("t").Num(0, 0, 1e5), D = x.Champ("d").Num(2, .3, 1e5), Style = x.Champ("style").Parmi("impact", "doux", "machine", "secoue"), Size = x.Champ("size").Num(1, .4, 2), Color = x.Champ("color").Coul("#ffffff") }; Pose(q, x); q.X = x.Champ("x").Num(.5, 0, 1); q.Y = x.Champ("y").Num(.5, 0, 1); return q; })],
        };
    }

    public string Ecrire() => JsonSerializer.Serialize(new Dictionary<string, object?> { ["v"] = 1, ["S"] = S,
        ["fxd"] = S.Fx.Select(f => f.Type).Distinct().Where(k => Catalogue.Fx[k].Lib != null).ToDictionary(k => k, k => Catalogue.Fx[k].Lib),
        ["src"] = Src.Where(x => x.Key != "demo").ToDictionary(x => x.Key, x => new { name = x.Value.Nom, path = x.Value.Chemin, @as = x.Value.SonSeul || x.Value.Genre == "audio" ? "audio" : null }), ["perso"] = Perso == null ? null : new { path = Perso } }, Json.Options);
    /// Écrit à côté puis remplace : une coupure de courant n'abîme pas le projet.
    public void Enregistrer(string fichier) { File.WriteAllText(fichier + ".tmp", Ecrire()); File.Move(fichier + ".tmp", fichier, true); }
}
