using FFmpeg.AutoGen;
using Microsoft.Win32;
using NAudio.Wave;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using SkiaSharp.Views.WPF;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace Zapcut;

/// Une vidéo décodée en avance sur un autre fil, pour ne jamais bloquer la fenêtre.
sealed class Couche : IDisposable
{
    readonly LecteurVideo v; SKBitmap montre, cache; readonly object verrou = new(); double voulu = -1; bool saut, stop, neuf; readonly Thread fil; public double Duree => v.Duree; public string? Erreur;
    public Couche(string f) { v = new(f); SKBitmap B() => new(new SKImageInfo(v.L, v.H, SKColorType.Bgra8888, SKAlphaType.Premul)); montre = B(); cache = B(); fil = new(Boucle) { IsBackground = true }; fil.Start(); }
    public void Aller(double t, bool s = false) { lock (verrou) { voulu = t; saut |= s; Monitor.Pulse(verrou); } }
    void Boucle()
    {
        while (true)
        {
            double t; bool s; lock (verrou) { while (!stop && voulu < 0) Monitor.Wait(verrou); if (stop) return; t = voulu; s = saut; voulu = -1; saut = false; }
            try { lock (cache) if (v.Vers(t, cache, s)) lock (verrou) { (montre, cache) = (cache, montre); neuf = true; } } catch (IOException e) { Erreur = e.Message; }
        }
    }
    public bool Dessiner(Action<SKBitmap> f) { lock (verrou) { f(montre); var n = neuf; neuf = false; return n; } }
    public void Dispose() { lock (verrou) { stop = true; Monitor.Pulse(verrou); } fil.Join(); v.Dispose(); montre.Dispose(); cache.Dispose(); }
}

sealed class Fenetre : Window
{
    readonly FrameworkElement ecran; readonly Slider barre = new() { Minimum = 0, IsMoveToPointEnabled = true, Margin = new(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock heure = new() { Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, MinWidth = 90 }; readonly Button lire = new() { Content = "Lecture", Padding = new(14, 6, 14, 6) }, exporter = new() { Content = "Exporter", Padding = new(14, 6, 14, 6), Margin = new(8, 0, 0, 0) };
    readonly List<Couche> couches = []; readonly int nb, mesure; string? fichier; float[] son = []; double T, depart; bool joue, bouge, occupe; readonly Stopwatch montre = new(); WaveOut? sortie; List<Effet> fx = [];
    readonly List<double> ecarts = []; long avant; int neuves;

    public Fenetre(string? f, int nb, int mesure, bool cpu)
    {
        this.nb = nb; this.mesure = mesure; Title = "Zapcut Natif (essai technique)"; Width = 1100; Height = 740; Background = new SolidColorBrush(Color.FromRgb(12, 42, 46));
        if (cpu) { var e = new SKElement(); e.PaintSurface += (_, a) => Peindre(a.Surface.Canvas, a.Info.Width, a.Info.Height); ecran = e; } else { var e = new SKGLElement(); e.PaintSurface += (_, a) => Peindre(a.Surface.Canvas, a.BackendRenderTarget.Width, a.BackendRenderTarget.Height); ecran = e; }
        var ouvrir = new Button { Content = "Ouvrir une vidéo", Padding = new(14, 6, 14, 6), Margin = new(0, 0, 8, 0) }; System.Windows.Automation.AutomationProperties.SetName(barre, "Position");
        var bas = new DockPanel { Margin = new(12) }; DockPanel.SetDock(ouvrir, Dock.Left); DockPanel.SetDock(lire, Dock.Left); DockPanel.SetDock(exporter, Dock.Right); DockPanel.SetDock(heure, Dock.Right); foreach (UIElement x in new UIElement[] { ouvrir, lire, exporter, heure, barre }) bas.Children.Add(x);
        var tout = new DockPanel(); DockPanel.SetDock(bas, Dock.Bottom); tout.Children.Add(bas); tout.Children.Add(ecran); Content = tout;
        ouvrir.Click += (_, _) => { var d = new OpenFileDialog { Filter = "Vidéos|*.mp4;*.m4v;*.mov;*.mkv;*.webm;*.avi" }; if (d.ShowDialog(this) == true) Charger(d.FileName); };
        lire.Click += (_, _) => { if (joue) Pause(); else Lire(); }; exporter.Click += async (_, _) => await Exporter();
        barre.ValueChanged += (_, _) => { if (bouge) return; Pause(); Placer(barre.Value); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Space) { e.Handled = true; if (joue) Pause(); else Lire(); } };
        AllowDrop = true; Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } l) Charger(l[0]); };
        CompositionTarget.Rendering += (_, _) => Avancer(); Closed += (_, _) => Vider();
        Loaded += (_, _) => { Charger(f ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../app/exemple.mp4"))); if (mesure > 0) Lire(); };
    }
    void Vider() { sortie?.Dispose(); sortie = null; foreach (var c in couches) c.Dispose(); couches.Clear(); }
    void Charger(string f)
    {
        if (occupe) return; Pause(); Vider(); son = [];
        try { for (int i = 0; i < nb; i++) couches.Add(new(f)); if (Lecteur.Contient(f, AVMediaType.AVMEDIA_TYPE_AUDIO)) { using var l = new LecteurSon(f); son = l.Tout(); } else son = Musique(couches[0].Duree); }
        catch (IOException e) { Vider(); if (mesure > 0) throw; MessageBox.Show(this, $"Impossible de lire cette vidéo.\n{e.Message}", "Zapcut"); return; }
        fichier = f; double d = couches[0].Duree; fx = []; for (double t = Math.Min(2, d / 4); t < d; t += 4) fx.Add(Programme.Boum(t)); barre.Maximum = d; Placer(0);
    }
    /// Une vidéo muette reçoit la musique « Énergie », répétée jusqu'à la fin.
    static float[] Musique(double d) { using var l = new LecteurSon(Path.Combine(AppContext.BaseDirectory, "energie.m4a")); var m = l.Tout(); var s = new float[(int)(d * LecteurSon.Hz) * 2]; for (int i = 0; i < s.Length; i++) s[i] = m[i % m.Length]; return s; }
    void Placer(double t) { T = t; foreach (var c in couches) c.Aller(t, true); Montrer(); }
    void Montrer() { bouge = true; barre.Value = T; bouge = false; heure.Text = $"{T:F1} / {barre.Maximum:F1} s"; ecran.InvalidateVisual(); }
    void Lire()
    {
        if (couches.Count == 0 || occupe) return; if (T >= barre.Maximum - .05) Placer(0); depart = T; joue = true; lire.Content = "Pause"; avant = 0;
        if (son.Length > 0) { try { sortie = new WaveOut { BufferMilliseconds = 40 }; sortie.Init(new Piste(son, (int)(T * LecteurSon.Hz) * 2)); sortie.Play(); } catch (NAudio.MmException) { sortie?.Dispose(); sortie = null; } }
        montre.Restart();
    }
    void Pause() { if (!joue) return; joue = false; lire.Content = "Lecture"; sortie?.Dispose(); sortie = null; }
    void Avancer()
    {
        if (!joue) { ecran.InvalidateVisual(); return; }
        /* Le son donne l'heure quand il y en a un : l'image le suit et ne se décale pas. */
        T = depart + (sortie != null ? sortie.GetPosition() / (double)(LecteurSon.Hz * 8) : montre.Elapsed.TotalSeconds);
        if (mesure > 0 && montre.Elapsed.TotalSeconds > mesure) { Bilan(); return; }
        if (T >= barre.Maximum) { if (mesure > 0) { Pause(); Placer(0); Lire(); return; } T = barre.Maximum; Pause(); }
        foreach (var c in couches) c.Aller(T); Montrer();
    }
    void Peindre(SKCanvas c, int w, int h)
    {
        c.Clear(new SKColor(12, 42, 46)); if (couches.Count == 0) return; if (joue) { long n = Stopwatch.GetTimestamp(); if (avant != 0) ecarts.Add(Stopwatch.GetElapsedTime(avant, n).TotalMilliseconds); avant = n; }
        float k = Math.Min(w / 1280f, h / 720f); c.Save(); c.Translate((w - 1280 * k) / 2, (h - 720 * k) / 2); c.Scale(k); c.ClipRect(new(0, 0, 1280, 720));
        Dessin(c, T); c.Restore();
    }
    void Dessin(SKCanvas c, double t) => Effets.Composer(c, 1280, 720, k => { for (int i = 0; i < couches.Count; i++) { int n = i; if (couches[i].Dessiner(b => { if (n == 0) Programme.Fond(k, b, 1280, 720); else { k.Save(); k.Translate(40 + 420 * (n - 1), 440); k.Scale(.3f); Programme.Fond(k, b, 1280, 720); k.Restore(); } }) && i == 0) neuves++; } }, fx, t);
    void Bilan()
    {
        ecarts.Sort(); double P(double q) => ecarts[(int)((ecarts.Count - 1) * q)]; Console.WriteLine($"{(ecran is SKElement ? "processeur" : "carte graphique")}, {nb} vidéo(s) : {ecarts.Count / (double)mesure:F0} rafraîchissements/s, {neuves / (double)mesure:F1} images de vidéo/s, attente habituelle {P(.5):F0} ms, 95 % sous {P(.95):F0} ms, pire {ecarts[^1]:F0} ms{(couches.Any(c => c.Erreur != null) ? " ERREUR " + couches.First(c => c.Erreur != null).Erreur : "")}"); joue = false; Close();
    }
    async Task Exporter()
    {
        if (fichier == null || occupe) return; Pause(); var d = new SaveFileDialog { Filter = "Vidéo MP4|*.mp4", FileName = "zapcut.mp4" }; if (d.ShowDialog(this) != true) return; occupe = true; exporter.IsEnabled = false; string f = fichier; double fin = barre.Maximum; var l = fx; var s = son.Length > 0 ? son : new float[(int)(fin * LecteurSon.Hz) * 2];
        try
        {
            await Task.Run(() => { using var v = new LecteurVideo(f); using var im = new SKBitmap(new SKImageInfo(v.L, v.H, SKColorType.Bgra8888, SKAlphaType.Premul)); Export.Creer(d.FileName, 1280, 720, fin, s, (c, t) => { v.Vers(t, im); Effets.Composer(c, 1280, 720, k => Programme.Fond(k, im, 1280, 720), l, t); }, Export.Encodeur(), avance: p => Dispatcher.BeginInvoke(() => exporter.Content = $"{p:P0}")); });
            MessageBox.Show(this, "Ta vidéo est prête.", "Zapcut");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { MessageBox.Show(this, e.Message, "Zapcut"); }
        finally { occupe = false; exporter.IsEnabled = true; exporter.Content = "Exporter"; }
    }
    sealed class Piste(float[] s, int i) : ISampleProvider
    {
        int pos = i; public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(LecteurSon.Hz, 2);
        public int Read(Span<float> b) { int k = Math.Clamp(s.Length - pos, 0, b.Length); s.AsSpan(Math.Min(pos, s.Length), k).CopyTo(b); pos += k; return k; }
    }
}
