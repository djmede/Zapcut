using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace Zapcut;

/// Les bibliothèques d'effets de la personne : de simples réglages, relus et bornés par Catalogue. Jamais de code.
static class Bibliotheques
{
    public const int Max = 1 << 20; public const string Lourde = "Cette bibliothèque est trop lourde (1 Mo maximum)."; static string Dossier => Path.Combine(Fenetre.Dossier, "effets"); static string Fichier(string id) => Path.Combine(Dossier, $"x-{id}.json");
    /// Celles gardées sur ce PC. Un fichier abîmé est ignoré.
    public static void Charger() { if (Directory.Exists(Dossier)) foreach (var f in Directory.GetFiles(Dossier, "x-*.json").Order(StringComparer.Ordinal).Take(60)) try { Lire(Texte(f)); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } }
    public static string Texte(string f) => new FileInfo(f).Length > Max ? throw new IOException(Lourde) : File.ReadAllText(f);
    static Bibliotheque Lire(string s)
    {
        if (s.Length > Max) throw new IOException(Lourde); JsonDocument d; try { d = JsonDocument.Parse(s.TrimStart('\uFEFF')); } catch (JsonException) { throw new IOException("Ce fichier n'est pas lisible. Vérifie les virgules et les guillemets."); }
        using (d) return d.RootElement.Champ("id").Texte() == "zapcut" ? throw new IOException("Ce nom est réservé.") : Catalogue.Ajouter(d.RootElement);
    }
    /// Ajoute une bibliothèque et en garde une copie nettoyée. Rend le message à montrer.
    public static string Ajouter(string s) { var l = Lire(s); Directory.CreateDirectory(Dossier); var f = Fichier(l.Id); File.WriteAllText(f + ".tmp", Ecrire(l)); File.Move(f + ".tmp", f, true); foreach (var k in l.Cles) Vignettes.Oublier(k); return $"{l.Nom} : {l.Cles.Count} effet{(l.Cles.Count > 1 ? "s ajoutés" : " ajouté")}{(l.Ignores > 0 ? $", {l.Ignores} ignoré{(l.Ignores > 1 ? "s" : "")}" : "")}"; }
    public static string Ecrire(Bibliotheque l, bool joli = false) => JsonSerializer.Serialize(new { zapcut = 1, id = l.Id, nom = l.Nom, auteur = l.Auteur, licence = l.Licence, effets = l.Cles.Select(k => Catalogue.Fx[k].Lib) }, joli ? new JsonSerializerOptions(Json.Options) { WriteIndented = true } : Json.Options);
    /// Les effets restent utilisables par les montages qui s'en servent.
    public static void Retirer(string id) { File.Delete(Fichier(id)); Catalogue.Libs.RemoveAll(l => l.Id == id); }

    /// « Garder dans mes effets » : l'effet choisi et ceux posés en même temps deviennent un effet de la personne.
    public static string Garder(Montage S, Fx o)
    {
        var (json, nom, n) = Combiner(S, o, "e" + Base36(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())); if (json == null) return "Tu as déjà 100 effets perso"; Ajouter(json); return n > 1 ? $"{n} effets gardés ensemble : {nom}" : $"Gardé : {nom}";
    }
    static string Base36(long v) { var s = ""; for (; v > 0; v /= 36) s = "0123456789abcdefghijklmnopqrstuvwxyz"[(int)(v % 36)] + s; return s; }
    internal static (string? json, string nom, int n) Combiner(Montage S, Fx o, string id)
    {
        var tous = S.Fx.Where(f => f.T < o.T + o.D && f.T + f.D > o.T).ToList(); double t0 = tous.Min(f => f.T), D = tous.Max(f => f.T + f.D) - t0; var couches = new JsonArray();
        foreach (var f in tous)
        {
            if (Catalogue.Fx[f.Type].Lib is not { } lib) { couches.Add(new JsonObject { ["type"] = "effet", ["effet"] = f.Type, ["quand"] = f.T - t0, ["duree"] = f.D, ["force"] = f.Power, ["x"] = f.X, ["y"] = f.Y }); continue; }
            foreach (var c in lib.Couches) { var j = JsonSerializer.SerializeToNode(c, Json.Options)!; if (c.Type == "effet") { j["quand"] = c.Quand + f.T - t0; j["force"] = Json.Borne(c.Force!.Fixe * f.Power, .2, 2); } else { double a = (f.T - t0) / D, l = f.D / D; j["debut"] = a + c.Debut * l; j["fin"] = Math.Min(1, a + c.Fin * l); } couches.Add(j); }
        }
        var vieux = Catalogue.Libs.Find(l => l.Id == "mes-effets")?.Cles.Select(k => Catalogue.Fx[k].Lib).ToList() ?? []; var m = Catalogue.Fx[o.Type]; var nom = tous.Count > 1 ? $"Combo {vieux.Count + 1}" : $"{m.Nom} perso"; if (nom.Length > 32) nom = nom[..32]; if (vieux.Count >= 100) return (null, nom, tous.Count);
        var effets = JsonSerializer.SerializeToNode(vieux, Json.Options)!.AsArray(); effets.Add(new JsonObject { ["id"] = id, ["nom"] = nom, ["duree"] = Math.Min(30, D), ["apercu"] = Json.Borne((o.T - t0 + m.Vignette) / D, 0, 1), ["place"] = tous.All(f => Catalogue.Fx[f.Type].Lib != null) && tous.Any(f => Catalogue.Fx[f.Type].Place), ["couches"] = couches });
        return (new JsonObject { ["id"] = "mes-effets", ["nom"] = "Mes effets", ["effets"] = effets }.ToJsonString(Json.Options), nom, tous.Count);
    }
}
