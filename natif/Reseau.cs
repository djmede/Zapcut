using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
namespace Zapcut;

/// Les seuls accès à internet de Zapcut. Strict ne suit aucune redirection : une clé ou un lien ne part jamais ailleurs que prévu.
static partial class Reseau
{
    /// Remplace internet pendant les essais.
    internal static Func<HttpRequestMessage, HttpResponseMessage>? Factice;
    sealed class Prise(bool suit) : DelegatingHandler(new SocketsHttpHandler { AllowAutoRedirect = suit, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(20) })
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage q, CancellationToken s) { if (Factice is not { } f) return base.SendAsync(q, s); s.ThrowIfCancellationRequested(); return Task.Run(() => { var r = f(q); r.RequestMessage ??= q; return r; }, s).WaitAsync(s); } }
    public static readonly HttpClient Strict = new(new Prise(false)) { Timeout = TimeSpan.FromMinutes(3), MaxResponseContentBufferSize = 32 << 20 }, Large = new(new Prise(true)) { Timeout = Timeout.InfiniteTimeSpan };

    [GeneratedRegex(@"\.[a-z]{2,}\z", RegexOptions.IgnoreCase)] private static partial Regex Public(); [GeneratedRegex(@"\.(local|localhost|internal|lan|home|arpa)\z", RegexOptions.IgnoreCase)] private static partial Regex Prive();
    /// Va chercher une bibliothèque d'effets sur un site public.
    public static async Task<string> Lien(string lien)
    {
        if (!Uri.TryCreate(lien, UriKind.Absolute, out var u)) throw new IOException("Ce lien n'est pas valide."); if (u.Scheme != "https" || u.UserInfo != "") throw new IOException("Le lien doit commencer par https://");
        if (u.IdnHost == "github.com") u = new UriBuilder(u) { Host = "raw.githubusercontent.com", Path = new Regex("/blob/").Replace(u.AbsolutePath, "/", 1) }.Uri; if (!Public().IsMatch(u.IdnHost) || Prive().IsMatch(u.IdnHost)) throw new IOException("Le lien doit mener à un site public.");
        using var fin = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try
        {
            using var r = await Strict.GetAsync(u, HttpCompletionOption.ResponseHeadersRead, fin.Token); if ((int)r.StatusCode is >= 300 and < 400) throw new HttpRequestException(); if (!r.IsSuccessStatusCode) throw new IOException($"Ce lien ne répond pas ({(int)r.StatusCode}).");
            using var s = await r.Content.ReadAsStreamAsync(fin.Token); var m = new MemoryStream(); var b = new byte[65536]; int n; while ((n = await s.ReadAsync(b, fin.Token)) > 0) { m.Write(b, 0, n); if (m.Length > Bibliotheques.Max) throw new IOException(Bibliotheques.Lourde); } return Encoding.UTF8.GetString(m.ToArray());
        }
        catch (Exception x) when (x is HttpRequestException or OperationCanceledException) { throw new IOException("Impossible d'ouvrir ce lien."); }
    }
}
