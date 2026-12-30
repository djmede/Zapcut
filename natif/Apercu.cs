using NAudio.Wave;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using SkiaSharp.Views.WPF;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Zapcut;

/// Un plan décodé sur son propre fil, pour ne jamais bloquer la fenêtre.
sealed class LecteurPlan
{
    readonly object verrou = new(); double voulu = -1; bool saut = true, stop; SKImage? montre, prochaine; public int Neuves; public string? Erreur; public Action? Prete;
    public LecteurPlan(string f) => new Thread(() => Boucle(f)) { IsBackground = true }.Start();
    double demande = -1;
    public void Aller(double t, bool s) { if (s && t == demande) return; demande = t; lock (verrou) { voulu = Math.Max(0, t); saut |= s; Monitor.Pulse(verrou); } }
    void Boucle(string f)
    {
        try
        {
            using var v = new LecteurVideo(f); using var b = new SKBitmap(new SKImageInfo(v.L, v.H, SKColorType.Bgra8888, SKAlphaType.Premul));
            while (true)
            {
                double t; bool s; lock (verrou) { while (!stop && voulu < 0) Monitor.Wait(verrou); if (stop) return; t = voulu; s = saut; voulu = -1; saut = false; }
                if (!v.Vers(t, b, s)) continue; var i = SKImage.FromPixelCopy(b.PeekPixels()); lock (verrou) { prochaine?.Dispose(); prochaine = i; if (stop) return; } Prete?.Invoke();
            }
        }
        catch (IOException e) { Erreur = e.Message; } finally { lock (verrou) { prochaine?.Dispose(); prochaine = null; } }
    }
    /// L'image à montrer. À appeler sur le fil de la fenêtre seulement.
    public SKImage? Image() { lock (verrou) if (prochaine != null) { montre?.Dispose(); montre = prochaine; prochaine = null; Neuves++; } return montre; }
    public void Fermer() { lock (verrou) { stop = true; Monitor.Pulse(verrou); } montre?.Dispose(); montre = null; }
}

/// L'aperçu : l'image, la lecture et le son du montage en cours.
sealed class Apercu : Border
{
    readonly Edition montage; Edition e => Regarde ?? montage; double debut, fin; double Fin => Regarde != null ? fin : e.Duree;
    /// Ce qu'on regarde avant de le poser, à la place du montage.
    public Edition? Regarde { get; private set; } public Action? Quitte; FrameworkElement ecran = null!; readonly Dictionary<double, LecteurPlan> couches = []; readonly Dictionary<string, SKImage> photos = []; Mixeur? mix; double depart; readonly Stopwatch montre = new(); WaveOut? sortie; SKImage? demo; double td = -1; SKSurface? toile; Cx? dessin; GRRecordingContext? carte; (int, int) taille;
    public bool Joue { get; private set; } public bool EnBoucle; public Action? Avance, Etat; readonly List<double> ecarts = []; long avant; int neuves; public int Images { get; private set; }

    public Apercu(Edition e, bool cpu)
    {
        montage = e; Background = Ui.C("noir"); ClipToBounds = true;
        if (cpu) Processeur();
        else
        {
            /* Pilote trop vieux, bureau à distance, PC virtuel : la carte graphique refuse au premier dessin. Le processeur prend le relais au lieu d'un plantage. */
            Dispatcher.UnhandledException += (_, a) => { if (ecran is SKGLElement && Images == 0 && a.Exception.ToString() is var t && (t.Contains("OpenTK") || t.Contains("SKGLElement"))) { a.Handled = true; Processeur(); } };
            try { var x = new SKGLElement(); x.PaintSurface += (_, a) => Peindre(a.Surface, a.BackendRenderTarget.Width, a.BackendRenderTarget.Height); Child = ecran = x; } catch (Exception) { Processeur(); }
        }
        CompositionTarget.Rendering += Battre;
    }
    public bool SurCarte => ecran is SKGLElement;
    void Processeur() { var x = new SKElement(); x.PaintSurface += (_, a) => Peindre(a.Surface, a.Info.Width, a.Info.Height); Child = ecran = x; }
    public void Fermer() { CompositionTarget.Rendering -= Battre; Pause(); Vider(); }
    public void Vider() { foreach (var c in couches.Values) c.Fermer(); couches.Clear(); foreach (var i in photos.Values) i.Dispose(); photos.Clear(); }
    /// Remet l'image d'accord avec le montage et le curseur.
    public void Placer() { if (Regarde != null) Quitter(); else Montrer(); }
    void Montrer() { Suivre(true); ecran.InvalidateVisual(); }
    public void Regarder(Edition x, double de, double a) { Pause(); Regarde = x; (debut, fin) = (de, a); x.T = de; Lire(); }
    public void Chercher(double t) { Pause(); e.T = Math.Clamp(t, 0, Math.Max(0, e.Duree - .001)); Montrer(); }
    public void Quitter() { if (Regarde == null) return; Pause(); Regarde = null; Montrer(); Quitte?.Invoke(); }
    public void Lire()
    {
        double d = Fin; if (d <= 0) return; Pause(); if (e.T >= d - .05) e.T = Regarde != null ? debut : 0; Suivre(true); depart = e.T; Joue = true; avant = 0;
        mix = new(e.P, e.T); try { sortie = new WaveOut { BufferMilliseconds = 40 }; sortie.Init(new Piste(mix, (long)Math.Round((d - e.T) * LecteurSon.Hz) * 2)); sortie.Play(); } catch (NAudio.MmException) { sortie?.Dispose(); sortie = null; /* pas de haut-parleur : l'image suit la montre */ }
        montre.Restart(); Etat?.Invoke();
    }
    public void Pause() { if (!Joue) return; Joue = false; sortie?.Dispose(); sortie = null; mix?.Dispose(); mix = null; Etat?.Invoke(); }
    public void Regler() => mix?.Regler();
    public float Niveau(int voie) => mix is { } m ? Interlocked.Exchange(ref m.Niveaux[voie], 0) : 0;

    /// Fait avancer les vidéos visibles, prépare celle qui suit et ferme les autres.
    void Suivre(bool saut)
    {
        var S = e.S; double T = e.T; var utiles = new HashSet<double>(); void V(Plan o, double q, bool s) { if (e.P.Src[o.Src] is not { Genre: "video", Chemin: { } f } || !utiles.Add(o.Id)) return; if (!couches.TryGetValue(o.Id, out var c)) couches[o.Id] = c = new(f) { Prete = () => Dispatcher.BeginInvoke(ecran.InvalidateVisual) }; else if (q < 0) return; c.Aller(o.In + Math.Max(0, q) * o.Speed, s); }
        if (S.A(T) is { } a) { V(a.c, T - a.s, saut); if (S.A(T + 1) is { } b) V(b.c, T - b.s, false); } foreach (var o in S.Over) if (T >= o.T - 1 && T < o.T + o.Duree) V(o, T - o.T!.Value, saut);
        foreach (var k in couches.Keys.Except(utiles).ToList()) { couches[k].Fermer(); couches.Remove(k); }
    }
    void Battre(object? _, EventArgs __)
    {
        if (!Joue) return; double d = Fin;
        /* Le son donne l'heure quand il y en a un : l'image le suit et ne se décale pas. */
        e.T = depart + (sortie != null ? sortie.GetPosition() / (double)(LecteurSon.Hz * 8) : montre.Elapsed.TotalSeconds);
        if (e.T >= d) { e.T = Math.Max(0, d - .001); Pause(); if (EnBoucle) { Lire(); return; } } Suivre(false); ecran.InvalidateVisual(); Avance?.Invoke();
    }
    (SKImage, bool)? Image(Plan o, double t)
    {
        var s = e.P.Src[o.Src]; if (s.Genre == "demo") { t = Math.Clamp(t, 0, 7.99); if (td != t || demo == null) { demo?.Dispose(); demo = Peinture.Demo(t); td = t; } return (demo, false); }
        if (s.Genre == "image") { if (!photos.TryGetValue(o.Src, out var i)) try { photos[o.Src] = i = Medias.Photo(s.Chemin!); } catch (IOException) { return null; } return (i, true); }
        if (!couches.TryGetValue(o.Id, out var c)) return null; int n = c.Neuves; var im = c.Image(); if (c.Neuves > n && o.T == null) neuves++; return im == null ? null : (im, false);
    }
    void Peindre(SKSurface s, int w, int h)
    {
        var c = s.Canvas; c.Clear(new SKColor(13, 14, 15)); double d = e.Duree; if (Joue) { long n = Stopwatch.GetTimestamp(); if (avant != 0) ecarts.Add(Stopwatch.GetElapsedTime(avant, n).TotalMilliseconds); avant = n; } Images++;
        var (L, H) = e.S.Taille; if (toile == null || taille != (L, H) || carte != s.Context) { dessin?.Dispose(); toile?.Dispose(); var i = new SKImageInfo(L, H, SKColorType.Bgra8888, SKAlphaType.Premul); toile = s.Context is GRContext g ? SKSurface.Create(g, true, i) : SKSurface.Create(i); dessin = new(toile); taille = (L, H); carte = s.Context; }
        if (d > 0) Peinture.Composer(dessin!, L, H, e.S, Math.Min(e.T, d - .001), Image); else toile!.Canvas.Clear(SKColors.Black); using var im = toile!.Snapshot(); var r = Cadre(w, h); c.DrawImage(im, new SKRect((float)r.Left, (float)r.Top, (float)r.Right, (float)r.Bottom), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
    }
    /// L'image tient entière dans la place disponible, sans jamais être agrandie au-delà de sa taille.
    Rect Cadre(double w, double h) { var (L, H) = e.S.Taille; double z = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1, px = w / Math.Max(1, ecran.ActualWidth); if (double.IsFinite(px) && px > 0) z = px; double k = Math.Min(z, Math.Min(w / L, h / H)); return new((w - L * k) / 2, (h - H * k) / 2, L * k, H * k); }
    /// Un point de l'aperçu, de 0 à 1 dans l'image.
    public Point Dans(Point p) { var r = Cadre(ecran.ActualWidth, ecran.ActualHeight); return new(Math.Clamp((p.X - r.X) / r.Width, 0, 1), Math.Clamp((p.Y - r.Y) / r.Height, 0, 1)); }
    public string Bilan() { ecarts.Sort(); if (ecarts.Count == 0) return "aucune image affichée"; double P(double q) => ecarts[(int)((ecarts.Count - 1) * q)]; double s = montre.Elapsed.TotalSeconds; var x = couches.Values.FirstOrDefault(c => c.Erreur != null)?.Erreur; return $"{(ecran is SKElement ? "processeur" : "carte graphique")} : {ecarts.Count / s:F0} rafraîchissements/s, {neuves / s:F1} images de vidéo/s, attente habituelle {P(.5):F0} ms, 95 % sous {P(.95):F0} ms, pire {ecarts[^1]:F0} ms{(x != null ? " ERREUR " + x : "")}"; }

    sealed class Piste(Mixeur m, long reste) : ISampleProvider
    { public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(LecteurSon.Hz, 2); public int Read(Span<float> b) { int k = (int)Math.Min(reste, b.Length); m.Lire(b[..k]); reste -= k; return k; } }
}
