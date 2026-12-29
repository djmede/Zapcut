using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Zapcut;

/// La fenêtre de Zapcut : l'image, la barre de lecture, la bande et les fenêtres posées par-dessus. Le panneau de droite est dans Panneau.cs.
sealed partial class Fenetre : Window
{
    public static string Dossier = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Zapcut"); static string Dernier => Path.Combine(Dossier, "dernier.zapcut");
    /// Le montage à rouvrir : le nôtre, sinon celui laissé par la version Electron (0.6.0 et avant), dans le même dossier.
    internal static string? ARouvrir => new[] { Dernier, Path.Combine(Dossier, "dernier-projet.json") }.FirstOrDefault(File.Exists);
    static string Vu => Path.Combine(Dossier, "bienvenue");
    internal readonly Edition e = new(); internal readonly Apercu apercu; readonly Grid racine = new(), app = new(); readonly DockPanel tete = new() { Margin = new(12, 8, 12, 8) }, barre = new() { Margin = new(12, 6, 12, 6), LastChildFill = true }; readonly Grid scene = new() { ClipToBounds = true }; readonly DockPanel panneau = new() { ClipToBounds = true };
    readonly Border dit, voile = new() { Visibility = Visibility.Collapsed }; readonly TextBlock message = new() { FontSize = 15, TextWrapping = TextWrapping.Wrap }, heure = new() { FontSize = 14, Foreground = Ui.C("dim"), VerticalAlignment = VerticalAlignment.Center, Margin = new(10, 0, 0, 0) };
    readonly Curseur position = new(0, 1, .01, 0) { Margin = new(10, 0, 0, 0) }; readonly ButtonBase annuler, retablir, exporter, lire; readonly System.Windows.Shapes.Path triangle = new() { Fill = Ui.C("bg"), Data = Geometry.Parse(Lecture) }; const string Lecture = "M7,4 L20,12 L7,20 Z", Arret = "M6,4 h4 v16 H6 Z M14,4 h4 v16 h-4 Z";
    readonly ScrollViewer bande = new() { MaxHeight = 168, Background = Ui.C("bande"), HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }; readonly Grid pistes = new() { Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left }; readonly Dictionary<string, Canvas> rangs = []; readonly System.Windows.Shapes.Rectangle tetelecture = new() { Fill = Brushes.White, Width = 2, HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false }; readonly TranslateTransform ici = new();
    readonly DispatcherTimer silence = new() { Interval = TimeSpan.FromSeconds(3.8) }, garde = new() { Interval = TimeSpan.FromMilliseconds(600) }; readonly int mesure; double pps = 40; bool bouge, pret, occupe; string? video; CancellationTokenSource? stopExport; readonly System.Windows.Shapes.Ellipse pastille; readonly ButtonBase reglages;
    /* Les fenêtres de Windows, remplacées pendant l'essai automatique. */
    internal Func<string, bool, string[]> Demander; internal Func<string, string, string?> Destination;

    public Fenetre(string? fichier, int nb, int mesure, bool cpu)
    {
        this.mesure = mesure; Title = "Zapcut"; Width = 1280; Height = 820; MinWidth = 420; MinHeight = 600; WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = Ui.C("bg"); Foreground = Ui.C("ink"); FontFamily = Ui.Rubik; FontSize = 16; Focusable = true; FocusVisualStyle = null; UseLayoutRounding = true;
        Demander = (f, n) => { var d = new OpenFileDialog { Filter = f, Multiselect = n }; return d.ShowDialog(this) == true ? d.FileNames : []; }; Destination = (f, n) => { var d = new SaveFileDialog { Filter = f, FileName = n }; return d.ShowDialog(this) == true ? d.FileName : null; };
        var ex = Path.Combine(AppContext.BaseDirectory, "exemple.mp4"); if (Medias.Examiner(ex) is { } s) Projet.Exemple = s with { Nom = "Exemple" }; e.Ouvrir(Projet.Depart()); e.T = 4.78;
        apercu = new(e, cpu) { Avance = () => { Tete(); Niveaux(); }, Etat = () => { triangle.Data = Geometry.Parse(apercu!.Joue ? Arret : Lecture); Ui.Nom(lire!, apercu.Joue ? "Pause" : "Lecture"); Niveaux(); } };

        /* En-tête */
        System.Windows.Shapes.Path T(string d) { var p = Ui.Icone(d); p.StrokeThickness = 2.2; return p; } ButtonBase Ic(string nom, Action f, params System.Windows.Shapes.Path[] d) { var b = Ui.Btn(Ui.Icone22(d), f, nom: nom); b.Width = 44; b.Padding = new(0); return b; }
        annuler = Ic("Annuler", () => Sauter(e.Annuler), T("M9,4 L4,9 L9,14 M4,9 H14 A6,6 0 0 1 14,21")); retablir = Ic("Rétablir", () => Sauter(e.Retablir), T("M15,4 L20,9 L15,14 M20,9 H10 A6,6 0 0 0 10,21"));
        pastille = new() { Width = 11, Height = 11, Fill = Ui.C("hot"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, -5, -6, 0), IsHitTestVisible = false, Visibility = Visibility.Collapsed }; var regl = reglages = Ic("Réglages", OuvrirReglages, T("M4,7 h9 M17,7 h3 M4,17 h3 M11,17 h9"), T("M13,7 a2,2 0 1 0 4,0 a2,2 0 1 0 -4,0"), T("M7,17 a2,2 0 1 0 4,0 a2,2 0 1 0 -4,0")); exporter = Ui.Btn("Exporter", async () => await Exporter(), "Fort");
        tete.Children.Add(new TextBlock { Text = "Zapcut", FontSize = 19, FontWeight = FontWeights.Black, VerticalAlignment = VerticalAlignment.Center }); var droite = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; foreach (var b in new[] { boutonPro = (ToggleButton)Ui.Btn("Pro", () => { apercu.Pause(); ChangerMode(!pro); }, "Mode", false), annuler, retablir, regl, exporter }) { if (droite.Children.Count > 0) b.Margin = new(6, 0, 0, 0); droite.Children.Add(b); } tete.Children.Add(droite);
        /* Image, message, barre */
        dit = new Border { Child = message, Background = Ui.Hex("#ee071c1f"), CornerRadius = new(12), Padding = new(14, 8, 14, 8), Margin = new(12, 0, 12, 10), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Visibility = Visibility.Collapsed, IsHitTestVisible = false }; AutomationProperties.SetLiveSetting(message, AutomationLiveSetting.Polite);
        scene.Children.Add(apercu); scene.Children.Add(dit); Ui.Nom(apercu, "Aperçu de la vidéo"); lire = Ui.Btn(Ui.Icone22(triangle), Basculer, "Rond", nom: "Lecture"); Ui.Nom(position, "Position dans la vidéo"); DockPanel.SetDock(lire, Dock.Left); DockPanel.SetDock(heure, Dock.Right); barre.Children.Add(lire); barre.Children.Add(heure); barre.Children.Add(position); position.ValueChanged += (_, a) => { if (!bouge) Aller(a.NewValue); };
        /* Bande */
        var pile = new StackPanel { Margin = new(12, 6, 12, 8) }; foreach (var k in new[] { "over", "clip", "aud", "fx", "text" }) pile.Children.Add(rangs[k] = new Canvas { Margin = new(0, k == "clip" ? 0 : 4, 0, 0) }); rangs["clip"].Height = 46; tetelecture.RenderTransform = ici; tetelecture.Margin = new(12, 0, 0, 0); pistes.Children.Add(pile); pistes.Children.Add(tetelecture); bande.Content = pistes; bande.SizeChanged += (_, a) => { if (a.WidthChanged) Bande(); }; Souris();
        Ia.Charger(); Bibliotheques.Charger(); LireChoixVoix(); ConstruirePanneau(); ConstruireTimeline(); bande.ScrollChanged += Defiler; defile.ScrollChanged += Defiler; try { if (mesure == 0 && File.Exists(Mode)) pro = File.ReadAllText(Mode) == "pro"; } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } { var g = new Grid(); var ic = (UIElement)regl.Content; regl.Content = null; g.Children.Add(ic); g.Children.Add(pastille); regl.Content = g; } foreach (UIElement x in new UIElement[] { tete, scene, barre, bande, panneau, atelier, inspecteur }) app.Children.Add(x); racine.Children.Add(app); racine.Children.Add(voile); Content = racine; Disposer(1280, 780); racine.SizeChanged += (_, a) => { Disposer(a.NewSize.Width, a.NewSize.Height); if (pro && a.PreviousSize.Width >= 1000 != a.NewSize.Width >= 1000) Panneau(); };
        silence.Tick += (_, _) => { silence.Stop(); dit.Visibility = Visibility.Collapsed; }; garde.Tick += (_, _) => { garde.Stop(); Sauver(); }; PreviewKeyDown += Touche; AllowDrop = true; Drop += async (_, a) => { if (voile.Visibility != Visibility.Visible && a.Data.GetData(DataFormats.FileDrop) is string[] l) await Ajouter(l); };
        Closing += (_, a) => { stopExport?.Cancel(); vxStop?.Cancel(); arret?.Cancel(); if (garde.IsEnabled) { garde.Stop(); Sauver(); } }; Closed += (_, _) => { apercu.Fermer(); OublierVideo(); };
        Loaded += async (_, _) =>
        {
            if (pro) ChangerMode(true); else Tout(); Focus();
            if (fichier != null) { if (EstProjet(fichier)) await OuvrirProjet(Path.GetFullPath(fichier), false); else await Ajouter([Path.GetFullPath(fichier)]); } else if (mesure == 0) { if (ARouvrir is { } dp) await OuvrirProjet(dp, true); if (!File.Exists(Vu)) Bienvenue(); } pret = mesure == 0;
            if (mesure > 0) { for (int i = 1; i < nb; i++) e.S.Over.Add(new() { Src = e.S.Clips[0].Src, T = 0, Out = e.S.Clips[0].Out, N = i % 2 + 1, Z = .3, X = .2 + .3 * (i - 1), Y = .75 }); for (double t = 2; t < e.Duree; t += 4) e.S.Fx.Add(Programme.Boum(t)); e.T = 0; Tout(); await Task.Delay(1500); apercu.Lire(); await Task.Delay(mesure * 1000); Console.WriteLine(apercu.Bilan()); Close(); }
        };
    }
    /// Panneau à droite dès 860 de large, sinon tout s'empile.
    void Disposer(double w, double h)
    {
        bool large = w >= 860, trois = pro && w >= 1000; app.RowDefinitions.Clear(); app.ColumnDefinitions.Clear(); void R(GridLength h, double min = 0) => app.RowDefinitions.Add(new() { Height = h, MinHeight = min }); static void Mettre(UIElement x, int r, int c, int rs, int cs) { Grid.SetRow(x, r); Grid.SetColumn(x, c); Grid.SetRowSpan(x, rs); Grid.SetColumnSpan(x, cs); }
        if (trois)
        {
            app.ColumnDefinitions.Add(new() { Width = new(340) }); app.ColumnDefinitions.Add(new()); app.ColumnDefinitions.Add(new() { Width = new(320) }); R(GridLength.Auto); R(new(1, GridUnitType.Star)); R(GridLength.Auto); R(new(Math.Max(180, h * .42)));
            Mettre(tete, 0, 0, 1, 3); Mettre(panneau, 1, 0, 2, 1); Mettre(scene, 1, 1, 1, 1); Mettre(barre, 2, 1, 1, 1); Mettre(inspecteur, 1, 2, 2, 1); Mettre(atelier, 3, 0, 1, 3); return;
        }
        if (pro) { R(GridLength.Auto); R(new(Math.Max(110, h * .26))); R(GridLength.Auto); R(new(Math.Max(150, h * .36))); R(new(1, GridUnitType.Star)); int i = 0; foreach (var x in new UIElement[] { tete, scene, barre, atelier, panneau }) Mettre(x, i++, 0, 1, 1); return; }
        if (large) { app.ColumnDefinitions.Add(new()); app.ColumnDefinitions.Add(new() { Width = new(400) }); } R(GridLength.Auto); R(large ? new(1, GridUnitType.Star) : new(Math.Max(130, h * .38))); R(GridLength.Auto); R(GridLength.Auto); if (!large) R(new(1, GridUnitType.Star));
        Mettre(tete, 0, 0, 1, large ? 2 : 1); Mettre(scene, 1, 0, 1, 1); Mettre(barre, 2, 0, 1, 1); Mettre(bande, 3, 0, 1, 1); Mettre(panneau, large ? 1 : 4, large ? 1 : 0, large ? 3 : 1, 1);
    }

    /* ---------- outils communs ---------- */
    internal bool Occupee => occupe || stopExport != null || voile.Visibility == Visibility.Visible; internal bool Bouge => niveaux.Any(n => n.h.ScaleY > 0);
    internal string Message => dit.Visibility == Visibility.Visible ? message.Text : "";
    void Dire(string t) { message.Text = t; dit.Visibility = Visibility.Visible; silence.Stop(); silence.Start(); (UIElementAutomationPeer.FromElement(message) ?? UIElementAutomationPeer.CreatePeerForElement(message))?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged); }
    void Tout() { Bande(); Panneau(); Outils(); apercu.Placer(); }
    void Outils() { annuler.IsEnabled = e.PeutAnnuler; retablir.IsEnabled = e.PeutRefaire; exporter.IsEnabled = e.Duree > 0; if (pret) { garde.Stop(); garde.Start(); } }
    void Agir(Action f) { apercu.Pause(); e.Agir(f); Tout(); }
    void Faire(Action f) { apercu.Pause(); f(); Tout(); }
    void Sauter(Func<bool> f) { apercu.Pause(); if (f()) { e.T = Math.Clamp(e.T, 0, Math.Max(0, e.Duree - .001)); Tout(); } }
    void Aller(double t) { apercu.Pause(); e.T = Math.Clamp(t, 0, Math.Max(0, e.Duree - .001)); apercu.Placer(); Tete(); }
    void Basculer() { if (apercu.Joue) apercu.Pause(); else apercu.Lire(); }
    void Couper() => Agir(() => { if (!e.CouperIci()) Dire("Place le curseur au milieu d'un élément"); });
    void Rogner(bool fin) => Faire(() => { if (!e.Rogner(fin)) Dire("Place le curseur dans l'élément"); });
    /// Garde le montage en cours : il revient tout seul à la prochaine ouverture.
    void Sauver() { try { Directory.CreateDirectory(Dossier); e.P.Enregistrer(Dernier); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } }

    void Touche(object _, KeyEventArgs a)
    {
        if (voile.Visibility == Visibility.Visible) { if (a.Key == Key.Escape && stopExport == null && pret) FermerVoile(); return; } if (a.OriginalSource is TextBoxBase or ComboBox or ComboBoxItem) return; bool c = Keyboard.Modifiers.HasFlag(ModifierKeys.Control), maj = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift), curseur = a.OriginalSource is Slider; if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) return;
        Action? f = c ? a.Key switch { Key.Z when maj => () => Sauter(e.Retablir), Key.Z => () => Sauter(e.Annuler), Key.Y => () => Sauter(e.Retablir), Key.C when e.Choisi != null => () => { e.Copier(); Dire("Copié"); }, Key.V => () => Faire(e.Coller), Key.D => () => Faire(e.Dupliquer), Key.K => Couper, _ => null }
            : a.Key switch { Key.Space when a.OriginalSource is not ButtonBase => Basculer, Key.Delete or Key.Back when e.Choisi != null => () => Faire(e.Supprimer), Key.Left when !curseur => () => Aller(e.T - (maj ? 1 : 1 / 30.0)), Key.Right when !curseur => () => Aller(e.T + (maj ? 1 : 1 / 30.0)), Key.Home when !curseur => () => Aller(0), Key.End when !curseur => () => Aller(e.Duree), Key.S => Couper, Key.Q => () => Rogner(false), Key.W => () => Rogner(true), Key.N => () => Aimanter(true), _ => null };
        if (f != null) { a.Handled = true; f(); }
    }

    /* ---------- bande ---------- */
    void Tete() { if (pro) TetePro(); double D = e.Duree; bouge = true; position.Maximum = D > 0 ? D : 1; position.Value = e.T; bouge = false; heure.Text = $"{Edition.Fr(e.T)} / {Edition.Fr(D)} s"; ici.X = e.T * pps; if (apercu.Joue && (ici.X < bande.HorizontalOffset || ici.X > bande.HorizontalOffset + bande.ViewportWidth - 60)) bande.ScrollToHorizontalOffset(ici.X - 60); }
    /// Un élément tel qu'il est dessiné : place, taille, nom, choisi ou non, image, images clés, et pour un son le début et la largeur de son dessin.
    readonly record struct Vue(double X, double L, double Y, double H, string Txt, bool Choisi, BitmapSource? Im = null, string Cles = "", double Ix = 0, double Il = 0);
    readonly Dictionary<(string, double), (ButtonBase b, Vue v)> elements = [];
    static readonly Dictionary<string, (Brush fond, Brush encre)> Genres = new() { ["clip"] = (Ui.C("hi"), Ui.C("ink")), ["over"] = (Ui.Hex("#ffd9a0"), Ui.Hex("#33200c")), ["aud"] = (Ui.Hex("#7fcfb4"), Ui.Hex("#062a20")), ["fx"] = (Ui.C("hot"), Ui.C("brun")), ["text"] = (Ui.C("sky"), Ui.Hex("#06262d")) };
    /// Un long montage a des milliers d'éléments : seuls existent ceux proches de l'écran, plus celui qu'on a choisi, et on ne touche qu'à ceux qui changent.
    ScrollViewer Bandeau => pro ? defile : bande; double dessine; internal ScrollViewer Rouleau => Bandeau; internal double PxS => pro ? zoom : pps;
    void Defiler(object x, ScrollChangedEventArgs a) { if (x == Bandeau && Math.Abs(Bandeau.HorizontalOffset - dessine) > Bandeau.ActualWidth / 2 && !pistes.IsMouseCaptured && !voies.IsMouseCaptured) Bande(); }
    bool Loin((string, double) id, Vue v) { double w = Math.Max(800, Bandeau.ActualWidth), x = Bandeau.HorizontalOffset; return !v.Choisi && (v.X > x + 2 * w || v.X + v.L < x - w) && elements.GetValueOrDefault(id).b is not { IsKeyboardFocused: true }; }
    void Bloc(HashSet<(string, double)> vues, Canvas ou, string k, object o, Vue v)
    {
        var id = (k, Edition.IdDe(o)); if (Loin(id, v) || !vues.Add(id)) return; var (b, a) = elements.GetValueOrDefault(id); bool neuf = b == null, image = k == "clip" || pro && k == "over", poignees = pro && Bord(v.L) != Bord(a.L);
        if (b == null) { b = Ui.Btn("", () => { }, "Element"); b.Click += (x, _) => { var (k2, o2) = ((string, object))((ButtonBase)x).Tag; if (pro) { e.Choisir(k2, o2); phraseOuverte = false; Montrer(); } else Toucher(o2, k2, null); }; b.Foreground = image ? Ui.C("ink") : Genres[k].encre; if (pro) { b.FontSize = 12; b.Padding = new(0); b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.VerticalContentAlignment = VerticalAlignment.Stretch; } ou.Children.Add(b); }
        b.Tag = (k, o); if (!neuf && a == v) return; elements[id] = (b, v); b.Width = v.L; b.Height = v.H; Canvas.SetLeft(b, v.X); Canvas.SetTop(b, v.Y); if (!neuf && !poignees && a == v with { X = a.X, Y = a.Y, L = a.L }) return;
        Ui.Nom(b, v.Txt); var g = new Grid(); if (v.Il > 0 && v.Im != null) g.Children.Add(new Border { Margin = new(2), Background = new ImageBrush(v.Im) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new(v.Ix, 0, v.Il, v.H - 4), Stretch = Stretch.Fill } });
        var marge = pro ? new Thickness(11, 6, 0, 0) : new(); if (image) g.Children.Add(new TextBlock { Text = v.Txt, Foreground = Brushes.Black, Margin = new(marge.Left + 1, marge.Top + 1, 0, 0) }); g.Children.Add(new TextBlock { Text = v.Txt, Margin = marge });
        if (pro) { foreach (var c in new[] { HorizontalAlignment.Left, HorizontalAlignment.Right }) g.Children.Add(new Border { Width = Bord(v.L), HorizontalAlignment = c, Margin = new(0, 2, 0, 2), CornerRadius = c == HorizontalAlignment.Left ? new(5, 0, 0, 5) : new(0, 5, 5, 0), Cursor = Cursors.SizeWE, Background = v.Choisi ? Ui.Hex("#99ffffff") : Brushes.Transparent }); foreach (var c in v.Cles.Split(' ', StringSplitOptions.RemoveEmptyEntries)) g.Children.Add(new System.Windows.Shapes.Rectangle { Width = 7, Height = 7, Fill = Ui.C("sun"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(double.Parse(c, System.Globalization.CultureInfo.InvariantCulture), 0, 0, 5), RenderTransformOrigin = new(.5, .5), RenderTransform = new RotateTransform(45), IsHitTestVisible = false }); }
        b.Content = g; double h = pro ? v.H - 4 : v.H, bord = pro ? 2 : 0; b.Background = image && v.Im != null ? new ImageBrush(v.Im) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new(bord, bord, h * 82 / 46, h), Stretch = Stretch.Fill } : image ? Ui.C("hi") : Genres[k].fond;
        b.BorderBrush = v.Choisi ? Brushes.White : pro && k == "over" ? Genres[k].fond : k == "clip" && !pro ? Ui.C("bande") : Brushes.Transparent; Panel.SetZIndex(b, v.Choisi ? 2 : 0);
    }
    void Ranger(HashSet<(string, double)> vues) { foreach (var id in elements.Keys.Where(x => !vues.Contains(x)).ToList()) { ((Panel)elements[id].b.Parent).Children.Remove(elements[id].b); elements.Remove(id); } }
    static string Vite(Plan c) => c.Speed != 1 ? " ×" + c.Speed.ToString(System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') : ""; string Nom(string src) => e.P.Src[src].Nom ?? "";
    internal void Bande()
    {
        dessine = Bandeau.HorizontalOffset; if (pro) { BandePro(); return; } double D = e.Duree is > 0 and var d ? d : 1, s = 0; pps = Math.Max(24, (Math.Max(100, bande.ActualWidth) - 24) / D); pistes.Width = D * pps + 24; double px(object o) => Math.Max(16, Math.Min(Edition.Long(o), D - e.Debut(o)) * pps); var vues = new HashSet<(string, double)>();
        void El(string k, object o, double t, double l, string txt, double haut, double h, BitmapSource? im = null) => Bloc(vues, rangs[k], k, o, new(Math.Round(t * pps, 2), Math.Round(Math.Max(16, l * pps), 2), haut, h, txt, e.Sel == (k, Edition.IdDe(o)), im));
        int n = 0; foreach (var c in e.S.Clips) { El("clip", c, s, c.Duree, $"{++n}{Vite(c)}", 0, 46, Affiche(c.Src)); s += c.Duree; }
        void Rang(string k, Func<object, string> nom) { var fins = new List<double>(); foreach (var o in e.Liste(k).Cast<object>().OrderBy(e.Debut)) { double t = e.Debut(o), x = t * pps; int i = fins.FindIndex(f => f <= x + 1); if (i < 0) { i = fins.Count; fins.Add(0); } fins[i] = x + px(o); El(k, o, Math.Min(t, D), Math.Min(Edition.Long(o), D - t), nom(o), i * 28, 26); } rangs[k].Height = (k is "over" or "aud" ? fins.Count : Math.Max(1, fins.Count)) * 28; }
        Rang("over", o => Nom(((Plan)o).Src)); Rang("aud", o => Nom(((Plan)o).Src)); Rang("fx", o => Catalogue.Fx[((Fx)o).Type].Nom); Rang("text", o => ((Titre)o).Text.Trim()); Ranger(vues); Tete();
    }
    /// Choisit un élément de la bande et montre un moment où on le voit. t : l'endroit touché, pour un plan.
    void Toucher(object o, string k, double? t) { corps.ScrollToTop(); e.Choisir(k, o); phraseOuverte = false; Aller(k == "clip" ? t ?? e.Debut(o) : e.Debut(o) + Math.Min(Edition.Long(o) * .4, o is Fx f ? Catalogue.Fx[f.Type].Vignette : .5)); Tout(); }
    /// L'endroit de la souris, remplacé pendant l'essai automatique.
    internal Func<MouseEventArgs, UIElement, Point> Ou = (a, x) => a.GetPosition(x); internal UIElement Pistes => pistes; internal double Pps => pps;
    static (string k, object o, ButtonBase b)? Sous(object src, UIElement dans) { for (var x = src as DependencyObject; x != null && x != dans; x = VisualTreeHelper.GetParent(x)) if (x is ButtonBase { Tag: ValueTuple<string, object> t } b) return (t.Item1, t.Item2, b); return null; }
    /// Touche ou fait glisser un élément de la bande.
    void Souris()
    {
        (double x, double t, object o, ButtonBase b, bool on)? tire = null; 
        double T(MouseEventArgs a) => (Ou(a, pistes).X - 12) / pps; (string k, object o, ButtonBase b)? bas = null;
        pistes.PreviewMouseLeftButtonDown += (_, a) => { a.Handled = true; Focus(); bas = Sous(a.OriginalSource, pistes); pistes.CaptureMouse(); if (bas is { } s && s.k != "clip" && e.Choisi == s.o) tire = (Ou(a, pistes).X, e.Debut(s.o), s.o, s.b, false); };
        pistes.MouseMove += (_, a) => { if (tire is not { } d) return; double x = Ou(a, pistes).X - d.x; if (!d.on) { if (Math.Abs(x) < 5) return; apercu.Pause(); e.Garder(); tire = d with { on = true }; } Edition.Placer(d.o, Math.Clamp(d.t + x / pps, 0, Math.Max(0, e.Duree - .1))); Canvas.SetLeft(d.b, e.Debut(d.o) * pps); };
        pistes.MouseLeftButtonUp += (_, a) => { if (!pistes.IsMouseCaptured) return; var d = tire; var s = bas; tire = null; bas = null; pistes.ReleaseMouseCapture(); if (d is { on: true } g) { Aller(Math.Min(e.Debut(g.o) + .1, e.Duree - .01)); Tout(); } else if (s is { } q) Toucher(q.o, q.k, T(a)); else { e.Sel = null; Aller(T(a)); Tout(); } };
        pistes.LostMouseCapture += (_, _) => { if (tire is { on: true }) { tire = null; Tout(); } tire = null; };
        /* Sur l'image : place l'élément choisi, sinon lecture. */
        bool place = false; bool Placer(MouseEventArgs a)
        {
            if (e.Choisi is not { } o || e.Sel!.Value.k is "clip" or "aud" || o is Fx f && !Catalogue.Fx[f.Type].Place) return false; if (!place) { e.Garder(); place = true; } var p = apercu.Dans(Ou(a, apercu));
            if (o is Titre { Mots: not null }) e.S.Sub.Y = Math.Clamp(p.Y, .05, .95); else if (o is Fx g) (g.X, g.Y) = (p.X, p.Y); else e.Bouger((Posable)o, p.X, p.Y); apercu.Placer(); Outils(); return true;
        }
        apercu.MouseLeftButtonDown += async (_, a) => { Focus(); if (e.Duree <= 0) { await Ajouter(Demander(Medias.Filtre, true)); return; } if (apercu.Joue) apercu.Pause(); else if (Placer(a)) apercu.CaptureMouse(); else apercu.Lire(); }; apercu.MouseMove += (_, a) => { if (place) Placer(a); }; apercu.MouseLeftButtonUp += (_, _) => apercu.ReleaseMouseCapture(); apercu.LostMouseCapture += (_, _) => place = false;
    }

    /* ---------- fichiers et projets ---------- */
    static bool EstProjet(string f) => f.EndsWith(".zapcut", StringComparison.OrdinalIgnoreCase);
    internal async Task Ajouter(string[] l)
    {
        if (l.Length == 0 || occupe) return; if (l is [var z] && EstProjet(z)) { await OuvrirProjet(z, false); return; } occupe = true; apercu.Pause(); Dire("Chargement…");
        try { var lus = await Task.Run(() => l.Select(f => (f, s: Medias.Examiner(f))).ToList()); var bons = lus.Where(x => x.s != null).Select(x => e.NouvelleSource(x.s!)).ToList(); var mal = lus.Where(x => x.s == null).Select(x => Path.GetFileName(x.f)).ToList(); bool range = pro && e.S.Clips.Any(c => c.Src != "demo"); e.Importer(bons, pro); zoom = 0; if (range) { onglet = "plans"; phraseOuverte = false; } Tout(); Dire(mal.Count > 0 ? $"Impossible de lire : {string.Join(", ", mal)}. Essaie en MP4 (H.264)." : $"{bons.Count} fichier{(bons.Count > 1 ? "s ajoutés" : " ajouté")}"); } finally { occupe = false; }
    }
    internal async Task OuvrirProjet(string f, bool confiance)
    {
        if (occupe) return; occupe = true; apercu.Pause(); Dire("Ouverture du projet…");
        try
        {
            bool Accord(IReadOnlyList<string> l) => confiance || Dispatcher.Invoke(() => MessageBox.Show(this, $"Ce projet utilise des fichiers du réseau :\n{string.Join("\n", l.Take(4))}\n\nOuvre-les seulement si tu connais cet emplacement.", "Zapcut", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK);
            if (await Task.Run(() => Projet.Ouvrir(f, Accord)) is not { } p) return; apercu.Vider(); e.Ouvrir(p); zoom = 0; Tout(); Dire(p.Perdus.Count > 0 ? $"Fichiers introuvables : {string.Join(", ", p.Perdus)}" : "Projet ouvert");
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Dire(x.Message); } finally { occupe = false; }
    }
    void EnregistrerProjet() { if (Destination("Projet Zapcut|*.zapcut", "mon-projet.zapcut") is not { } f) return; try { e.P.Enregistrer(f); Dire($"Projet enregistré : {Path.GetFileName(f)}"); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Dire("Le projet n'a pas pu être enregistré"); } }

    /* ---------- fenêtres posées par-dessus ---------- */
    void Voile(UIElement x, string fond, IInputElement focus) { voile.Background = Ui.Hex(fond); voile.Child = x; voile.Visibility = Visibility.Visible; KeyboardNavigation.SetTabNavigation(voile, KeyboardNavigationMode.Cycle); Dispatcher.BeginInvoke(() => focus.Focus(), DispatcherPriority.Input); }
    void FermerVoile() { voile.Visibility = Visibility.Collapsed; voile.Child = null; Focus(); }
    void Bienvenue()
    {
        TextBlock P(string t) => new() { Text = t, Foreground = Ui.C("dim"), FontSize = 17, TextWrapping = TextWrapping.Wrap, Margin = new(0, 0, 0, 22), LineHeight = 24 }; ButtonBase Choix(string t, string d, string style, string c1, string c2, Action f) { var b = Ui.Btn(Ui.Pile(new TextBlock { Text = t, FontSize = 22, FontWeight = FontWeights.Bold, Foreground = Ui.Hex(c1), Margin = new(0, 0, 0, 4) }, new TextBlock { Text = d, Foreground = Ui.Hex(c2), FontWeight = FontWeights.Normal, TextWrapping = TextWrapping.Wrap }), f, style, nom: t); b.Padding = new(20); b.HorizontalContentAlignment = HorizontalAlignment.Left; return b; }
        void Commencer(bool v) { try { Directory.CreateDirectory(Dossier); File.WriteAllText(Vu, ""); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } FermerVoile(); ChangerMode(v); } var simple = Choix("Mode Simple", "De gros boutons, pour aller vite.", "Fort", "#2a0b03", "#4a1507", () => Commencer(false));
        var l = new[] { "Ajoute tes vidéos, tes photos ou tes sons.", "Clique sur « Couper les silences » ou « Montage automatique » pour gagner du temps.", "Ajoute tes effets, puis clique sur « Exporter »." }.Select((t, i) => (UIElement)new TextBlock { Text = $"{i + 1}. {t}", FontSize = 17, TextWrapping = TextWrapping.Wrap, Margin = new(0, 0, 0, i == 2 ? 22 : 8), LineHeight = 24 });
        var pile = Ui.Pile([new TextBlock { Text = "Bienvenue dans Zapcut", FontSize = 46, FontWeight = FontWeights.Black, TextWrapping = TextWrapping.Wrap, Margin = new(0, 0, 0, 22) }, P("Ton premier montage en trois étapes :"), .. l, P("Comment veux-tu commencer ? Les outils sont les mêmes, et tu peux changer quand tu veux avec le bouton « Pro »."), new Flux { Min = 240, Ecart = 14, Etirer = true, Children = { simple, Choix("Mode Pro", "Plusieurs pistes et une timeline classique.", "Bouton", "#effaf6", "#a9c9c5", () => Commencer(true)) } }]); pile.MaxWidth = 760; pile.Margin = new(24); pile.VerticalAlignment = VerticalAlignment.Center;
        Voile(new ScrollViewer { Content = pile, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }, "#0c2a2e", simple);
    }
    void OublierVideo() { if (video == null) return; try { File.Delete(video); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } video = null; }
    internal async Task Exporter()
    {
        if (occupe || e.Duree <= 0 || stopExport != null) return; apercu.Pause(); e.Sel = null; Tout(); OublierVideo(); var fini = stopExport = new(); var f = Path.Combine(Path.GetTempPath(), $"zapcut-{Guid.NewGuid():N}.mp4");
        var titre = new TextBlock { Text = "Création de la vidéo", FontSize = 22, FontWeight = FontWeights.Bold, Margin = new(0, 0, 0, 8) }; var texte = new TextBlock { Text = "Tu peux faire autre chose pendant ce temps, mais laisse Zapcut ouvert.", Foreground = Ui.C("dim"), TextWrapping = TextWrapping.Wrap, Margin = new(0, 0, 0, 14), LineHeight = 22 }; var jauge = new ProgressBar { Maximum = 1, Margin = new(0, 0, 0, 14) }; Ui.Nom(jauge, "Avancement");
        ButtonBase non = null!, ok = null!; ok = Ui.Btn("Enregistrer la vidéo", async () =>
        {
            if (video == null || Destination("Vidéo MP4|*.mp4", "zapcut.mp4") is not { } g) return; ok.IsEnabled = false; try { await Task.Run(() => File.Copy(f, g, true)); texte.Text = "Vidéo enregistrée."; } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { texte.Text = "L'enregistrement a échoué. Ferme la vidéo si elle est ouverte ailleurs, ou choisis un autre dossier."; } ok.IsEnabled = true;
        }, "Fort"); ok.Visibility = Visibility.Collapsed; non = Ui.Btn("Annuler", () => { if (stopExport != null) stopExport.Cancel(); else { OublierVideo(); FermerVoile(); } }); non.Background = Ui.C("hi");
        var bts = Ui.Bts(ok, non); bts.Margin = new(0); Voile(new Border { Background = Ui.C("up"), CornerRadius = new(20), Padding = new(22), Width = Math.Min(420, ActualWidth - 60), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Child = Ui.Pile(titre, texte, jauge, bts) }, "#e6051719", non);
        try { await Task.Run(() => Export.Projet(f, e.P, Export.Encodeur(), q => { fini.Token.ThrowIfCancellationRequested(); Dispatcher.BeginInvoke(() => jauge.Value = q); })); video = f; titre.Text = "Ta vidéo est prête"; texte.Text = $"{Edition.Fr(new FileInfo(f).Length / 1048576.0)} Mo, format MP4."; jauge.Visibility = Visibility.Collapsed; ok.Visibility = Visibility.Visible; ((TextBlock)non.Content).Text = "Fermer"; Ui.Nom(non, "Fermer"); ok.Focus(); }
        catch (OperationCanceledException) { FermerVoile(); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { titre.Text = "La vidéo n'a pas pu être créée"; texte.Text = x.Message.Trim(); jauge.Visibility = Visibility.Collapsed; ((TextBlock)non.Content).Text = "Fermer"; Ui.Nom(non, "Fermer"); }
        finally { stopExport = null; if (video == null) try { File.Delete(f); } catch (IOException) { } }
    }
}
