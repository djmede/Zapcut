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
    internal readonly Edition e = new(); internal readonly Apercu apercu; readonly Grid racine = new(), app = new(); readonly DockPanel tete = new(); readonly StackPanel commandes; readonly Border cadreTete, cadreBarre; readonly Border rapides = new() { Background = Ui.C("bande"), BorderBrush = Ui.C("trait"), BorderThickness = new(1, 0, 0, 0) }; readonly StackPanel menus = new() { Orientation = Orientation.Horizontal }; ButtonBase plus = null!; readonly Dictionary<string, ButtonBase> formats = []; readonly List<UIElement> transport = []; ButtonBase modeSimple = null!, modePro = null!; readonly Border vide; readonly Grid scene = new() { ClipToBounds = true }; readonly DockPanel panneau = new() { ClipToBounds = true };
    readonly Border dit, voile = new() { Visibility = Visibility.Collapsed }; readonly TextBlock message = new() { FontSize = 14, TextWrapping = TextWrapping.Wrap }, heure = new() { FontSize = 13, Foreground = Ui.C("dim"), VerticalAlignment = VerticalAlignment.Center };
    readonly Curseur position = new(0, 1, .01, 0) { Margin = new(0, 0, 0, 2) }; readonly ButtonBase annuler, retablir, exporter, lire; readonly System.Windows.Shapes.Path triangle = new() { Fill = Ui.C("noir"), Data = Geometry.Parse(Lecture) }; const string Lecture = "M7,4 L20,12 L7,20 Z", Arret = "M6,4 h4 v16 H6 Z M14,4 h4 v16 h-4 Z";
    readonly ScrollViewer bande = new() { MaxHeight = 168, Background = Ui.C("bande"), HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }; readonly Grid pistes = new() { Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left }; readonly Dictionary<string, Canvas> rangs = []; readonly System.Windows.Shapes.Rectangle tetelecture = new() { Fill = Ui.C("hot"), Width = 2, HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false }; readonly TranslateTransform ici = new(); readonly Canvas reperes = new() { Margin = new(12, 0, 0, 0), IsHitTestVisible = false };
    readonly DispatcherTimer silence = new() { Interval = TimeSpan.FromSeconds(3.8) }, garde = new() { Interval = TimeSpan.FromMilliseconds(600) }; readonly int mesure; double pps = 40; bool bouge, pret, occupe; string? video; CancellationTokenSource? stopExport; readonly System.Windows.Shapes.Ellipse pastille; readonly ButtonBase reglages;
    /* Les fenêtres de Windows, remplacées pendant l'essai automatique. */
    internal Func<string, bool, string[]> Demander; internal Func<string, string, string?> Destination;

    public Fenetre(string? fichier, int nb, int mesure, bool cpu)
    {
        this.mesure = mesure; Title = "Zapcut bêta"; Resources[SystemColors.ControlBrushKey] = Ui.C("bande"); /* le coin entre deux ascenseurs */ Width = 1280; Height = 820; MinWidth = 420; MinHeight = 600; Confirmer = t => MessageBox.Show(this, t, "Zapcut", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK; WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = Ui.C("bg"); Foreground = Ui.C("ink"); FontFamily = Ui.Rubik; FontSize = 16; Focusable = true; FocusVisualStyle = null; UseLayoutRounding = true;
        Demander = (f, n) => { var d = new OpenFileDialog { Filter = f, Multiselect = n }; return d.ShowDialog(this) == true ? d.FileNames : []; }; Destination = (f, n) => { var d = new SaveFileDialog { Filter = f, FileName = n }; return d.ShowDialog(this) == true ? d.FileName : null; };
        var ex = Path.Combine(AppContext.BaseDirectory, "exemple.mp4"); if (Medias.Examiner(ex) is { } s) Projet.Exemple = s with { Nom = "Exemple" }; e.Ouvrir(Projet.Depart()); e.T = 4.78;
        apercu = new(e, cpu) { Avance = () => { Tete(); Niveaux(); }, Etat = () => { triangle.Data = Geometry.Parse(apercu!.Joue ? Arret : Lecture); Ui.Nom(lire!, apercu.Joue ? "Pause" : "Lecture"); Niveaux(); } };

        /* En-tête */
        annuler = Ui.Ic("M9,4 L4,9 L9,14 M4,9 H14 A6,6 0 0 1 14,21", "Annuler", () => Sauter(e.Annuler), touche: "Ctrl Z"); retablir = Ui.Ic("M15,4 L20,9 L15,14 M20,9 H10 A6,6 0 0 0 10,21", "Rétablir", () => Sauter(e.Retablir), touche: "Ctrl Y");
        pastille = new() { Width = 8, Height = 8, Fill = Ui.C("hot"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, -3, -4, 0), IsHitTestVisible = false, Visibility = Visibility.Collapsed }; var regl = reglages = Ui.Ic(DReglages, "Réglages", OuvrirReglages); exporter = Ui.Btn("Exporter", async () => await Exporter(), "Fort"); exporter.Background = Ui.C("hot"); exporter.Foreground = Ui.C("brun"); exporter.Padding = new(16, 4, 16, 4); exporter.MinHeight = 32;
        var maison = Ui.Ic(DMaison, "Mes projets", Accueil); plus = Ui.Ic(DMenu, "Menu", () => OuvrirMenu(NomsMenus.Select(n => (MenuItem?)Suite(n, LeMenu(n))), plus)); foreach (var n in NomsMenus) { ButtonBase b = null!; b = Ui.Btn(n, () => OuvrirMenu(LeMenu(n), b), "Outil", nom: "Menu " + n); menus.Children.Add(b); }
        var gauche = new StackPanel { Orientation = Orientation.Horizontal, Children = { maison, plus, menus, titreProjet } }; void Rebaptiser() { var n = titreProjet.Text.Trim(); if (n == "") titreProjet.Text = nom; else if (n != nom) { if (Courant != null) Renommer(Courant, n); else nom = n; titreProjet.Text = nom; } } rebaptiser = Rebaptiser; titreProjet.LostFocus += (_, _) => { titreProjet.BorderBrush = Brushes.Transparent; Rebaptiser(); }; titreProjet.GotFocus += (_, _) => titreProjet.BorderBrush = Ui.C("hi"); titreProjet.KeyDown += (_, a) => { if (a.Key == Key.Escape) titreProjet.Text = nom; if (a.Key is Key.Enter or Key.Escape) { a.Handled = true; Rebaptiser(); Focus(); } }; Nommer("Exemple"); DockPanel.SetDock(gauche, Dock.Left); tete.Children.Add(gauche);
        modeSimple = Ui.Btn("Simple", () => ChangerMode(false), "Moitie", true, "Mode Simple"); modePro = Ui.Btn("Pro", () => ChangerMode(true), "Moitie", false, "Mode Pro"); var modes = Ui.Segments(modeSimple, modePro); modes.Margin = new(0); modes.VerticalAlignment = VerticalAlignment.Center; var droite = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; foreach (var b in new FrameworkElement[] { annuler, retablir, modes, regl, exporter }) { if (droite.Children.Count > 0) b.Margin = new(b == modes || b == exporter ? 8 : 2, 0, b == modes ? 6 : 0, 0); droite.Children.Add(b); } tete.Children.Add(droite); cadreTete = new() { Child = tete, Background = Ui.C("bande"), Padding = new(8, 6, 10, 6), ClipToBounds = true };
        /* Image, message, barre */
        dit = new Border { Child = message, Background = Ui.C("up"), BorderBrush = Ui.C("ascenseur"), BorderThickness = new(1), CornerRadius = new(8), Padding = new(14, 8, 14, 8), Margin = new(12, 60, 12, 0), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed, IsHitTestVisible = false }; AutomationProperties.SetLiveSetting(message, AutomationLiveSetting.Polite);
        var choisir = Ui.Btn("Choisir des fichiers", async () => await Ajouter(Demander(Medias.Filtre, true)), "Fort"); choisir.HorizontalAlignment = HorizontalAlignment.Center; vide = new() { Background = Ui.C("noir"), Child = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(24), Children = { new TextBlock { Text = "Ajoute tes vidéos, tes photos ou tes sons", FontSize = 18, FontWeight = FontWeights.Medium, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap }, new TextBlock { Text = "Tu peux aussi les glisser ici", FontSize = 14, Foreground = Ui.C("dim"), TextAlignment = TextAlignment.Center, Margin = new(0, 6, 0, 16) }, choisir } }, Visibility = Visibility.Collapsed };
        apercu.Margin = new(12); scene.Background = Ui.C("noir"); scene.Children.Add(apercu); scene.Children.Add(vide); scene.ColumnDefinitions.Add(new()); scene.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); rapides.Child = Rapides(); Grid.SetColumn(rapides, 1); scene.Children.Add(rapides); Ui.Nom(apercu, "Aperçu de la vidéo"); lire = Ui.Btn(Ui.Icone22(triangle), Basculer, "Rond", nom: "Lecture"); Ui.Nom(position, "Position dans la vidéo"); {
            var rang = new Grid(); rang.ColumnDefinitions.Add(new() { Width = GridLength.Auto, MinWidth = 100 }); rang.ColumnDefinitions.Add(new()); rang.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); var milieu = commandes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; ButtonBase Saut(string d, string n, Action f, string touche) { var b = Ui.Ic(d, n, f, touche: touche); transport.Add(b); return b; } lire.Margin = new(6, 0, 6, 0); lire.ToolTip = "Espace";
            foreach (var x in new[] { Saut(DPrec, "Coupe précédente", () => Aller(e.Voisin(-1)), "↑"), Saut(DMoinsUne, "Une image en arrière", () => Aller(e.T - 1 / 30.0), "←"), lire, Saut(DPlusUne, "Une image en avant", () => Aller(e.T + 1 / 30.0), "→"), Saut(DSuiv, "Coupe suivante", () => Aller(e.Voisin(1)), "↓") }) milieu.Children.Add(x);
            foreach (var (k, n) in Formats) { var (w, h) = k switch { "9:16" => (8, 14), "1:1" => (11, 11), _ => (15, 9) }; var b = Ui.Btn(new StackPanel { Orientation = Orientation.Horizontal, Children = { new Border { Width = w, Height = h, CornerRadius = new(1.5), BorderThickness = new(1.5), BorderBrush = Ui.C("dim"), VerticalAlignment = VerticalAlignment.Center }, new TextBlock { Text = n, FontSize = 12.5, Margin = new(5, 0, 0, 0) } } }, () => Formater(k), "Moitie", false, n); b.ToolTip = k switch { "9:16" => "Vertical : TikTok, Reels, Shorts", "1:1" => "Carré : Instagram", _ => "Horizontal : YouTube" }; formats[k] = b; }
            var cadre = Ui.Segments(new StackPanel { Orientation = Orientation.Horizontal }, formats.Values); cadre.Margin = new(4, 0, 4, 0); var fin = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Children = { (boutonTeintes = (ToggleButton)Ui.Ic(DGoutte, "Table des couleurs", () => Tiroir("couleurs"), false)), (boutonMix = (ToggleButton)Ui.Ic(DMixage, "Table de mixage", () => Tiroir("mixage"), false)), cadre, Ui.Ic(DTout, "Plein écran", PleinEcran, touche: "F") } };
            Grid.SetColumn(milieu, 1); Grid.SetColumn(fin, 2); rang.Children.Add(heure); rang.Children.Add(milieu); rang.Children.Add(fin); cadreBarre = new() { Child = new StackPanel { Children = { position, rang } }, Background = Ui.C("bande"), Padding = new(12, 6, 8, 6) }; System.Windows.Documents.Typography.SetNumeralAlignment(heure, FontNumeralAlignment.Tabular);
        }
        panneau.Background = inspecteur.Background = Ui.C("bande"); app.Background = Ui.C("trait"); position.ValueChanged += (_, a) => { if (!bouge) Aller(a.NewValue); };
        /* Bande */
        var pile = new StackPanel { Margin = new(12, 6, 12, 8) }; foreach (var k in new[] { "over", "clip", "aud", "fx", "text" }) pile.Children.Add(rangs[k] = new Canvas { Margin = new(0, k == "clip" ? 0 : 4, 0, 0) }); rangs["clip"].Height = 46; tetelecture.RenderTransform = ici; tetelecture.Margin = new(12, 0, 0, 0); pistes.Children.Add(pile); pistes.Children.Add(reperes); pistes.Children.Add(tetelecture); bande.Content = pistes; bande.SizeChanged += (_, a) => { if (a.WidthChanged) Bande(); }; Souris(); ClicDroit(pistes, p => (p.X - 12) / pps); ClicDroit(voies, p => p.X / zoom);
        Ia.Charger(); Bibliotheques.Charger(); LireChoixVoix(); ConstruirePanneau(); ConstruireTimeline(); bande.ScrollChanged += Defiler; defile.ScrollChanged += Defiler; try { if (mesure == 0 && File.Exists(Mode)) pro = File.ReadAllText(Mode) == "pro"; } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } { var g = new Grid(); var ic = (UIElement)regl.Content; regl.Content = null; g.Children.Add(ic); g.Children.Add(pastille); regl.Content = g; } foreach (FrameworkElement x in Cases) { x.Margin = new(0, 0, 1, 1); app.Children.Add(x); } racine.Children.Add(app); racine.Children.Add(voile); racine.Children.Add(dit); Content = racine; Disposer(1280, 780); racine.SizeChanged += (_, a) => { Disposer(a.NewSize.Width, a.NewSize.Height); if (tiroir != "") Table(); if (pro && a.PreviousSize.Width >= 1000 != a.NewSize.Width >= 1000) Panneau(); };
        silence.Tick += (_, _) => { silence.Stop(); dit.Visibility = Visibility.Collapsed; }; garde.Tick += (_, _) => { garde.Stop(); Sauver(); }; PreviewKeyDown += Touche; AllowDrop = true; Drop += async (_, a) => { if ((voile.Visibility != Visibility.Visible || accueil) && a.Data.GetData(DataFormats.FileDrop) is string[] l) { if (accueil) { if (!EstProjet(l[0])) Nouveau(""); if (accueil && !EstProjet(l[0])) return; FermerAccueil(); } await Ajouter(l); } };
        Closing += (_, a) => { stopExport?.Cancel(); vxStop?.Cancel(); arret?.Cancel(); Focus(); /* un nom en train d'être tapé compte */ GarderTout(); }; Closed += (_, _) => { apercu.Fermer(); OublierVideo(); };
        Loaded += async (_, _) =>
        {
            if (pro) ChangerMode(true); else Tout(); Focus();
            if (fichier != null) { if (EstProjet(fichier)) await OuvrirProjet(Path.GetFullPath(fichier), false); else await Ajouter([Path.GetFullPath(fichier)]); } pret = mesure == 0; if (fichier == null && mesure == 0) { Reprendre(); Accueil(); }
            if (mesure > 0) { for (int i = 1; i < nb; i++) e.S.Over.Add(new() { Src = e.S.Clips[0].Src, T = 0, Out = e.S.Clips[0].Out, N = i % 2 + 1, Z = .3, X = .2 + .3 * (i - 1), Y = .75 }); for (double t = 2; t < e.Duree; t += 4) e.S.Fx.Add(Programme.Boum(t)); e.T = 0; Tout(); await Task.Delay(1500); apercu.Lire(); await Task.Delay(mesure * 1000); Console.WriteLine(apercu.Bilan()); Close(); }
        };
    }
    /// Panneau à droite dès 860 de large, sinon tout s'empile.
    FrameworkElement[] Cases => [cadreTete, scene, cadreBarre, bande, panneau, atelier, inspecteur, table];
    void Disposer(double w, double h)
    {
        bool large = w >= 860, trois = pro && w >= 1000; double cote = w >= 1600 ? 1.2 : 1; foreach (var x in Cases) x.Visibility = Visibility.Visible; void Sans(params UIElement[] l) { foreach (var x in l) x.Visibility = Visibility.Collapsed; } double image = w - (grand ? 0 : trois ? 620 * cote : large && !pro ? 330 * cote : 0); commandes.HorizontalAlignment = pro ? HorizontalAlignment.Left : HorizontalAlignment.Center; rapides.Visibility = trois || pro && grand ? Visibility.Visible : Visibility.Collapsed; FrameworkElement bas = tiroir != "" ? table : pro ? atelier : bande; foreach (var x in new FrameworkElement[] { bande, atelier, table }) if (x != bas) Sans(x); if (!trois) Sans(inspecteur);
        foreach (var b in formats.Values) ((StackPanel)b.Content).Children[1].Visibility = image < (pro ? 690 : 630) ? Visibility.Collapsed : Visibility.Visible; foreach (var x in transport) x.Visibility = image < 480 || !pro ? Visibility.Collapsed : Visibility.Visible; menus.Visibility = trois ? Visibility.Visible : Visibility.Collapsed; plus.Visibility = trois ? Visibility.Collapsed : Visibility.Visible; position.Visibility = trois && !grand ? Visibility.Collapsed : Visibility.Visible; titreProjet.Visibility = w < 620 ? Visibility.Collapsed : Visibility.Visible; app.RowDefinitions.Clear(); app.ColumnDefinitions.Clear(); void R(GridLength h, double min = 0) => app.RowDefinitions.Add(new() { Height = h, MinHeight = min }); static void Mettre(UIElement x, int r, int c, int rs, int cs) { Grid.SetRow(x, r); Grid.SetColumn(x, c); Grid.SetRowSpan(x, rs); Grid.SetColumnSpan(x, cs); }
        if (grand) { Sans(cadreTete, panneau, inspecteur); if (tiroir == "") Sans(bas); R(new(1, GridUnitType.Star)); R(GridLength.Auto); R(GridLength.Auto); Mettre(bas, 2, 0, 1, 1); Mettre(scene, 0, 0, 1, 1); Mettre(cadreBarre, 1, 0, 1, 1); return; }
        if (trois)
        {
            app.ColumnDefinitions.Add(new() { Width = new(320 * cote) }); app.ColumnDefinitions.Add(new()); app.ColumnDefinitions.Add(new() { Width = new(300 * cote) }); R(GridLength.Auto); R(new(1, GridUnitType.Star)); R(GridLength.Auto); R(new(Math.Max(180, h * .44)));
            Mettre(cadreTete, 0, 0, 1, 3); Mettre(panneau, 1, 0, 2, 1); Mettre(scene, 1, 1, 1, 1); Mettre(cadreBarre, 2, 1, 1, 1); Mettre(inspecteur, 1, 2, 2, 1); Mettre(bas, 3, 0, 1, 3); return;
        }
        if (pro) { R(GridLength.Auto); R(new(Math.Max(110, h * .26))); R(GridLength.Auto); R(new(Math.Max(150, h * .36))); R(new(1, GridUnitType.Star)); int i = 0; foreach (var x in new UIElement[] { cadreTete, scene, cadreBarre, bas, panneau }) Mettre(x, i++, 0, 1, 1); return; }
        if (large) { app.ColumnDefinitions.Add(new() { Width = new(330 * cote) }); app.ColumnDefinitions.Add(new()); } int d = large ? 1 : 0; R(GridLength.Auto); R(large ? new(1, GridUnitType.Star) : new(Math.Max(130, h * .38))); R(GridLength.Auto); R(GridLength.Auto); if (!large) R(new(1, GridUnitType.Star));
        Mettre(cadreTete, 0, 0, 1, d + 1); Mettre(scene, 1, d, 1, 1); Mettre(cadreBarre, 2, d, 1, 1); Mettre(bas, 3, 0, 1, d + 1); Mettre(panneau, large ? 1 : 4, 0, large ? 2 : 1, 1);
    }

    /* ---------- outils communs ---------- */
    internal bool Occupee => occupe || stopExport != null || voile.Visibility == Visibility.Visible; internal bool Bouge => niveaux.Any(n => n.h.ScaleY > 0);
    internal string Message => dit.Visibility == Visibility.Visible ? message.Text : "";
    void Dire(string t) { message.Text = t; dit.Visibility = Visibility.Visible; silence.Stop(); silence.Start(); (UIElementAutomationPeer.FromElement(message) ?? UIElementAutomationPeer.CreatePeerForElement(message))?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged); }
    internal void Tout() { Bande(); Table(); Panneau(); Outils(); apercu.Placer(); }
    void Outils() { annuler.IsEnabled = e.PeutAnnuler; retablir.IsEnabled = e.PeutRefaire; exporter.IsEnabled = e.Duree > 0; vide.Visibility = e.Duree > 0 ? Visibility.Collapsed : Visibility.Visible; foreach (var (k, b) in formats) ((ToggleButton)b).IsChecked = e.S.Ratio == k; if (pret) { garde.Stop(); garde.Start(); } }
    void Agir(Action f) { apercu.Pause(); e.Agir(f); Tout(); }
    void Faire(Action f) { apercu.Pause(); f(); Tout(); }
    void Sauter(Func<bool> f) { apercu.Pause(); if (f()) { e.T = Math.Clamp(e.T, 0, Math.Max(0, e.Duree - .001)); Tout(); } }
    void Aller(double t) { apercu.Pause(); e.T = Math.Clamp(t, 0, Math.Max(0, e.Duree - .001)); apercu.Placer(); Tete(); }
    void Basculer() { if (apercu.Joue) apercu.Pause(); else apercu.Lire(); }
    void Couper() => Agir(() => { if (!e.CouperIci()) Dire("Place le curseur au milieu d'un élément"); });
    void Rogner(bool fin) => Faire(() => { if (!e.Rogner(fin)) Dire("Place le curseur dans l'élément"); });

    void Touche(object _, KeyEventArgs a)
    {
        if (voile.Visibility == Visibility.Visible) { if (a.Key == Key.Escape && stopExport == null && pret && a.OriginalSource is not TextBoxBase) { accueil = false; FermerVoile(); } return; } if (a.OriginalSource is TextBoxBase or ComboBox or ComboBoxItem) return; bool c = Keyboard.Modifiers.HasFlag(ModifierKeys.Control), maj = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift), curseur = a.OriginalSource is Slider; if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) return; bool mots = e.Choisi is Titre { Mots: not null };
        Action? f = c ? a.Key switch { Key.Z when maj => () => Sauter(e.Retablir), Key.Z => () => Sauter(e.Annuler), Key.Y => () => Sauter(e.Retablir), Key.C when maj => () => { if (e.CopierReglages()) Dire("Réglages copiés"); }, Key.V when maj => () => Faire(e.CollerReglages), Key.C when e.Choisi != null => CopierChoix, Key.X when e.Choisi != null && !mots => CouperCopier, Key.V => () => Faire(e.Coller), Key.N => () => Nouveau(""), Key.O => ChoisirProjet, Key.S => EnregistrerProjet, Key.E => async () => await Exporter(), Key.I => async () => await Ajouter(Demander(Medias.Filtre, true)), Key.Left when !curseur => () => Pousser(-1), Key.Right when !curseur => () => Pousser(1), Key.D => () => Faire(e.Dupliquer), Key.K => Couper, _ => null }
            : a.Key switch { Key.Space when a.OriginalSource is not ButtonBase => Basculer, Key.Delete or Key.Back when e.Choisi != null => () => Faire(maj ? e.Refermer : e.Supprimer), Key.Left when !curseur => () => Aller(e.T - (maj ? 1 : 1 / 30.0)), Key.Right when !curseur => () => Aller(e.T + (maj ? 1 : 1 / 30.0)), Key.Home when !curseur => () => Aller(0), Key.End when !curseur => () => Aller(e.Duree), Key.Up when !curseur => () => Aller(e.Voisin(-1)), Key.Down when !curseur => () => Aller(e.Voisin(1)), Key.S when maj => CouperTout, Key.S => Couper, Key.G => async () => await Geler(), Key.M => Repere, Key.T => () => NouveauTexte("impact"), Key.F => PleinEcran, Key.Escape when grand => PleinEcran, Key.Escape when e.Sel != null => () => { e.Sel = null; Tout(); }, Key.Apps => () => OuvrirMenu(e.Choisi is { } o ? MenuElement(e.Sel!.Value.k, o, e.T) : MenuVide(e.T)), Key.Q => () => Rogner(false), Key.W => () => Rogner(true), Key.N => () => Aimanter(true), _ => null };
        if (f != null) { a.Handled = true; f(); }
    }

    /* ---------- bande ---------- */
    void Tete() { if (pro) TetePro(); if (tiroir == "couleurs" && Vise != teinte) Table(); double D = e.Duree; bouge = true; position.Maximum = D > 0 ? D : 1; position.Value = e.T; bouge = false; heure.Text = pro ? $"{Graduation.Heure(e.T, true)} / {Graduation.Heure(D, true)}" : $"{Edition.Fr(e.T)} / {Edition.Fr(D)} s"; ici.X = e.T * pps; if (apercu.Joue && (ici.X < bande.HorizontalOffset || ici.X > bande.HorizontalOffset + bande.ViewportWidth - 60)) bande.ScrollToHorizontalOffset(ici.X - 60); }
    /// Un élément tel qu'il est dessiné : place, taille, nom, choisi ou non, image, images clés, et pour un son le début et la largeur de son dessin.
    readonly record struct Vue(double X, double L, double Y, double H, string Txt, bool Choisi, BitmapSource? Im = null, string Cles = "", double Ix = 0, double Il = 0);
    readonly Dictionary<(string, double), (ButtonBase b, Vue v)> elements = [];
    static readonly Dictionary<string, (Brush fond, Brush encre)> Genres = new() { ["clip"] = (Ui.C("hi"), Ui.C("ink")), ["over"] = (Ui.Hex("#5a4b30"), Ui.Hex("#f8e7c8")), ["aud"] = (Ui.Hex("#22443b"), Ui.Hex("#c4ebdd")), ["fx"] = (Ui.Hex("#613a2f"), Ui.Hex("#ffdccf")), ["text"] = (Ui.Hex("#2c4a58"), Ui.Hex("#d3ecf6")) }; static readonly Brush Ombre = Ui.Hex("#b3000000"), Poignee = Ui.Hex("#ccff6f4e");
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
        var titre = new TextBlock { Text = v.Txt, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap }; if (image) g.Children.Add(new Border { Child = titre, Background = Ombre, CornerRadius = new(4), Padding = new(5, 1, 5, 2), Margin = pro ? new(Bord(v.L) + 1, 3, Bord(v.L) + 1, 0) : new(), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }); else { titre.Margin = pro ? new(11, 0, 4, 0) : new(); titre.VerticalAlignment = pro && k == "aud" ? VerticalAlignment.Top : VerticalAlignment.Center; g.Children.Add(titre); }
        if (pro) { foreach (var c in new[] { HorizontalAlignment.Left, HorizontalAlignment.Right }) g.Children.Add(new Border { Width = Bord(v.L), HorizontalAlignment = c, Margin = new(0, 2, 0, 2), CornerRadius = c == HorizontalAlignment.Left ? new(5, 0, 0, 5) : new(0, 5, 5, 0), Cursor = Cursors.SizeWE, Background = v.Choisi ? Poignee : Brushes.Transparent }); foreach (var c in v.Cles.Split(' ', StringSplitOptions.RemoveEmptyEntries)) g.Children.Add(new System.Windows.Shapes.Rectangle { Width = 7, Height = 7, Fill = Ui.C("sun"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(double.Parse(c, System.Globalization.CultureInfo.InvariantCulture), 0, 0, 5), RenderTransformOrigin = new(.5, .5), RenderTransform = new RotateTransform(45), IsHitTestVisible = false }); }
        b.Content = g; double h = pro ? v.H - 4 : v.H, bord = pro ? 2 : 0; b.Background = image && v.Im != null ? new ImageBrush(v.Im) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new(bord, bord, h * 82 / 46, h), Stretch = Stretch.Fill } : image ? Ui.C("hi") : Genres[k].fond;
        b.BorderBrush = v.Choisi ? Ui.C("hot") : pro && k == "over" ? Genres[k].fond : k == "clip" ? Ui.C("bande") : Brushes.Transparent; Panel.SetZIndex(b, v.Choisi ? 2 : 0);
    }
    void Ranger(HashSet<(string, double)> vues) { foreach (var id in elements.Keys.Where(x => !vues.Contains(x)).ToList()) { ((Panel)elements[id].b.Parent).Children.Remove(elements[id].b); elements.Remove(id); } }
    static string Vite(Plan c) => c.Speed != 1 ? " ×" + c.Speed.ToString(System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') : ""; string Nom(string src) => e.P.Src[src].Nom ?? "";
    internal void Bande()
    {
        dessine = Bandeau.HorizontalOffset; if (pro) { BandePro(); return; } double D = e.Duree is > 0 and var d ? d : 1, s = 0; pps = Math.Max(24, (Math.Max(100, bande.ActualWidth) - 24) / D); pistes.Width = D * pps + 24; double px(object o) => Math.Max(16, Math.Min(Edition.Long(o), D - e.Debut(o)) * pps); var vues = new HashSet<(string, double)>();
        void El(string k, object o, double t, double l, string txt, double haut, double h, BitmapSource? im = null) => Bloc(vues, rangs[k], k, o, new(Math.Round(t * pps, 2), Math.Round(Math.Max(16, l * pps), 2), haut, h, txt, e.Sel == (k, Edition.IdDe(o)), im));
        int n = 0; foreach (var c in e.S.Clips) { El("clip", c, s, c.Duree, $"{++n}{Vite(c)}", 0, 46, Affiche(c.Src)); s += c.Duree; }
        void Rang(string k, Func<object, string> nom) { var fins = new List<double>(); foreach (var o in e.Liste(k).Cast<object>().OrderBy(e.Debut)) { double t = e.Debut(o), x = t * pps; int i = fins.FindIndex(f => f <= x + 1); if (i < 0) { i = fins.Count; fins.Add(0); } fins[i] = x + px(o); El(k, o, Math.Min(t, D), Math.Min(Edition.Long(o), D - t), nom(o), i * 28, 26); } rangs[k].Height = (k is "over" or "aud" ? fins.Count : Math.Max(1, fins.Count)) * 28; }
        Rang("over", o => Nom(((Plan)o).Src)); Rang("aud", o => Nom(((Plan)o).Src)); Rang("fx", o => Catalogue.Fx[((Fx)o).Type].Nom); Rang("text", o => ((Titre)o).Text.Trim()); Ranger(vues); reperes.Children.Clear(); foreach (var m in e.Reperes) { var d2 = new System.Windows.Shapes.Rectangle { Width = 2, Height = 200, Fill = Ui.C("sun"), Opacity = .7 }; Canvas.SetLeft(d2, m * pps); reperes.Children.Add(d2); } Tete();
    }
    /// Choisit un élément de la bande et montre un moment où on le voit. t : l'endroit touché, pour un plan.
    void Toucher(object o, string k, double? t) { corps.ScrollToTop(); e.Choisir(k, o); phraseOuverte = false; Aller(k == "clip" ? t ?? e.Debut(o) : e.Debut(o) + Math.Min(Edition.Long(o) * .4, o is Fx f ? Catalogue.Fx[f.Type].Vignette : .5)); Tout(); }
    /// L'endroit de la souris, remplacé pendant l'essai automatique.
    internal Func<MouseEventArgs, UIElement, Point> Ou = (a, x) => a.GetPosition(x); internal UIElement Pistes => pistes; internal UIElement PisteActive => pro ? voies : pistes; internal double Pps => pps;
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
            GarderTout(); if (await Task.Run(() => Projet.Ouvrir(f, Accord)) is not { } p) return; bool ici = Path.GetDirectoryName(Path.GetFullPath(f)) == Path.GetFullPath(Projets); var n = Path.GetFileNameWithoutExtension(f); /* un fichier venu d'ailleurs devient un projet d'ici ; s'il manque des vidéos, l'original n'est pas écrasé */
            Changer(p, p.Perdus.Count > 0 ? n + " (incomplet)" : n, ici && p.Perdus.Count == 0 ? f : null); if (!ici && p.Perdus.Count == 0) { Courant = Libre(n); Sauver(); } Dire(p.Perdus.Count > 0 ? $"Fichiers introuvables : {string.Join(", ", p.Perdus)}" : "Projet ouvert");
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Dire(x.Message); } finally { occupe = false; }
    }
    void EnregistrerProjet() { if (Destination("Projet Zapcut|*.zapcut", nom + ".zapcut") is not { } f) return; try { e.P.Enregistrer(f); Dire($"Projet enregistré : {Path.GetFileName(f)}"); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Dire("Le projet n'a pas pu être enregistré"); } }

    /* ---------- fenêtres posées par-dessus ---------- */
    void Voile(UIElement x, string fond, IInputElement focus) { voile.Background = Ui.Hex(fond); voile.Child = x; voile.Visibility = Visibility.Visible; KeyboardNavigation.SetTabNavigation(voile, KeyboardNavigationMode.Cycle); Dispatcher.BeginInvoke(() => focus.Focus(), DispatcherPriority.Input); }
    void FermerVoile() { voile.Visibility = Visibility.Collapsed; voile.Child = null; Focus(); }
    void OublierVideo() { if (video == null) return; try { File.Delete(video); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } video = null; }
    internal async Task Exporter()
    {
        if (occupe || e.Duree <= 0 || stopExport != null) return; if (Voies.Any(v => Mix(v.k + "s") > 0) && !Confirmer("Dans la table de mixage, une piste est sur « Seul » : on n'entendra pas les autres dans ta vidéo. Exporter quand même ?")) return; apercu.Pause(); e.Sel = null; Tout(); OublierVideo(); var fini = stopExport = new(); var f = Path.Combine(Path.GetTempPath(), $"zapcut-{Guid.NewGuid():N}.mp4");
        var titre = new TextBlock { Text = "Création de la vidéo", FontSize = 22, FontWeight = FontWeights.Bold, Margin = new(0, 0, 0, 8) }; var texte = new TextBlock { Text = "Tu peux faire autre chose pendant ce temps, mais laisse Zapcut ouvert.", Foreground = Ui.C("dim"), TextWrapping = TextWrapping.Wrap, Margin = new(0, 0, 0, 14), LineHeight = 22 }; var jauge = new ProgressBar { Maximum = 1, Margin = new(0, 0, 0, 14) }; Ui.Nom(jauge, "Avancement");
        ButtonBase non = null!, ok = null!; ok = Ui.Btn("Enregistrer la vidéo", async () =>
        {
            if (video == null || Destination("Vidéo MP4|*.mp4", nom + ".mp4") is not { } g) return; ok.IsEnabled = false; try { await Task.Run(() => File.Copy(f, g, true)); texte.Text = "Vidéo enregistrée."; } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { texte.Text = "L'enregistrement a échoué. Ferme la vidéo si elle est ouverte ailleurs, ou choisis un autre dossier."; } ok.IsEnabled = true;
        }, "Fort"); ok.Visibility = Visibility.Collapsed; non = Ui.Btn("Annuler", () => { if (stopExport != null) stopExport.Cancel(); else { OublierVideo(); FermerVoile(); } }); non.Background = Ui.C("hi");
        var bts = Ui.Bts(ok, non); bts.Margin = new(0); Voile(new Border { Background = Ui.C("up"), CornerRadius = new(14), Padding = new(24), Width = Math.Min(420, ActualWidth - 60), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Child = Ui.Pile(titre, texte, jauge, bts) }, "#d90a0b0c", non);
        try { await Task.Run(() => Export.Projet(f, e.P, Export.Encodeur(), q => { fini.Token.ThrowIfCancellationRequested(); Dispatcher.BeginInvoke(() => jauge.Value = q); })); video = f; titre.Text = "Ta vidéo est prête"; texte.Text = $"{Edition.Fr(new FileInfo(f).Length / 1048576.0)} Mo, format MP4."; jauge.Visibility = Visibility.Collapsed; ok.Visibility = Visibility.Visible; ((TextBlock)non.Content).Text = "Fermer"; Ui.Nom(non, "Fermer"); ok.Focus(); }
        catch (OperationCanceledException) { FermerVoile(); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { titre.Text = "La vidéo n'a pas pu être créée"; texte.Text = x.Message.Trim(); jauge.Visibility = Visibility.Collapsed; ((TextBlock)non.Content).Text = "Fermer"; Ui.Nom(non, "Fermer"); }
        finally { stopExport = null; if (video == null) try { File.Delete(f); } catch (IOException) { } }
    }
}
