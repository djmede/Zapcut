using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Zapcut;

/// L'IA de la personne, avec sa propre clé. La clé est chiffrée par Windows et ne sort d'ici que vers le fournisseur choisi : l'interface ne sait que s'il y en a une.
static partial class Ia
{
    public sealed record Offre(string Id, string Nom, string Page, string Prix);
    const string Payant = "Payant à l'utilisation."; public static readonly Offre[] Offres = [new("anthropic", "Claude (Anthropic)", "https://console.anthropic.com/settings/keys", Payant), new("openai", "ChatGPT (OpenAI)", "https://platform.openai.com/api-keys", Payant), new("gemini", "Gemini (Google)", "https://aistudio.google.com/apikey", "Offre gratuite sur certains modèles, avec des limites."), new("mistral", "Mistral", "https://console.mistral.ai/api-keys", "Offre gratuite avec des limites."), new("openrouter", "OpenRouter (modèles gratuits et payants)", "https://openrouter.ai/keys", "Modèles gratuits en tête de liste, avec un nombre de demandes limité par jour.")];
    static string Fichier => Path.Combine(Fenetre.Dossier, "ia.json"); static (string ia, string modele, string cle) moi;
    public static (string Ia, string Modele, bool Prete) Etat => (moi.ia ?? "", moi.modele ?? "", !string.IsNullOrEmpty(moi.cle));
    public static void Charger()
    {
        moi = default; try { using var d = JsonDocument.Parse(File.ReadAllBytes(Fichier)); var e = d.RootElement; if (e.Champ("provider").Texte() is { } p && Offres.Any(o => o.Id == p)) moi = (p, e.Champ("model").Texte() ?? "", Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(e.Champ("key").Texte() ?? ""), null, DataProtectionScope.CurrentUser))); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException or JsonException or CryptographicException or FormatException) { }
    }
    static string Cle(string ia, string cle) { if (!Offres.Any(o => o.Id == ia)) throw new IOException("Choisis une IA."); cle = cle.Trim(); if (cle == "" && moi.ia == ia) cle = moi.cle; if (string.IsNullOrEmpty(cle)) throw new IOException("Colle ta clé."); return cle.All(c => c is > ' ' and <= '~') ? cle : throw new IOException(Refusee); }
    public static void Garder(string ia, string cle, string modele)
    {
        cle = Cle(ia, cle); moi = (ia, modele, cle); Directory.CreateDirectory(Fenetre.Dossier); File.WriteAllText(Fichier + ".tmp", JsonSerializer.Serialize(new { provider = ia, model = modele, key = Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(cle), null, DataProtectionScope.CurrentUser)) })); File.Move(Fichier + ".tmp", Fichier, true);
    }
    public static void Effacer() { moi = default; File.Delete(Fichier); }

    const string Refusee = "Cette clé est refusée. Vérifie-la dans les réglages."; [GeneratedRegex("api key", RegexOptions.IgnoreCase)] private static partial Regex ParleCle();
    static async Task<JsonElement> Appeler(string url, string ia, string cle, object? corps, CancellationToken stop)
    {
        using var q = new HttpRequestMessage(corps == null ? HttpMethod.Get : HttpMethod.Post, url); void T(string k, string v) => q.Headers.TryAddWithoutValidation(k, v); if (ia == "anthropic") { T("x-api-key", cle); T("anthropic-version", "2023-06-01"); } else if (ia == "gemini") T("x-goog-api-key", cle); else T("authorization", $"Bearer {cle}"); if (ia == "openrouter") T("x-title", "Zapcut");
        if (corps != null) q.Content = new StringContent(JsonSerializer.Serialize(corps, Json.Options), Encoding.UTF8, "application/json"); const string coupe = "Impossible de joindre l'IA. Vérifie ta connexion internet."; string t; int code;
        try { using var r = await Reseau.Strict.SendAsync(q, stop); code = (int)r.StatusCode; t = await r.Content.ReadAsStringAsync(stop); } catch (Exception x) when (x is HttpRequestException or IOException || x is OperationCanceledException && !stop.IsCancellationRequested) { throw new IOException(coupe); }
        if (code is >= 300 and < 400) throw new IOException(coupe); JsonElement j = default; try { using var d = JsonDocument.Parse(t); j = d.RootElement.Clone(); } catch (JsonException) { } if (code < 300) return j;
        var dit = ((j.Champ("error").Champ("message").Texte() ?? j.Champ("message").Texte()) ?? "").Replace(cle, "…"); if (dit.Length > 120) dit = dit[..120];
        throw new IOException(code == 402 ? "Crédit insuffisant chez ton fournisseur d'IA. Choisis un modèle gratuit ou recharge ton compte." : code is 401 or 403 || ParleCle().IsMatch(dit) ? Refusee : code == 413 ? "Trop d'images pour cette IA. Essaie avec moins de vidéos." : code >= 500 ? "L'IA est surchargée ou en panne. Réessaie dans quelques minutes." : code == 429 ? "Limite ou crédit atteint chez ton fournisseur d'IA." : $"L'IA a répondu une erreur ({code}). {dit}");
    }
    [GeneratedRegex(@"^(gpt|o[0-9]|chatgpt)")] private static partial Regex Gpt(); [GeneratedRegex(@"audio|realtime|image|tts|transcribe|search|instruct|codex|-pro|3\.5")] private static partial Regex PasGpt(); [GeneratedRegex("image|tts|audio|embedding|live|robotics|computer")] private static partial Regex PasGemini(); [GeneratedRegex(@"\s*\(free\)", RegexOptions.IgnoreCase)] private static partial Regex Libre();
    /// Vérifie la clé et rend les modèles qui savent regarder des images.
    public static async Task<List<(string id, string nom)>> Modeles(string ia, string cle, CancellationToken stop = default)
    {
        cle = Cle(ia, cle); async Task<IEnumerable<JsonElement>> L(string url, string k = "data") => (await Appeler(url, ia, cle, null, stop)).Champ(k).Liste().Where(m => m.Champ(k == "data" ? "id" : "name").Texte() is { Length: > 0 }); static string I(JsonElement m) => m.Champ("id").Texte()!; static string N(JsonElement m, string k, string d) => m.Champ(k).Texte() is { Length: > 0 } n ? n : d;
        switch (ia)
        {
            case "anthropic": return [.. (await L("https://api.anthropic.com/v1/models?limit=50")).Select(m => (I(m), N(m, "display_name", I(m))))];
            case "openai": return [.. (await L("https://api.openai.com/v1/models")).Where(m => Gpt().IsMatch(I(m)) && !PasGpt().IsMatch(I(m))).OrderByDescending(m => m.Champ("created").Nb(0, 0, 1e12)).Select(m => (I(m), I(m)))];
            case "mistral": return [.. (await L("https://api.mistral.ai/v1/models")).Where(m => m.Champ("capabilities").Champ("completion_chat").Vrai() && m.Champ("capabilities").Champ("vision").Vrai() && !m.Champ("archived").Vrai() && !m.Champ("deprecation").Vrai()).DistinctBy(I).OrderByDescending(m => I(m).Contains("latest")).Select(m => (I(m), I(m)))];
            case "openrouter":
                await Appeler("https://openrouter.ai/api/v1/key", ia, cle, null, stop); /* la liste est publique : on vérifie la clé à part */ static bool Gratuit(JsonElement m) => I(m).EndsWith(":free");
                return [.. (await L("https://openrouter.ai/api/v1/models")).Where(m => m.Champ("architecture").Champ("input_modalities").Liste().Any(x => x.Texte() == "image") && m.Champ("pricing").Champ("prompt").Num(0, -1e9, 1e9) >= 0).OrderByDescending(Gratuit).Select(m => (I(m), Libre().Replace(N(m, "name", I(m)), "") + (Gratuit(m) ? " (gratuit)" : " (payant)")))];
            default: return [.. (await L("https://generativelanguage.googleapis.com/v1beta/models?pageSize=200", "models")).Select(m => (m, n: m.Champ("name").Texte()!)).Where(x => x.n.Contains("gemini") && x.m.Champ("supportedGenerationMethods").Liste().Any(g => g.Texte() == "generateContent") && !PasGemini().IsMatch(x.n)).Select(x => (x.n.Replace("models/", ""), N(x.m, "displayName", x.n)))];
        }
    }
    /// Envoie la demande et les planches d'images (JPEG). Rend le texte de la réponse.
    public static async Task<string> Demander(string demande, IReadOnlyList<byte[]> images, CancellationToken stop)
    {
        var (ia, modele, cle) = moi; if (string.IsNullOrEmpty(cle) || modele == "") throw new IOException("Ajoute la clé de ton IA dans les réglages."); var b64 = images.Take(8).Select(Convert.ToBase64String); static string Suite(JsonElement l) => string.Concat(l.Liste().Where(b => b.Champ("type").Texte() == "text").Select(b => b.Champ("text").Texte())); string? r;
        if (ia == "anthropic") r = Suite((await Appeler("https://api.anthropic.com/v1/messages", ia, cle, new { model = modele, max_tokens = 16000, messages = new[] { new { role = "user", content = (object[])[.. b64.Select(data => new { type = "image", source = new { type = "base64", media_type = "image/jpeg", data } }), new { type = "text", text = demande }] } } }, stop)).Champ("content"));
        else if (ia == "gemini") r = string.Concat((await Appeler($"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(modele)}:generateContent", ia, cle, new { contents = new[] { new { role = "user", parts = (object[])[.. b64.Select(data => new { inline_data = new { mime_type = "image/jpeg", data } }), new { text = demande }] } } }, stop)).Champ("candidates").Liste().FirstOrDefault().Champ("content").Champ("parts").Liste().Where(p => !p.Champ("thought").Vrai()).Select(p => p.Champ("text").Texte()));
        else
        {
            var url = ia switch { "openai" => "https://api.openai.com", "mistral" => "https://api.mistral.ai", _ => "https://openrouter.ai/api" } + "/v1/chat/completions"; var j = await Appeler(url, ia, cle, new { model = modele, messages = new[] { new { role = "user", content = (object[])[.. b64.Select(d => $"data:image/jpeg;base64,{d}").Select(u => new { type = "image_url", image_url = ia == "mistral" ? (object)u : new { url = u } }), new { type = "text", text = demande }] } } }, stop);
            var c = j.Champ("choices").Liste().FirstOrDefault().Champ("message").Champ("content"); r = c.ValueKind == JsonValueKind.Array ? Suite(c) : c.Texte(); if (string.IsNullOrEmpty(r) && j.Champ("error").Vrai()) throw new IOException("Ce modèle n'est pas disponible en ce moment. Choisis-en un autre dans les réglages.");
        }
        return string.IsNullOrEmpty(r) ? throw new IOException("L'IA n'a rien répondu. Réessaie.") : r;
    }
    /// Les actions contenues dans une réponse, avec le mot de l'IA. null si ce n'est pas lisible. Rien n'est cru : Edition.Appliquer vérifie tout.
    public static (List<JsonElement> actes, string note)? Reponse(string s)
    {
        int a = s.IndexOfAny(['{', '[']), b = Math.Max(s.LastIndexOf('}'), s.LastIndexOf(']')); if (a < 0 || b < a) return null;
        try { using var d = JsonDocument.Parse(s[a..(b + 1)]); var j = d.RootElement.Clone(); var n = j.Champ("note").Texte() ?? ""; return ([.. (j.ValueKind == JsonValueKind.Array ? j : j.Champ("actions")).Liste()], n.Length > 240 ? n[..240] : n); } catch (JsonException) { return null; }
    }
}
