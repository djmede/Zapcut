using System.Collections.Concurrent;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
namespace Zapcut;

/// Une valeur fixe, une courbe [[instant 0-1, valeur], ...] ou une plage [min, max].
[JsonConverter(typeof(Conv))]
public sealed class Valeur
{
    public double Fixe; public double[][]? Points; public (double min, double max)? Plage;
    public static implicit operator Valeur(double v) => new() { Fixe = v };

    public double A(double q)
    {
        var c = Points; if (c == null) return Fixe; if (q <= c[0][0]) return c[0][1];
        for (int i = 1; i < c.Length; i++) if (q <= c[i][0]) { double a = c[i - 1][0], x = c[i - 1][1], b = c[i][0], y = c[i][1]; return b > a ? x + (y - x) * (q - a) / (b - a) : y; }
        return c[^1][1];
    }
    public static Valeur Courbe(JsonElement v, double d, double a, double b)
    {
        if (v.ValueKind != JsonValueKind.Array) return v.Nb(d, a, b);
        var l = v.EnumerateArray().Take(24).ToList();
        var c = l.Count == 2 && v.GetArrayLength() == 2 && l[0].ValueKind == JsonValueKind.Number ? [[0, l[0].Nb(d, a, b)], [1, l[1].Nb(d, a, b)]]
            : l.Where(p => p.ValueKind == JsonValueKind.Array && p.GetArrayLength() == 2).Select(p => new[] { p[0].Nb(0, 0, 1), p[1].Nb(d, a, b) }).OrderBy(p => p[0]).ToArray();
        return c.Length > 0 ? new Valeur { Points = c } : d;
    }
    public static Valeur Entre(JsonElement v, double d0, double d1, double a, double b)
    {
        JsonElement I(int i) => v.GetArrayLength() > i ? v[i] : default;
        double x = d0, y = d1; if (v.ValueKind == JsonValueKind.Array) { x = I(0).Nb(d0, a, b); y = I(1).Nb(d1, a, b); } else if (v.ValueKind == JsonValueKind.Number) { x = v.Nb(d0, a, b); y = v.Nb(d1, a, b); }
        return new() { Plage = x <= y ? (x, y) : (y, x) };
    }
    sealed class Conv : JsonConverter<Valeur>
    {
        public override Valeur Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => throw new NotSupportedException("Une bibliothèque se lit avec Catalogue.");
        public override void Write(Utf8JsonWriter w, Valeur v, JsonSerializerOptions o) { if (v.Plage is { } p) JsonSerializer.Serialize(w, new[] { p.min, p.max }); else if (v.Points != null) JsonSerializer.Serialize(w, v.Points); else w.WriteNumberValue(v.Fixe); }
    }
}

public sealed class Couche
{
    public string Type { get; set; } = ""; public string Fusion { get; set; } = "normal"; public double Debut { get; set; } public double Fin { get; set; } = 1;
    public Valeur? Zoom { get; set; } public Valeur? Secousse { get; set; } public Valeur? Rotation { get; set; } public Valeur? Opacite { get; set; } public Valeur? X { get; set; } public Valeur? Y { get; set; }
    public Valeur? Rayon { get; set; } public Valeur? Epaisseur { get; set; } public Valeur? Taille { get; set; } public Valeur? Force { get; set; } public Valeur? Vitesse { get; set; } public Valeur? Vie { get; set; }
    public string? Couleur { get; set; } public string? Sens { get; set; } public string? Son { get; set; } public string? Effet { get; set; } public double? Quand { get; set; } public double? Duree { get; set; }
    public int? Nombre { get; set; } public string? Forme { get; set; } public string? Emoji { get; set; } public string[]? Couleurs { get; set; } public string? Depuis { get; set; }
    public double? Angle { get; set; } public double? Ouverture { get; set; } public double? Gravite { get; set; } public double? Tourne { get; set; } public double? Balance { get; set; } public bool? Rafale { get; set; }

    public static Couche? Lire(JsonElement c)
    {
        if (!c.Objet()) return null; JsonElement C(string k) => c.Champ(k); Valeur V(string k, double d, double a, double b) => Valeur.Courbe(C(k), d, a, b);
        var o = new Couche { Type = C("type").Texte() ?? "", Fusion = C("fusion").Parmi("normal", "lumiere", "ecran", "produit"), Debut = C("debut").Nb(0, 0, 1), Fin = C("fin").Nb(1, 0, 1) }; if (o.Fin <= o.Debut) o.Fin = 1;
        switch (o.Type)
        {
            case "camera": o.Zoom = V("zoom", 1, .3, 4); o.Secousse = V("secousse", 0, 0, 1); o.Rotation = V("rotation", 0, -360, 360); return o;
            case "couleur": o.Couleur = C("couleur").Coul("#ffffff"); o.Opacite = V("opacite", .5, 0, 1); return o;
            case "halo": o.Couleur = C("couleur").Coul("#ffffff"); o.X = C("x").Nul() ? null : V("x", .5, -1, 2); o.Y = C("y").Nul() ? null : V("y", .5, -1, 2); o.Rayon = V("rayon", .4, 0, 2); o.Opacite = V("opacite", 1, 0, 1); return o;
            case "anneau": o.Couleur = C("couleur").Coul("#ffffff"); o.Rayon = V("rayon", .3, 0, 2); o.Epaisseur = V("epaisseur", 10, 0, 200); o.Opacite = V("opacite", 1, 0, 1); return o;
            case "barres": o.Couleur = C("couleur").Coul("#000000"); o.Taille = V("taille", .1, 0, .5); o.Sens = C("sens").Parmi("horizontal", "vertical"); return o;
            case "vignette": o.Couleur = C("couleur").Coul("#000000"); o.Opacite = V("opacite", .7, 0, 1); o.Rayon = V("rayon", .45, .05, 2); return o;
            case "decalage": o.Force = V("force", 10, 0, 80); return o;
            case "son": o.Son = C("son").Parmi("", "explosion", "eclair", "choc", "secousse", "glitch", "etincelles"); return o.Son == "" ? null : o;
            case "effet":
                o.Effet = C("effet").Parmi("", Catalogue.Origine); if (o.Effet == "") return null;
                o.Quand = C("quand").Nb(0, 0, 30); o.Duree = C("duree").Nb(1, .1, 30); o.Force = C("force").Nb(1, .2, 2); o.X = C("x").Nb(.5, 0, 1); o.Y = C("y").Nb(.6, 0, 1); return o;
            case "particules":
                o.Nombre = (int)Math.Floor(C("nombre").Nb(60, 1, 400) + .5); o.Forme = C("forme").Parmi("rond", "carre", "trait", "etoile", "coeur", "halo", "bulle", "petale", "eclat", "trainee"); o.Emoji = C("emoji").Mot("", 8);
                o.Couleurs = [.. C("couleurs").Liste().Take(8).Select(x => x.Coul("")).Where(x => x != "")]; o.Depuis = C("depuis").Parmi("point", "haut", "bas", "partout", "cotes");
                o.Angle = C("angle").Nb(-90, -360, 360); o.Ouverture = C("ouverture").Nb(60, 0, 360); o.Vitesse = Valeur.Entre(C("vitesse"), 100, 400, 0, 3000); o.Gravite = C("gravite").Nb(0, -3000, 3000); o.Taille = Valeur.Entre(C("taille"), 10, 30, 1, 300); o.Vie = Valeur.Entre(C("vie"), 1, 2, .05, 20);
                o.Tourne = C("tourne").Nb(0, -1440, 1440); o.Balance = C("balance").Nb(0, 0, 300); o.Opacite = V("opacite", 1, 0, 1); o.Rafale = C("rafale").Vrai(); return o;
            default: return null;
        }
    }
}

public sealed class EffetLib
{
    public string Id { get; set; } = ""; public string Nom { get; set; } = ""; public double Duree { get; set; } public double Apercu { get; set; } public bool Place { get; set; } public List<Couche> Couches { get; set; } = [];
    public static EffetLib? Lire(JsonElement e)
    {
        if (!e.Objet()) return null; int reste = 700; var l = new List<Couche>();
        foreach (var x in e.Champ("couches").Liste().Take(16)) { var c = Couche.Lire(x); if (c == null) continue; if (c.Type == "particules") { c.Nombre = Math.Min(c.Nombre!.Value, reste); if (c.Nombre <= 0) continue; reste -= c.Nombre.Value; } l.Add(c); }
        return l.Count == 0 ? null : new() { Id = Catalogue.Slug(e.Champ("id")), Nom = e.Champ("nom").Mot("Effet", 32), Duree = e.Champ("duree").Nb(2, .1, 30), Apercu = e.Champ("apercu").Nb(.5, 0, 1), Place = e.Champ("place").Vrai(), Couches = l };
    }
}

/// Un effet utilisable. Lib est vide pour les 14 effets d'origine, dessinés par le code.
public sealed record Modele(string Nom, double Duree, double Vignette, bool Place, EffetLib? Lib = null);
public sealed record Bibliotheque(string Id, string Nom, string Auteur, string Licence, List<string> Cles, int Ignores);

public static partial class Catalogue
{
    public static readonly string[] Origine = ["explosion", "eclair", "choc", "zoom", "secousse", "flash", "glitch", "vitesse", "etincelles", "confettis", "neige", "fumee", "vhs", "fondu"];
    public static readonly ConcurrentDictionary<string, Modele> Fx = new(new Dictionary<string, Modele> {
        ["explosion"] = new("Explosion", 1.9, .3, true), ["eclair"] = new("Éclair", .7, .12, true), ["choc"] = new("Onde de choc", .8, .3, true), ["zoom"] = new("Zoom", 1, .5, true), ["secousse"] = new("Secousse", .7, .1, false), ["flash"] = new("Flash", .4, .1, false), ["glitch"] = new("Glitch", .7, .2, false),
        ["vitesse"] = new("Vitesse", 1.2, .5, false), ["etincelles"] = new("Étincelles", 1.4, .45, true), ["confettis"] = new("Confettis", 2.5, .9, false), ["neige"] = new("Neige", 4, 2, false), ["fumee"] = new("Fumée", 3, 1.4, false), ["vhs"] = new("Vieille cassette", 3, 1, false), ["fondu"] = new("Fondu au noir", 1, .32, false) });
    public static readonly List<Bibliotheque> Libs = []; /* dans l'ordre d'ajout, seulement depuis la fenêtre */
    [GeneratedRegex("^[a-z0-9-]{1,40}\\z")] private static partial Regex Simple();
    [GeneratedRegex("^x:[a-z0-9-]{1,40}/[a-z0-9-]{1,40}\\z")] private static partial Regex Cle();
    public static string Slug(JsonElement e) => e.Texte() is { } s && Simple().IsMatch(s) ? s : "";
    public static void Poser(string cle, EffetLib e) => Fx[cle] = new(e.Nom, e.Duree, e.Duree * e.Apercu, e.Place, e);

    /// Effets emportés par un projet : ils ne remplacent jamais un effet déjà présent.
    public static void Emporter(JsonElement fxd)
    { if (fxd.Objet()) foreach (var p in fxd.EnumerateObject().Take(200)) if (Cle().IsMatch(p.Name) && !Fx.ContainsKey(p.Name) && EffetLib.Lire(p.Value) is { } e) Poser(p.Name, e); }

    public static Bibliotheque Ajouter(JsonElement j)
    {
        if (j.Champ("effets").ValueKind != JsonValueKind.Array) throw new IOException("Ce fichier n'est pas une bibliothèque d'effets Zapcut.");
        var id = Slug(j.Champ("id")); if (id == "") throw new IOException("Il manque un identifiant simple, par exemple \"id\": \"mes-effets\".");
        var cles = new List<string>(); int ko = 0;
        foreach (var b in j.Champ("effets").Liste().Take(100)) { var e = EffetLib.Lire(b); if (e == null || e.Id == "" || cles.Contains($"x:{id}/{e.Id}")) { ko++; continue; } Poser($"x:{id}/{e.Id}", e); cles.Add($"x:{id}/{e.Id}"); }
        if (cles.Count == 0) throw new IOException("Aucun effet utilisable dans cette bibliothèque.");
        var l = new Bibliotheque(id, j.Champ("nom").Mot(id, 40), j.Champ("auteur").Mot("", 40), j.Champ("licence").Mot("", 90), cles, ko); int i = Libs.FindIndex(x => x.Id == id); if (i < 0) Libs.Add(l); else Libs[i] = l; return l;
    }
    public static void Base() { using var d = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "effets", "base.json"))); Ajouter(d.RootElement); }
}
