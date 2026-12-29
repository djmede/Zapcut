using SkiaSharp;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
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
    public static void Creer(string sortie, int W, int H, double duree, float[] son, Action<Cx, double> dessin, string enc, int ips = 30, Action<double>? avance = null, bool carte = true)
    {
        string wav = Path.Combine(Path.GetTempPath(), $"zapcut-{Guid.NewGuid():N}.wav"), part = sortie + ".part";
        try
        {
            Wav(wav, son);
            using var p = Process.Start(Exe("-f", "rawvideo", "-pix_fmt", "bgra", "-s", $"{W}x{H}", "-r", $"{ips}", "-i", "-", "-i", wav, "-map", "0:v", "-map", "1:a",
                "-vf", "scale=out_color_matrix=bt709:out_range=tv,format=nv12", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709",
                "-c:v", enc, "-b:v", H * W > 1000 * 1000 ? "14M" : "9M", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", "-f", "mp4", part))!;
            var err = p.StandardError.ReadToEndAsync(); int n = (int)Math.Round(duree * ips);
            using var b = new Toile(W, H, carte);
            try
            {
                for (int i = 0; i < n; i++) { dessin(b.Dessin, (double)i / ips); p.StandardInput.BaseStream.Write(b.Lire()); avance?.Invoke((i + 1.0) / n); }
                p.StandardInput.Close();
            }
            catch (IOException) { /* FFmpeg s'est arrêté : son message dit pourquoi. */ }
            catch { p.Kill(); p.WaitForExit(); throw; }
            p.WaitForExit(); if (p.ExitCode != 0) throw new IOException("L'export a échoué : " + err.Result);
            File.Move(part, sortie, true);
        }
        finally { File.Delete(wav); File.Delete(part); }
    }
    /// Exporte un projet. Le son vient tout prêt : le mixage des pistes arrive à l'étape 3.
    public static void Projet(string sortie, Projet p, float[] son, string enc, Action<double>? avance = null, bool carte = true)
    { var (L, H) = p.S.Taille; using var m = new Medias(p); Creer(sortie, L, H, p.S.Duree, son, (c, t) => { m.Oublier(t); Peinture.Composer(c, L, H, p.S, t, m.Image); }, enc, avance: avance, carte: carte); }
    static void Wav(string f, float[] s)
    {
        using var w = new BinaryWriter(File.Create(f)); int n = s.Length * 4;
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)3); w.Write((short)2); w.Write(LecteurSon.Hz); w.Write(LecteurSon.Hz * 8); w.Write((short)8); w.Write((short)32);
        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n); w.Write(MemoryMarshal.AsBytes(s.AsSpan()));
    }
}
