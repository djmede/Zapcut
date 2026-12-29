using SkiaSharp;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;

namespace Zapcut;

public static class Export
{
    /// Encodeurs H.264 du plus rapide au plus sûr : puces NVIDIA, Intel, AMD, puis Windows, puis processeur.
    static readonly string[] Encodeurs = ["h264_nvenc", "h264_qsv", "h264_amf", "h264_mf", "libopenh264"];
    static ProcessStartInfo Exe(params string[] args) => new(Path.Combine(Ff.Dossier, "ffmpeg.exe"), ["-hide_banner", "-loglevel", "error", "-y", .. args]) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardError = true };
    public static string Encodeur()
    {
        foreach (var e in Encodeurs)
        {
            using var p = Process.Start(Exe("-f", "lavfi", "-i", "color=s=640x360:r=30:d=0.2", "-pix_fmt", "nv12", "-c:v", e, "-f", "null", "-"))!;
            p.StandardInput.Close(); p.StandardError.ReadToEnd(); p.WaitForExit(); if (p.ExitCode == 0) return e;
        }
        throw new IOException("Aucun encodeur H.264 ne marche sur ce PC.");
    }

    /// Calcule chaque image puis l'envoie à FFmpeg : aucune image perdue, quelle que soit la vitesse du PC.
    public static void Creer(string sortie, int W, int H, double duree, Mixeur son, Action<Cx, double> dessin, string enc, int ips = 30, Action<double>? avance = null, bool carte = true)
    {
        string nom = $"zapcut-{Guid.NewGuid():N}", part = sortie + ".part";
        /* Mieux vaut le savoir avant qu'après une heure d'export. */
        if (File.Exists(sortie)) try { File.Open(sortie, FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new IOException("Cette vidéo est ouverte dans un autre logiciel. Ferme-le, ou choisis un autre nom."); }
        try
        {
            /* Le son passe par un second tuyau, au fur et à mesure : rien en mémoire ni sur le disque. */
            using var tuyau = new NamedPipeServerStream(nom, PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly, 0, 1 << 16); using var fin = new CancellationTokenSource();
            using var p = Process.Start(Exe("-f", "rawvideo", "-pix_fmt", "nv12", "-color_range", "tv", "-colorspace", "bt709", "-s", $"{Toile.Large(W)}x{H}", "-r", $"{ips}", "-i", "-", "-f", "f32le", "-ar", $"{LecteurSon.Hz}", "-ac", "2", "-i", $@"\\.\pipe\{nom}", "-map", "0:v", "-map", "1:a",
                "-vf", $"crop={W}:{H}:0:0,copy", /* sans cette copie, la puce Intel relit des images déjà remplacées par les suivantes */ "-color_range", "tv", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709",
                "-c:v", enc, "-b:v", H * W > 1000 * 1000 ? "14M" : "9M", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", "-f", "mp4", part))!;
            var err = p.StandardError.ReadToEndAsync(); int n = (int)Math.Round(duree * ips);
            var voix = Task.Run(async () =>
            {
                await tuyau.WaitForConnectionAsync(fin.Token); var b = new float[4096]; long reste = (long)Math.Round(duree * LecteurSon.Hz) * 2;
                for (; reste > 0; reste -= b.Length) { var m = b.AsMemory(0, (int)Math.Min(b.Length, reste)); son.Lire(m.Span); await tuyau.WriteAsync(MemoryMarshal.AsBytes(m.Span).ToArray(), fin.Token); }
                tuyau.WaitForPipeDrain(); tuyau.Disconnect();
            });
            using var b = new Toile(W, H, carte); using var pleins = new BlockingCollection<byte[]>(3); using var vides = new BlockingCollection<byte[]>(); for (int i = 0; i < 4; i++) vides.Add(new byte[Toile.Large(W) * H * 3 / 2]);
            /* L'envoi a son propre fil : la carte graphique dessine l'image suivante pendant ce temps. */
            var envoi = Task.Run(() => { try { foreach (var o in pleins.GetConsumingEnumerable()) { p.StandardInput.BaseStream.Write(o); vides.Add(o); } p.StandardInput.Close(); } finally { vides.CompleteAdding(); } });
            try
            {
                const int avant = 2; /* images en cours sur la carte graphique */
                for (int i = 0; i < n + avant; i++)
                {
                    if (i < n) { dessin(b.Dessin, (double)i / ips); b.Convertir(); }
                    if (i >= avant && i - avant < n) { if (!vides.TryTake(out var o, Timeout.Infinite)) break; b.Relire(o); pleins.Add(o); avance?.Invoke((i - avant + 1.0) / n); }
                }
                pleins.CompleteAdding(); envoi.GetAwaiter().GetResult();
            }
            catch (IOException) { /* FFmpeg s'est arrêté : son message dit pourquoi. */ }
            catch { fin.Cancel(); p.Kill(); p.WaitForExit(); pleins.CompleteAdding(); try { Task.WaitAll(voix, envoi); } catch (AggregateException) { } throw; }
            p.WaitForExit(); fin.Cancel(); string? rate = null; try { voix.Wait(); } catch (AggregateException e) when (p.ExitCode != 0 || e.InnerException is IOException or OperationCanceledException) { rate = e.InnerException!.Message; } if (p.ExitCode == 0 && rate != null) throw new IOException("Le son n'a pas pu être ajouté : " + rate); if (son.Erreur is { } muet) throw new IOException("Son illisible : " + muet); if (p.ExitCode != 0) throw new IOException("L'export a échoué : " + err.Result);
            File.Move(part, sortie, true);
        }
        finally { if (File.Exists(part)) File.Delete(part); }
    }
    public static void Projet(string sortie, Projet p, string enc, Action<double>? avance = null, bool carte = true)
    { var (L, H) = p.S.Taille; using var m = new Medias(p); using var son = new Mixeur(p); Creer(sortie, L, H, p.S.Duree, son, (c, t) => { m.Oublier(t); Peinture.Composer(c, L, H, p.S, t, m.Image); }, enc, avance: avance, carte: carte); }
}
