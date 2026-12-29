using FFmpeg.AutoGen;
using SkiaSharp;
using System.IO;
namespace Zapcut;

public static class Ff
{
    public static readonly string Dossier = Path.Combine(AppContext.BaseDirectory, "ffmpeg");
    public static void Init() { ffmpeg.RootPath = Dossier; ffmpeg.av_log_set_level(ffmpeg.AV_LOG_ERROR); }
    public static int Ok(int r, string quoi) => r >= 0 ? r : throw new IOException($"{quoi} (erreur FFmpeg {r})");
}

/// Le fichier est lisible, mais n'a pas ce qu'on cherche : une vidéo muette, par exemple.
public sealed class PisteAbsente() : IOException("Piste absente");

/// Ouvre un fichier et décode une de ses pistes, image par image ou son par morceaux.
public unsafe class Lecteur : IDisposable
{
    protected AVFormatContext* F; protected AVCodecContext* C; protected AVFrame* Fr = ffmpeg.av_frame_alloc(); readonly AVPacket* pk = ffmpeg.av_packet_alloc();
    protected AVStream* St; int piste, abimes; bool fini;
    public double Duree => F->duration / (double)ffmpeg.AV_TIME_BASE;
    public static bool Contient(string f, AVMediaType type) { try { using var l = new Lecteur(f, type); return true; } catch (IOException) { return false; } }

    public Lecteur(string fichier, AVMediaType type)
    {
        try
        {
            AVFormatContext* f = null; Ff.Ok(ffmpeg.avformat_open_input(&f, fichier, null, null), "Fichier illisible"); F = f;
            Ff.Ok(ffmpeg.avformat_find_stream_info(F, null), "Fichier illisible");
            AVCodec* codec = null; piste = ffmpeg.av_find_best_stream(F, type, -1, -1, &codec, 0); if (piste == ffmpeg.AVERROR_STREAM_NOT_FOUND) throw new PisteAbsente(); Ff.Ok(piste, "Format non pris en charge"); St = F->streams[piste];
            C = ffmpeg.avcodec_alloc_context3(codec); Ff.Ok(ffmpeg.avcodec_parameters_to_context(C, St->codecpar), "Format inconnu"); C->thread_count = 0;
            Ff.Ok(ffmpeg.avcodec_open2(C, codec, null), "Format non pris en charge");
        }
        catch { Dispose(); throw; }
    }
    /// Décode la suite dans Fr. Faux à la fin du fichier.
    protected bool Suite()
    {
        while (true)
        {
            int r = ffmpeg.avcodec_receive_frame(C, Fr);
            if (r == 0) return true;
            if (r == ffmpeg.AVERROR_EOF) return false;
            /* Un morceau abîmé ne doit pas arrêter toute la vidéo. */
            if (r != ffmpeg.AVERROR(ffmpeg.EAGAIN)) { if (++abimes > 200) Ff.Ok(r, "Fichier trop abîmé"); continue; }
            if (fini) return false;
            while ((r = ffmpeg.av_read_frame(F, pk)) >= 0 && pk->stream_index != piste) ffmpeg.av_packet_unref(pk);
            if (r < 0) { fini = true; ffmpeg.avcodec_send_packet(C, null); } else { ffmpeg.avcodec_send_packet(C, pk); ffmpeg.av_packet_unref(pk); }
        }
    }
    /* Le début du fichier, pas celui de la piste : un son qui commence après l'image garde son retard. */
    double Debut => F->start_time == ffmpeg.AV_NOPTS_VALUE ? 0 : F->start_time / (double)ffmpeg.AV_TIME_BASE;
    protected double Instant => Fr->best_effort_timestamp * ffmpeg.av_q2d(St->time_base) - Debut;
    protected void Reculer(double t)
    {
        long ts = (long)((t + Debut) / ffmpeg.av_q2d(St->time_base));
        Ff.Ok(ffmpeg.av_seek_frame(F, piste, ts, ffmpeg.AVSEEK_FLAG_BACKWARD), "Déplacement impossible"); ffmpeg.avcodec_flush_buffers(C); fini = false;
    }
    public virtual void Dispose()
    {
        fixed (AVFormatContext** f = &F) ffmpeg.avformat_close_input(f); fixed (AVCodecContext** c = &C) ffmpeg.avcodec_free_context(c);
        fixed (AVFrame** f = &Fr) ffmpeg.av_frame_free(f); var p = pk; ffmpeg.av_packet_free(&p); GC.SuppressFinalize(this);
    }
}

public unsafe class LecteurVideo(string fichier) : Lecteur(fichier, AVMediaType.AVMEDIA_TYPE_VIDEO)
{
    SwsContext* sws; bool prete; double pas = 1 / 30.0; int? quart; SKBitmap? brut;
    /// Quarts de tour à faire dans le sens des aiguilles d'une montre : un téléphone filme couché et l'écrit dans le fichier.
    int Quart { get { if (quart == null) { var d = ffmpeg.av_packet_side_data_get(St->codecpar->coded_side_data, St->codecpar->nb_coded_side_data, AVPacketSideDataType.AV_PKT_DATA_DISPLAYMATRIX); double a = d == null ? 0 : -ffmpeg.av_display_rotation_get(*(int_array9*)d->data); quart = double.IsFinite(a) ? ((int)Math.Round(a / 90) % 4 + 4) % 4 : 0; } return quart.Value; } }
    int Lp { get { var r = St->sample_aspect_ratio.num > 0 ? St->sample_aspect_ratio : C->sample_aspect_ratio; return r.num > 0 && r.den > 0 ? Math.Max(1, (int)Math.Round(C->width * (double)r.num / r.den)) : C->width; } }
    public int L => Quart % 2 == 0 ? Lp : C->height; public int H => Quart % 2 == 0 ? C->height : Lp;

    /// Avance jusqu'à l'image visible à l'instant t et la copie dans b. Faux si b n'a pas besoin de changer.
    public bool Vers(double t, SKBitmap b, bool saut = false)
    {
        if (saut) { Reculer(t); prete = false; }
        bool neuf = false;
        while (!prete || Instant + pas <= t + 1e-4) { if (!Suite()) break; prete = neuf = true; pas = Fr->duration > 0 ? Fr->duration * ffmpeg.av_q2d(St->time_base) : pas; }
        if (neuf && Fr->width > 0) { if (Quart == 0) Copier(b); else { Copier(brut ??= new(new SKImageInfo(Lp, C->height, SKColorType.Bgra8888, SKAlphaType.Premul))); using var c = new SKCanvas(b); c.Translate(b.Width / 2f, b.Height / 2f); c.RotateDegrees(Quart * 90); c.DrawBitmap(brut, -brut.Width / 2f, -brut.Height / 2f, Cx.Lisse); } }
        return neuf;
    }
    void Copier(SKBitmap b)
    {
        if (sws == null)
        {
            sws = ffmpeg.sws_getContext(C->width, C->height, (AVPixelFormat)Fr->format, b.Width, b.Height, AVPixelFormat.AV_PIX_FMT_BGRA, (int)SwsFlags.SWS_BILINEAR, null, null, null);
            if (sws == null) throw new IOException("Format d'image non pris en charge");
            /* Sans indication dans le fichier, la HD est en BT.709 et le reste en BT.601. */
            int esp = Fr->colorspace == AVColorSpace.AVCOL_SPC_UNSPECIFIED ? (C->height >= 720 ? 1 : 5) : (int)Fr->colorspace;
            /* 308 : FFmpeg arrondit toujours vers le bas en mode rapide, on ajoute la moitié perdue (environ 1 sur 255). */
            int_array4 k = *(int_array4*)ffmpeg.sws_getCoefficients(esp); ffmpeg.sws_setColorspaceDetails(sws, k, Fr->color_range == AVColorRange.AVCOL_RANGE_JPEG ? 1 : 0, k, 1, 308, 1 << 16, 1 << 16);
        }
        var d = new byte*[] { (byte*)b.GetPixels(), null, null, null }; var ls = new[] { b.RowBytes, 0, 0, 0 };
        Ff.Ok(ffmpeg.sws_scale(sws, Fr->data, Fr->linesize, 0, C->height, d, ls), "Conversion impossible"); b.NotifyPixelsChanged();
    }
    public override void Dispose() { ffmpeg.sws_freeContext(sws); sws = null; brut?.Dispose(); base.Dispose(); }
}

/// Le son d'un fichier, lu par morceaux en stéréo 48 kHz, gauche et droite alternées.
public unsafe class LecteurSon(string fichier) : Lecteur(fichier, AVMediaType.AVMEDIA_TYPE_AUDIO)
{
    public const int Hz = 48000; SwrContext* ctx; AVChannelLayout entree; int format, taux; float[] t = new float[8192]; int de, a; bool cale = true, vide; double voulu; long? place;
    /// Se place à l'échantillon près.
    /// shortcut: un trou au milieu de la piste son n'est pas comblé, à faire si un enregistrement d'écran se décale.
    public void Aller(double s) { Reculer(Math.Max(0, s - .1)); de = a = 0; cale = vide = false; voulu = s; place = null; if (ctx != null) ffmpeg.swr_close(ctx); }
    /// Rend le nombre de valeurs lues, moins que demandé à la fin du fichier.
    public int Lire(Span<float> b)
    {
        int n = 0; while (n < b.Length) { if (de == a && !Remplir()) break; int k = Math.Min(b.Length - n, a - de); t.AsSpan(de, k).CopyTo(b[n..]); de += k; n += k; } return n;
    }
    bool Remplir()
    {
        while (de == a && !vide)
        {
            de = a = 0; if (Suite()) { Regler(); Verser(Fr->extended_data, Fr->nb_samples); } else { vide = true; if (ctx != null && ffmpeg.swr_is_initialized(ctx) != 0) Verser(null, 0); }
            if (cale || a == 0) continue;
            /* Le premier morceau commence avant ou après l'endroit voulu : on coupe, ou on attend en silence. */
            long but = (long)Math.Round(voulu * Hz); place ??= Fr->best_effort_timestamp == ffmpeg.AV_NOPTS_VALUE ? but : (long)Math.Round(Instant * Hz); long ecart = (but - place.Value) * 2; place += a / 2; if (ecart > 0) { int k = (int)Math.Min(ecart, a); de = k; if (k < ecart) { de = a; continue; } }
            else if (ecart < 0) { int k = (int)Math.Min(-ecart, Hz * 20L); if (t.Length < a + k) Array.Resize(ref t, a + k); Array.Copy(t, 0, t, k, a); Array.Clear(t, 0, k); a += k; }
            cale = true;
        }
        return de < a;
    }
    void Regler()
    {
        fixed (AVChannelLayout* e = &entree)
        {
            if (ctx != null && ffmpeg.swr_is_initialized(ctx) != 0 && format == Fr->format && taux == Fr->sample_rate && ffmpeg.av_channel_layout_compare(e, &Fr->ch_layout) == 0) return;
            AVChannelLayout st; ffmpeg.av_channel_layout_default(&st, 2); format = Fr->format; taux = Fr->sample_rate; ffmpeg.av_channel_layout_copy(e, &Fr->ch_layout);
            fixed (SwrContext** c = &ctx) Ff.Ok(ffmpeg.swr_alloc_set_opts2(c, &st, AVSampleFormat.AV_SAMPLE_FMT_FLT, Hz, e, (AVSampleFormat)format, taux, 0, null), "Son illisible"); Ff.Ok(ffmpeg.swr_init(ctx), "Son illisible");
        }
    }
    void Verser(byte** src, int n)
    {
        int max = ffmpeg.swr_get_out_samples(ctx, n) * 2; if (t.Length < max) Array.Resize(ref t, max);
        fixed (float* p = t) { byte* o = (byte*)p; a = 2 * Ff.Ok(ffmpeg.swr_convert(ctx, &o, t.Length / 2, src, n), "Son illisible"); }
        if (entree.nb_channels == 1) foreach (ref float x in t.AsSpan(0, a)) x *= 1.41421356f; /* FFmpeg baisse le mono de 3 dB, pas Chromium */
    }
    /// Tout le son d'un coup, pour les essais.
    public float[] Tout() { var l = new List<float>(); var b = new float[8192]; int n; while ((n = Lire(b)) > 0) l.AddRange(b.AsSpan(0, n)); return [.. l]; }
    public override void Dispose() { fixed (SwrContext** c = &ctx) ffmpeg.swr_free(c); fixed (AVChannelLayout* e = &entree) ffmpeg.av_channel_layout_uninit(e); base.Dispose(); }
}
