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

/// Un plan décodé sur son propre fil, pour ne jamais bloquer la fenêtre.
sealed class LecteurPlan
{
    readonly object verrou = new(); double voulu = -1; bool saut = true, stop; SKImage? montre, prochaine; public int Neuves; public string? Erreur; public Action? Prete;
    public LecteurPlan(string f) => new Thread(() => Boucle(f)) { IsBackground = true }.Start();
    public void Aller(double t, bool s) { lock (verrou) { voulu = Math.Max(0, t); saut |= s; Monitor.Pulse(verrou); } }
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

/// La fenêtre d'essai. La vraie interface, la même que la version actuelle, arrive aux étapes 4 et 5.
sealed class Fenetre : Window
{
    readonly FrameworkElement ecran; readonly Slider barre = new() { Minimum = 0, IsMoveToPointEnabled = true, Margin = new(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center }; readonly TextBlock heure = new() { Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, MinWidth = 90 };
    readonly Button lire = B("Lecture"), exporter = B("Exporter"); readonly ComboBox effet = new() { MinWidth = 170, Margin = new(0, 0, 12, 0) }, couleur = new() { MinWidth = 120, Margin = new(0, 0, 12, 0) }, texte = new() { MinWidth = 120, Margin = new(0, 0, 12, 0) };
    readonly Dictionary<double, LecteurPlan> couches = []; readonly Dictionary<string, SKImage> photos = []; readonly int nb, mesure; Projet p = new(); float[] son = []; double T, depart; bool joue, bouge, occupe, remplit; readonly Stopwatch montre = new(); WaveOut? sortie; SKImage? demo; double td = -1; SKSurface? toile; Cx? dessin; GRRecordingContext? carte; (int, int) taille;
    readonly List<double> ecarts = []; long avant; int neuves;
    static Button B(string t) => new() { Content = t, Padding = new(14, 6, 14, 6), Margin = new(0, 0, 8, 0) };

    public Fenetre(string? f, int nb, int mesure, bool cpu)
    {
        this.nb = nb; this.mesure = mesure; Title = "Zapcut Natif (essai)"; Width = 1100; Height = 780; Background = new SolidColorBrush(Color.FromRgb(12, 42, 46));
        if (cpu) { var e = new SKElement(); e.PaintSurface += (_, a) => Peindre(a.Surface, a.Info.Width, a.Info.Height); ecran = e; } else { var e = new SKGLElement(); e.PaintSurface += (_, a) => Peindre(a.Surface, a.BackendRenderTarget.Width, a.BackendRenderTarget.Height); ecran = e; }
        Button ouvrir = B("Ouvrir"), garder = B("Enregistrer le projet"); System.Windows.Automation.AutomationProperties.SetName(barre, "Position"); static Label E(string t, Control c) => new() { Content = t, Target = c, Foreground = Brushes.White, Padding = new(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        var haut = new WrapPanel { Margin = new(12, 12, 12, 8) }; foreach (UIElement x in new UIElement[] { ouvrir, garder, E("Effet", effet), effet, E("Couleurs", couleur), couleur, E("Texte", texte), texte }) haut.Children.Add(x);
        var bas = new DockPanel { Margin = new(12) }; DockPanel.SetDock(lire, Dock.Left); DockPanel.SetDock(exporter, Dock.Right); DockPanel.SetDock(heure, Dock.Right); foreach (UIElement x in new UIElement[] { lire, exporter, heure, barre }) bas.Children.Add(x);
        var tout = new DockPanel(); DockPanel.SetDock(haut, Dock.Top); DockPanel.SetDock(bas, Dock.Bottom); tout.Children.Add(haut); tout.Children.Add(bas); tout.Children.Add(ecran); Content = tout;
        void Liste(ComboBox c, IEnumerable<(string k, string n)> l, Action<string> f2) { c.DisplayMemberPath = "Value"; c.SelectedValuePath = "Key"; foreach (var (k, n) in l) c.Items.Add(new KeyValuePair<string, string>(k, n)); c.SelectionChanged += (_, _) => { if (!remplit && c.SelectedValue is string k) { f2(k); Placer(0); Lire(); } }; }
        Liste(effet, Catalogue.Origine.Concat(Catalogue.Libs["zapcut"].Cles).Select(k => (k, Catalogue.Fx[k].Nom)).Prepend(("", "Aucun")), k => { p.S.Fx.Clear(); if (k != "") for (double t = .5, d = Catalogue.Fx[k].Duree; t < p.S.Duree; t += d + .7) p.S.Fx.Add(new() { Type = k, T = t, D = d, Seed = 1 + t * 1000 }); });
        Liste(couleur, [("aucun", "Normal"), ("cinema", "Cinéma"), ("chaud", "Chaud"), ("froid", "Froid"), ("nb", "Noir et blanc"), ("retro", "Rétro")], k => p.S.Look = k);
        Liste(texte, [("", "Aucun"), ("impact", "Impact"), ("doux", "Doux"), ("machine", "Machine"), ("secoue", "Secoué")], k => { p.S.Texts.Clear(); if (k != "") for (double t = .3; t < p.S.Duree; t += 2.5) p.S.Texts.Add(new() { Text = "Zapcut natif", Style = k, T = t, D = 2 }); });
        ouvrir.Click += (_, _) => { var d = new OpenFileDialog { Filter = Medias.Filtre }; if (d.ShowDialog(this) == true) Charger(d.FileName); };
        garder.Click += (_, _) => { var d = new SaveFileDialog { Filter = "Projet Zapcut|*.zapcut", FileName = "mon-projet.zapcut" }; if (d.ShowDialog(this) == true) try { p.Enregistrer(d.FileName); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Dire(e.Message); } };
        lire.Click += (_, _) => { if (joue) Pause(); else Lire(); }; exporter.Click += async (_, _) => await Exporter(); barre.ValueChanged += (_, _) => { if (bouge) return; Pause(); Placer(barre.Value); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Space && e.OriginalSource is not ComboBoxItem) { e.Handled = true; if (joue) Pause(); else Lire(); } }; AllowDrop = true; Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } l) Charger(l[0]); };
        CompositionTarget.Rendering += (_, _) => Avancer(); Closed += (_, _) => { sortie?.Dispose(); Vider(); };
        Loaded += (_, _) => { Charger(f == null ? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../app/exemple.mp4")) : Path.GetFullPath(f)); if (mesure > 0) Lire(); };
    }
    void Dire(string t) => MessageBox.Show(this, t, "Zapcut");
    void Vider() { foreach (var c in couches.Values) c.Fermer(); couches.Clear(); foreach (var i in photos.Values) i.Dispose(); photos.Clear(); }
    void Charger(string f)
    {
        if (occupe) return; Pause(); Projet? n;
        try { n = f.EndsWith(".zapcut", StringComparison.OrdinalIgnoreCase) ? Projet.Ouvrir(f, l => MessageBox.Show(this, $"Ce projet utilise des fichiers du réseau :\n{string.Join("\n", l.Take(4))}\n\nOuvre-les seulement si tu connais cet emplacement.", "Zapcut", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK) : Programme.Simple(f); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { if (mesure > 0) throw; Dire(e.Message); return; }
        if (n == null) return; if (n.Perdus.Count > 0) Dire($"Fichiers introuvables : {string.Join(", ", n.Perdus)}"); Vider(); p = n; son = []; double d = p.S.Duree;
        if (!f.EndsWith(".zapcut", StringComparison.OrdinalIgnoreCase)) { for (double t = Math.Min(2, d / 4); t < d; t += 4) p.S.Fx.Add(Programme.Boum(t)); for (int i = 1; i < nb; i++) p.S.Over.Add(new() { Src = "s1", T = 0, Out = d, N = i % 2 + 1, Z = .3, X = .2 + .3 * (i - 1), Y = .75 }); }
        try { if (d > 0) { var s = p.Src.GetValueOrDefault("s1"); if (p.S.Clips.Count == 1 && s is { Genre: "video", Chemin: { } c } && Lecteur.Contient(c, AVMediaType.AVMEDIA_TYPE_AUDIO)) { using var l = new LecteurSon(c); son = l.Tout(); } else son = Musique(d); } } catch (IOException e) { Dire(e.Message); }
        remplit = true; effet.SelectedIndex = couleur.SelectedIndex = texte.SelectedIndex = -1; remplit = false; barre.Maximum = d; Placer(0);
    }
    /// Une vidéo muette ou un projet reçoit la musique « Énergie » : le vrai mixage des pistes arrive à l'étape 3.
    static float[] Musique(double d) { using var l = new LecteurSon(Path.Combine(AppContext.BaseDirectory, "energie.m4a")); var m = l.Tout(); var s = new float[(int)(d * LecteurSon.Hz) * 2]; for (int i = 0; i < s.Length; i++) s[i] = m[i % m.Length]; return s; }
    void Placer(double t) { T = t; Suivre(true); Montrer(); }
    /// Fait avancer les vidéos visibles, prépare celle qui suit et ferme les autres.
    void Suivre(bool saut)
    {
        var utiles = new HashSet<double>(); void V(Plan o, double q, bool s) { if (p.Src[o.Src] is not { Genre: "video", Chemin: { } f } || !utiles.Add(o.Id)) return; if (!couches.TryGetValue(o.Id, out var c)) couches[o.Id] = c = new(f) { Prete = () => Dispatcher.BeginInvoke(ecran.InvalidateVisual) }; else if (q < 0) return; c.Aller(o.In + Math.Max(0, q) * o.Speed, s); }
        if (p.S.A(T) is { } a) { V(a.c, T - a.s, saut); if (p.S.A(T + 1) is { } b) V(b.c, T - b.s, false); } foreach (var o in p.S.Over) if (T >= o.T - 1 && T < o.T + o.Duree) V(o, T - o.T!.Value, saut);
        foreach (var k in couches.Keys.Except(utiles).ToList()) { couches[k].Fermer(); couches.Remove(k); }
    }
    void Montrer() { bouge = true; barre.Value = T; bouge = false; heure.Text = $"{T:F1} / {barre.Maximum:F1} s"; ecran.InvalidateVisual(); }
    void Lire()
    {
        if (p.S.Duree <= 0 || occupe) return; Pause(); if (T >= barre.Maximum - .05) Placer(0); depart = T; joue = true; lire.Content = "Pause"; avant = 0;
        if (son.Length > 0) { try { sortie = new WaveOut { BufferMilliseconds = 40 }; sortie.Init(new Piste(son, (int)(T * LecteurSon.Hz) * 2)); sortie.Play(); } catch (NAudio.MmException) { sortie?.Dispose(); sortie = null; } }
        montre.Restart();
    }
    void Pause() { if (!joue) return; joue = false; lire.Content = "Lecture"; sortie?.Dispose(); sortie = null; }
    void Avancer()
    {
        if (!joue) return;
        /* Le son donne l'heure quand il y en a un : l'image le suit et ne se décale pas. */
        T = depart + (sortie != null ? sortie.GetPosition() / (double)(LecteurSon.Hz * 8) : montre.Elapsed.TotalSeconds); if (mesure > 0 && montre.Elapsed.TotalSeconds > mesure) { Bilan(); return; }
        if (T >= barre.Maximum) { T = barre.Maximum; Pause(); } Suivre(false); Montrer();
    }
    (SKImage, bool)? Image(Plan o, double t)
    {
        var s = p.Src[o.Src]; if (s.Genre == "demo") { t = Math.Clamp(t, 0, 7.99); if (td != t || demo == null) { demo?.Dispose(); demo = Peinture.Demo(t); td = t; } return (demo, false); }
        if (s.Genre == "image") { if (!photos.TryGetValue(o.Src, out var i)) photos[o.Src] = i = Medias.Photo(s.Chemin!); return (i, true); }
        if (!couches.TryGetValue(o.Id, out var c)) return null; int n = c.Neuves; var im = c.Image(); if (c.Neuves > n && o.T == null) neuves++; return im == null ? null : (im, false);
    }
    void Peindre(SKSurface e, int w, int h)
    {
        var c = e.Canvas; c.Clear(new SKColor(12, 42, 46)); if (p.S.Duree <= 0) return; if (joue) { long n = Stopwatch.GetTimestamp(); if (avant != 0) ecarts.Add(Stopwatch.GetElapsedTime(avant, n).TotalMilliseconds); avant = n; }
        var (L, H) = p.S.Taille; if (toile == null || taille != (L, H) || carte != e.Context) { dessin?.Dispose(); toile?.Dispose(); var i = new SKImageInfo(L, H, SKColorType.Bgra8888, SKAlphaType.Premul); toile = e.Context is GRContext g ? SKSurface.Create(g, true, i) : SKSurface.Create(i); dessin = new(toile); taille = (L, H); carte = e.Context; }
        Peinture.Composer(dessin!, L, H, p.S, Math.Min(T, p.S.Duree - .001), Image); using var im = toile.Snapshot(); float k = Math.Min(w / (float)L, h / (float)H); c.DrawImage(im, SKRect.Create((w - L * k) / 2, (h - H * k) / 2, L * k, H * k), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
    }
    void Bilan() { ecarts.Sort(); double P(double q) => ecarts[(int)((ecarts.Count - 1) * q)]; var e = couches.Values.FirstOrDefault(c => c.Erreur != null)?.Erreur; Console.WriteLine($"{(ecran is SKElement ? "processeur" : "carte graphique")}, {nb} vidéo(s) : {ecarts.Count / (double)mesure:F0} rafraîchissements/s, {neuves / (double)mesure:F1} images de vidéo/s, attente habituelle {P(.5):F0} ms, 95 % sous {P(.95):F0} ms, pire {ecarts[^1]:F0} ms{(e != null ? " ERREUR " + e : "")}"); joue = false; Close(); }
    async Task Exporter()
    {
        if (p.S.Duree <= 0 || occupe) return; Pause(); var d = new SaveFileDialog { Filter = "Vidéo MP4|*.mp4", FileName = "zapcut.mp4" }; if (d.ShowDialog(this) != true) return; occupe = true; IsEnabled = false;
        try { await Task.Run(() => Export.Projet(d.FileName, p, son, Export.Encodeur(), q => Dispatcher.BeginInvoke(() => exporter.Content = $"{q:P0}"))); Dire("Ta vidéo est prête."); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Dire(e.Message); }
        finally { occupe = false; IsEnabled = true; exporter.Content = "Exporter"; }
    }
    sealed class Piste(float[] s, int i) : ISampleProvider
    { int pos = i; public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(LecteurSon.Hz, 2); public int Read(Span<float> b) { int k = Math.Clamp(s.Length - pos, 0, b.Length); s.AsSpan(Math.Min(pos, s.Length), k).CopyTo(b); pos += k; return k; } }
}
