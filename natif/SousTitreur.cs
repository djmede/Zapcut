using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Zapcut;

/// Sous-titres : l'IA (Whisper) tourne sur le PC. Le son ne part jamais sur internet ; seul le modèle est téléchargé, une fois, et vérifié par son empreinte.
static partial class SousTitreur
{
    public sealed record Modele(string Id, string Nom, int Mo, string Fichier, string Sha) { public string Chemin => Path.Combine(Dossier, Fichier); public bool Pret => File.Exists(Chemin); }
    public static readonly Modele[] Modeles = [new("rapide", "Rapide", 60, "ggml-base-q5_1.bin", "422f1ae452ade6f30a004d7e5c6a43195e4433bc370bf23fac9cc591f01a8898"), new("precis", "Précis", 190, "ggml-small-q5_1.bin", "ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb"), new("max", "Très précis", 574, "ggml-large-v3-turbo-q5_0.bin", "394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2")];
    public static readonly (string k, string n)[] Langues = [("fr", "Français"), ("en", "Anglais"), ("es", "Espagnol"), ("de", "Allemand"), ("it", "Italien"), ("pt", "Portugais"), ("nl", "Néerlandais"), ("pl", "Polonais"), ("ar", "Arabe"), ("tr", "Turc"), ("ru", "Russe"), ("ja", "Japonais"), ("ko", "Coréen"), ("zh", "Chinois"), ("auto", "Détecter tout seul")];
    static string Dossier => Path.Combine(Fenetre.Dossier, "voix"); internal static string Moteur = Path.Combine(AppContext.BaseDirectory, "moteur", "whisper-cli.exe"); public static bool Present => File.Exists(Moteur);

    public static async Task Telecharger(Modele m, Action<int> avance, CancellationToken stop)
    {
        if (m.Pret) return; Directory.CreateDirectory(Dossier); var part = m.Chemin + ".part";
        try
        {
            HttpResponseMessage r; try { r = await Reseau.Large.GetAsync("https://huggingface.co/ggerganov/whisper.cpp/resolve/main/" + m.Fichier, HttpCompletionOption.ResponseHeadersRead, stop); } catch (HttpRequestException) { throw new IOException("Impossible de télécharger l'IA. Vérifie ta connexion internet."); }
            using (r)
            {
                if (!r.IsSuccessStatusCode || r.RequestMessage?.RequestUri is not { Scheme: "https" } u || !Hote().IsMatch(u.Host)) throw new IOException("Le téléchargement de l'IA a été refusé. Réessaie plus tard."); using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256); double total = r.Content.Headers.ContentLength is > 0 and var t ? t : m.Mo * 1e6; long lu = 0; int vu = -1, n; var b = new byte[1 << 18];
                using (var f = File.Create(part)) try { using var s = await r.Content.ReadAsStreamAsync(stop); while ((n = await Lire(s)) > 0) { if ((lu += n) > m.Mo * 1.2e6) throw new IOException("Fichier inattendu, téléchargement arrêté."); h.AppendData(b, 0, n); try { await f.WriteAsync(b.AsMemory(0, n), stop); } catch (IOException x) when ((x.HResult & 0xffff) is 112 or 39) { throw new IOException("Il n'y a plus assez de place sur le disque."); } int p = Math.Min(99, (int)(lu / total * 100)); if (p != vu) avance(vu = p); } } catch (HttpRequestException) { throw new IOException("Le téléchargement a été coupé. Réessaie."); }
                async Task<int> Lire(Stream s) { using var fin = CancellationTokenSource.CreateLinkedTokenSource(stop); fin.CancelAfter(TimeSpan.FromMinutes(1)); try { return await s.ReadAsync(b, fin.Token); } catch (Exception x) when (x is IOException || x is OperationCanceledException && !stop.IsCancellationRequested) { throw new IOException("Le téléchargement a été coupé. Réessaie."); } }
                if (!Convert.ToHexStringLower(h.GetHashAndReset()).Equals(m.Sha, StringComparison.Ordinal)) throw new IOException("Le fichier reçu n'est pas le bon, il a été supprimé. Réessaie.");
            }
            File.Move(part, m.Chemin, true);
        }
        finally { try { File.Delete(part); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } }
    }
    [GeneratedRegex(@"\A([a-z0-9.-]+\.)?(huggingface\.co|hf\.co)\z")] private static partial Regex Hote();

    /// Le son parlé de tout le montage, en 16 000 Hz, dans l'ordre et à la bonne vitesse, sans la musique. null si on n'entend rien.
    public static float[]? Mixer(Montage S, IReadOnlyDictionary<string, Source> src, CancellationToken stop)
    {
        const int R = 16000; double D = S.Duree; if (D > 3 * 3600) throw new IOException("Cette vidéo est trop longue pour les sous-titres (3 heures maximum)."); var x = new float[(int)Math.Ceiling(D * R)]; var l = new List<(Plan c, double t)>(); double s = 0;
        foreach (var c in S.Clips) { if (src[c.Src].Genre == "video" && c.Vol > 0 && !S.Piste("V1m")) l.Add((c, s)); s += c.Duree; } l.AddRange(S.Over.Where(o => src[o.Src].Genre == "video" && o.Vol > 0 && !S.Piste($"V{(o.N ?? 1) + 1}m")).Select(o => (o, o.T!.Value))); l.AddRange(S.Aud.Where(o => o.Vol > 0 && !S.Piste($"A{o.N ?? 1}m")).Select(o => (o, o.T!.Value)));
        foreach (var g in l.GroupBy(q => src[q.c.Src].Chemin!))
        {
            LecteurSon son; try { son = new(g.Key); } catch (IOException) { continue; } using (son) foreach (var (c, t) in g) try
            {
                son.Aller(c.In); int n = (int)Math.Floor(c.Duree * R), i0 = (int)Math.Floor(t * R), i = 0, lu; long j = 0; var b = new float[9600]; while (i < n && (lu = son.Lire(b)) > 0) { stop.ThrowIfCancellationRequested(); for (int k = 0; k + 5 < lu; k += 6, j++) { float v = 0; bool fait = false; for (; i < n && Math.Floor(i * c.Speed) <= j; i++) { if (!fait) { for (int q = 0; q < 6; q++) v += b[k + q]; v = (float)(v / 6 * c.Vol); fait = true; } if (i0 + i < x.Length) x[i0 + i] += v; } } }
            } catch (IOException) { }
        }
        return x.Length == 0 || x.Max(Math.Abs) < .004 ? null : x;
    }

    static volatile string? enCours;
    /// Zapcut se ferme pendant une écoute : la fenêtre part parfois avant le ménage, et le son resterait sur le disque.
    public static void Oublier() { for (int i = 0; enCours is { } d && Directory.Exists(d) && i < 20; i++) try { Directory.Delete(d, true); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Thread.Sleep(100); } }
    /// Fait écouter le son au moteur. Rend chaque mot avec son début et sa fin.
    public static async Task<List<(double a, double b, string t)>> Ecouter(Modele m, string langue, float[] son, Action<int> avance, CancellationToken stop)
    {
        if (!Langues.Any(l => l.k == langue)) throw new IOException("Langue inconnue."); if (son.Length < 1600) throw new IOException("Cette vidéo est trop courte pour les sous-titres."); var d = Directory.CreateTempSubdirectory("zapcut-voix-").FullName; enCours = d; string f = Path.Combine(d, "son.wav"), res = Path.Combine(d, "mots");
        try
        {
            await Task.Run(() => Wav(f, son), stop); var o = new ProcessStartInfo(Moteur, ["-m", m.Chemin, "-f", f, "-l", langue, "-t", Math.Clamp((Environment.ProcessorCount + 1) / 2, 1, 8).ToString(), "-ml", "1", "-sow", "-sns", "-oj", "-of", res, "-np", "-pp"]) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
            using var p = new Process { StartInfo = o }; try { p.Start(); } catch (System.ComponentModel.Win32Exception) { throw new IOException("Le moteur des sous-titres n'a pas démarré. Réinstalle Zapcut."); }
            using (stop.Register(() => { try { p.Kill(true); } catch (Exception x) when (x is InvalidOperationException or System.ComponentModel.Win32Exception) { } }))
            {
                try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (Exception x) when (x is InvalidOperationException or System.ComponentModel.Win32Exception) { } int vu = -1;
                p.ErrorDataReceived += (_, a) => { if (a.Data != null && Pour().Match(a.Data) is { Success: true } q && int.TryParse(q.Groups[1].Value, out int v) && v != vu) avance(Math.Min(100, vu = v)); }; p.OutputDataReceived += (_, _) => { }; p.BeginErrorReadLine(); p.BeginOutputReadLine(); await p.WaitForExitAsync(CancellationToken.None);
            }
            stop.ThrowIfCancellationRequested(); if (p.ExitCode != 0) throw new IOException(p.ExitCode == unchecked((int)0xC000001D) ? "Ce processeur est trop ancien pour les sous-titres automatiques." : "L'IA n'a pas pu lire le son. Essaie un modèle plus léger.");
            try { using var j = JsonDocument.Parse(File.ReadAllText(res + ".json")); return [.. j.RootElement.Champ("transcription").Liste().Take(60000).Select(x => (a: x.Champ("offsets").Champ("from").Nb(double.NaN, 0, 1e9) / 1000, b: x.Champ("offsets").Champ("to").Nb(double.NaN, 0, 1e9) / 1000, t: x.Champ("text").Texte() ?? "")).Where(x => !double.IsNaN(x.a + x.b) && x.t != "")]; }
            catch (Exception x) when (x is JsonException or FileNotFoundException) { throw new IOException("L'IA n'a pas pu lire le son. Essaie un modèle plus léger."); }
        }
        finally { for (int i = 0; ; i++) try { Directory.Delete(d, true); break; } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { if (i == 5) break; await Task.Delay(200); } }
    }
    [GeneratedRegex(@"progress\s*=\s*([0-9]+)%")] private static partial Regex Pour();
    static void Wav(string f, float[] x)
    {
        float m = x.Max(Math.Abs), g = m > .02f ? Math.Min(8, .9f / m) : 1; using var w = new BinaryWriter(new BufferedStream(File.Create(f), 1 << 16)); int n = x.Length * 2; w.Write("RIFF"u8); w.Write(36 + n); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(16000); w.Write(32000); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(n); foreach (var v in x) w.Write((short)(Math.Clamp(v * g, -1, 1) * 32767));
    }
}
