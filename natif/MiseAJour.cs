using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Zapcut;

/// Les mises à jour, cherchées dans les Releases GitHub. Rien ne se télécharge ni ne s'installe sans clic. Le fichier est vérifié par son empreinte à l'arrivée, puis juste avant de s'ouvrir.
static partial class MiseAJour
{
    public sealed record Etat(string Etape, string Version, string Suivante = "", int Pour = 0, string Message = "");
    sealed record Offre(string Version, string Fichier, string Sha, long Taille);
    internal static string Base = "https://github.com/djmede/zapcut/releases/", Actuelle = typeof(MiseAJour).Assembly.GetName().Version!.ToString(3); internal static bool Installee = File.Exists(Path.Combine(AppContext.BaseDirectory, "Uninstall Zapcut.exe")); internal static Action<ProcessStartInfo> Lancer = o => Process.Start(o)?.Dispose();
    public static event Action<Etat>? Change; public static Etat Ou { get; private set; } = new("repos", Actuelle); static Offre? offre;
    static string Dossier => Path.Combine(Fenetre.Dossier, "maj"); static string Fichier => Path.Combine(Dossier, "Zapcut-Setup.exe"); static string Prefs => Path.Combine(Fenetre.Dossier, "reglages.json");
    static void Dire(string etape, string suivante = "", int pour = 0, string message = "") { Ou = new(etape, Actuelle, suivante, pour, message); Change?.Invoke(Ou); }

    public static bool Auto
    {
        get { try { using var j = JsonDocument.Parse(File.ReadAllText(Prefs)); return j.RootElement.Champ("autoCheck").ValueKind != JsonValueKind.False; } catch (Exception x) when (x is IOException or UnauthorizedAccessException or JsonException) { return true; } }
        set { try { Directory.CreateDirectory(Fenetre.Dossier); File.WriteAllText(Prefs, JsonSerializer.Serialize(new { autoCheck = value })); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } }
    }
    /// Au démarrage : enlève l'installateur de la mise à jour précédente.
    public static void Demarrer() { try { if (Directory.Exists(Dossier)) Directory.Delete(Dossier, true); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } if (Installee) Dire("repos"); else Dire("off", message: "Les mises à jour marchent dans la version installée."); }

    static async Task<HttpResponseMessage> Prendre(string chemin, CancellationToken stop)
    {
        var r = await Reseau.Large.GetAsync(Base + chemin, HttpCompletionOption.ResponseHeadersRead, stop); var u = r.RequestMessage?.RequestUri;
        if (r.StatusCode == HttpStatusCode.NotFound) { r.Dispose(); throw new IOException("Les mises à jour ne sont pas encore accessibles au public."); }
        if (!r.IsSuccessStatusCode || u == null || !(u.Scheme == "https" && Hote().IsMatch(u.Host) || new Uri(Base).IsLoopback && u.IsLoopback)) { r.Dispose(); throw new IOException(Rate); } return r;
    }
    const string Rate = "La mise à jour n'a pas marché. Réessaie plus tard."; const long Max = 600_000_000; [GeneratedRegex(@"\A(github\.com|([a-z0-9-]+\.)+githubusercontent\.com)\z")] private static partial Regex Hote();
    [GeneratedRegex(@"^version: '?(\d{1,5}\.\d{1,5}\.\d{1,5})'?\s*$", RegexOptions.Multiline)] private static partial Regex LaVersion(); [GeneratedRegex(@"^  - url: ([A-Za-z0-9][A-Za-z0-9._-]{0,80}\.exe)\s*\n    sha512: ([A-Za-z0-9+/]{86}==)\s*\n    size: (\d{1,10})\s*$", RegexOptions.Multiline)] private static partial Regex LeFichier();

    static async Task Tenter(Func<Task> f)
    {
        try { await f(); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException or HttpRequestException or OperationCanceledException or System.ComponentModel.Win32Exception) { Dire("erreur", message: x is HttpRequestException or OperationCanceledException ? "Pas de connexion internet. Réessaie plus tard." : x is IOException && x.Message.EndsWith('.') ? x.Message : Rate); }
    }
    public static Task Chercher() => Ou.Etape is "off" or "cherche" or "telecharge" or "prete" ? Task.CompletedTask : Tenter(async () =>
    {
        Dire("cherche"); using var fin = new CancellationTokenSource(TimeSpan.FromSeconds(30)); using var r = await Prendre("latest/download/latest.yml", fin.Token); var b = new byte[20000]; int n, lu = 0; using (var s = await r.Content.ReadAsStreamAsync(fin.Token)) while (lu < b.Length && (n = await s.ReadAsync(b.AsMemory(lu), fin.Token)) > 0) lu += n;
        var t = System.Text.Encoding.UTF8.GetString(b, 0, lu).Replace("\r\n", "\n"); var v = LaVersion().Match(t); var f = LeFichier().Match(t); if (!v.Success || !f.Success || long.Parse(f.Groups[3].Value) is <= 0 or > Max) throw new IOException(Rate);
        offre = new(v.Groups[1].Value, f.Groups[1].Value, f.Groups[2].Value, long.Parse(f.Groups[3].Value)); if (Version.Parse(offre.Version) > Version.Parse(Actuelle)) Dire("dispo", offre.Version); else Dire("derniere");
    });
    public static Task Telecharger() => Ou.Etape != "dispo" || offre is not { } o ? Task.CompletedTask : Tenter(async () =>
    {
        Dire("telecharge", o.Version); Directory.CreateDirectory(Dossier); bool ok = false;
        try
        {
            using var fin = new CancellationTokenSource(); fin.CancelAfter(60000); using var r = await Prendre($"download/v{o.Version}/{o.Fichier}", fin.Token); using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA512); long lu = 0; int vu = 0, n; var b = new byte[1 << 18];
            using (var f = File.Create(Fichier)) using (var s = await r.Content.ReadAsStreamAsync(fin.Token)) while ((n = await s.ReadAsync(b, fin.Token)) > 0) { fin.CancelAfter(60000); if ((lu += n) > o.Taille) throw new IOException(Rate); h.AppendData(b, 0, n); try { await f.WriteAsync(b.AsMemory(0, n), fin.Token); } catch (IOException x) when ((x.HResult & 0xffff) is 112 or 39) { throw new IOException("Il n'y a plus assez de place sur le disque."); } int p = (int)(lu * 100 / o.Taille); if (p != vu) Dire("telecharge", o.Version, vu = p); }
            if (Convert.ToBase64String(h.GetHashAndReset()) != o.Sha) throw new IOException("Le fichier reçu n'est pas le bon, il a été supprimé. Réessaie."); ok = true;
        }
        finally { if (!ok) try { File.Delete(Fichier); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } }
        Dire("prete", o.Version);
    });
    /// Lance l'installateur, qui attend la fermeture de Zapcut puis le rouvre. Rend vrai s'il faut fermer.
    public static async Task<bool> Installer()
    {
        if (Ou.Etape != "prete" || offre is not { } o) return false; bool parti = false;
        await Tenter(async () =>
        {
            /* Personne ne peut changer le fichier entre la vérification et l'ouverture. */
            using var f = new FileStream(Fichier, FileMode.Open, FileAccess.Read, FileShare.Read); if (Convert.ToBase64String(await SHA512.HashDataAsync(f)) != o.Sha) throw new IOException("Le fichier de mise à jour a changé, il ne sera pas ouvert. Réessaie.");
            Lancer(new(Fichier, "--updated /S --force-run") { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() }); parti = true;
        }); return parti;
    }
}
