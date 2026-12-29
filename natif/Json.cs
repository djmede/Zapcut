using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace Zapcut;

/// Lecture prudente : un projet ou une bibliothèque peut venir d'un inconnu. Mêmes règles que num(), nb(), mot() et own() de app/index.html.
public static class Json
{
    public static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static JsonElement Champ(this JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? v : default;
    public static IEnumerable<JsonElement> Liste(this JsonElement e) => e.ValueKind == JsonValueKind.Array ? e.EnumerateArray() : [];
    public static bool Objet(this JsonElement e) => e.ValueKind == JsonValueKind.Object;
    public static string? Texte(this JsonElement e) { if (e.ValueKind != JsonValueKind.String) return null; try { return e.GetString(); } catch (InvalidOperationException) { return null; } /* moitié d'emoji */ }
    public static bool Nul(this JsonElement e) => e.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined;
    public static bool Vrai(this JsonElement e) => e.ValueKind switch { JsonValueKind.True or JsonValueKind.Object or JsonValueKind.Array => true, JsonValueKind.Number => e.GetDouble() != 0, JsonValueKind.String => e.Texte() is { Length: > 0 }, _ => false };
    public static double Borne(double v, double a, double b) => Math.Min(b, Math.Max(a, v));

    /// Un nombre, ou un texte qui en contient un (num).
    public static double Num(this JsonElement e, double d, double a, double b)
    {
        double v = e.ValueKind switch { JsonValueKind.Number => e.GetDouble(), JsonValueKind.True => 1, JsonValueKind.False => 0, JsonValueKind.String when e.Texte() is { Length: > 0 } s => s.Trim() == "" ? 0 : double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : double.NaN,
            JsonValueKind.Array when e.GetArrayLength() == 0 => 0, _ => double.NaN };
        return Borne(double.IsFinite(v) ? v : d, a, b);
    }
    /// Seulement un vrai nombre (nb).
    public static double Nb(this JsonElement e, double d, double a, double b) => e.ValueKind == JsonValueKind.Number && double.IsFinite(e.GetDouble()) ? Borne(e.GetDouble(), a, b) : d;
    public static string Coul(this JsonElement e, string d) => e.Texte() is { Length: 7 } s && s[0] == '#' && s.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") < 0 ? s : d;
    public static string Mot(this JsonElement e, string d, int n) => Mot(e.Texte(), d, n);
    public static string Mot(string? s, string d, int n)
    {
        if (s == null || s.Trim() == "") return d;
        var net = string.Concat(s.Where(c => c is not (<= '\u001f' or '\u200e' or '\u200f' or (>= '\u202a' and <= '\u202e') or (>= '\u2066' and <= '\u2069')))).Trim();
        return string.Concat(net.EnumerateRunes().Take(n));
    }
    public static string Parmi(this JsonElement e, string d, params string[] l) => e.Texte() is { } s && l.Contains(s) ? s : d;
}
