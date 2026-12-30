using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Zapcut;

/// Le mode Pro : la timeline à plusieurs pistes et ses gestes. Les réglages restent ceux de Panneau.cs.
sealed partial class Fenetre
{
    static string Mode => Path.Combine(Dossier, "mode"); const int Entetes = 104;
    static readonly (string k, string n, string? genre, int h)[] Rangees = [("T", "Texte", "text", 30), ("FX", "Effets", "fx", 30), ("V3", "V3", "over", 44), ("V2", "V2", "over", 44), ("V1", "V1", "clip", 56), ("A1", "A1", "aud", 44), ("A2", "A2", "aud", 44), ("M", "Musique", null, 28)];
    const string Oeil = "M2,12 C2,12 6,6 12,6 S22,12 22,12 S18,18 12,18 S2,12 2,12 Z M9,12 a3,3 0 1 0 6,0 a3,3 0 1 0 -6,0", HautParleur = "M4,9 v6 h4 l5,4 V5 L8,9 Z M16,9 a4,4 0 0 1 0,6";
    readonly DockPanel atelier = new() { Background = Ui.C("bande"), ClipToBounds = true, Visibility = Visibility.Collapsed }; readonly ScrollViewer defile = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Visible, Focusable = false }, inspecteur = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Visibility = Visibility.Collapsed };
    readonly Grid voies = new() { Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left, AllowDrop = true }; readonly Canvas objets = new(); readonly StackPanel fonds = new() { VerticalAlignment = VerticalAlignment.Top }, noms = new() { VerticalAlignment = VerticalAlignment.Top }; readonly Graduation temps = new() { Height = 26, Cursor = Cursors.SizeWE }; readonly TranslateTransform iciPro = new();
    ToggleButton aimant = null!; readonly TranslateTransform iciHaut = new(); bool pro; double zoom; bool Trois => pro && racine.ActualWidth >= 1000; internal UIElement VoiesPro => voies; internal UIElement Temps => temps; internal double Zoom => zoom; internal ScrollViewer Defile => defile;

    void ConstruireTimeline()
    {
        static UIElement Trait() => new Border { Width = 1, Height = 18, Background = Ui.C("hi"), Margin = new(6, 0, 6, 0) };
        var outils = new DockPanel { Margin = new(8, 4, 8, 4) }; var g = new StackPanel { Orientation = Orientation.Horizontal }; var d = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; aimant = (ToggleButton)Ui.Ic(DAimant, "Aimant", () => Aimanter(false), true, "N");
        foreach (var b in new[] { Ui.Ic(DCiseaux, "Couper", Couper, touche: "S"), Ui.Ic(DAvant, "Rogner avant", () => Rogner(false), touche: "Q"), Ui.Ic(DApres, "Rogner après", () => Rogner(true), touche: "W"), Ui.Ic("M6,3 V21 M12,3 V21 M18,3 V21 M3,12 H21", "Couper toutes les pistes", CouperTout, touche: "Maj S"), Trait(), Ui.Ic(DDouble, "Dupliquer", () => Faire(e.Dupliquer), touche: "Ctrl D"), Ui.Ic(DPoubelle, "Supprimer", () => Faire(e.Supprimer), touche: "Suppr"), Ui.Ic(DRefermer, "Supprimer et refermer le trou", () => Faire(e.Refermer), touche: "Maj Suppr"), Trait(), Ui.Ic(DGel, "Arrêt sur image", async () => await Geler(), touche: "G"), Ui.Ic(DTexte, "Ajouter un texte", () => NouveauTexte("impact"), touche: "T"), Ui.Ic(DDrapeau, "Repère", Repere, touche: "M"), Trait(), Ui.Ic(DOnde, "Couper les silences", async () => await CouperSilences()), Ui.Ic(DBaguette, "Montage automatique", async () => await Automatique()) }) g.Children.Add(b);
        foreach (var b in new[] { aimant, Trait(), Ui.Ic(DMoins, "Dézoomer", () => Zoomer(zoom / 1.4), touche: "−"), Ui.Ic(DTout, "Tout voir", ToutVoir), Ui.Ic(DPlus, "Zoomer", () => Zoomer(zoom * 1.4), touche: "+") }) d.Children.Add(b);
        DockPanel.SetDock(g, Dock.Left); outils.Children.Add(g); outils.Children.Add(d); var barreOutils = new ScrollViewer { Content = outils, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };

        /* L'échelle du temps et les noms de pistes restent en place : ils suivent le défilement de la partie centrale. */
        var glisseNoms = new TranslateTransform(); noms.RenderTransform = glisseNoms; defile.ScrollChanged += (_, _) => { temps.Depart = defile.HorizontalOffset; iciHaut.X = e.T * zoom - defile.HorizontalOffset; temps.InvalidateVisual(); glisseNoms.Y = -defile.VerticalOffset; };
        Border Ligne(UIElement? x, Brush? f, double h) => new() { Child = x, Background = f, BorderBrush = Ui.C("trait"), BorderThickness = new(0, 1, 0, 0), Height = h };
        foreach (var r in Rangees)
        {
            var t = new DockPanel { Margin = new(10, 0, 4, 0), Background = Brushes.Transparent }; t.MouseRightButtonUp += (_, a) => { a.Handled = true; OuvrirMenu(MenuPiste(r)); }; void Bascule(string s, string dessin, string quoi)
            { var b = Ui.Btn(Ui.Icone22(Ui.Icone(dessin)), () => Agir(() => e.S.Trk[r.k + s] = e.S.Piste(r.k + s) ? 0 : 1), "Voie", false, $"{quoi} {r.n}"); b.ToolTip = $"{quoi} {r.n}"; ((FrameworkElement)b.Content).Width = ((FrameworkElement)b.Content).Height = 15; b.Uid = r.k + s; DockPanel.SetDock(b, Dock.Right); t.Children.Insert(0, b); }
            if (r.k is "T" or "FX" || r.k[0] == 'V') Bascule("h", Oeil, "Cacher"); if (r.k[0] is 'V' or 'A' or 'M') Bascule("m", HautParleur, "Couper le son de"); t.Children.Add(new TextBlock { Text = r.n, FontSize = 12.5, Foreground = Ui.C("dim"), VerticalAlignment = VerticalAlignment.Center }); noms.Children.Add(Ligne(t, Ui.C("bande"), r.h + 1)); fonds.Children.Add(Ligne(null, r.genre == "clip" ? Ui.C("up") : null, r.h + 1));
        }
        voies.Children.Add(fonds); voies.Children.Add(objets); voies.Children.Add(new System.Windows.Shapes.Rectangle { Fill = Ui.C("hot"), Width = 2, HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false, RenderTransform = iciPro }); defile.Content = voies; defile.Resources[SystemColors.ControlBrushKey] = Brushes.Transparent; /* le coin entre les deux ascenseurs */
        var grille = new Grid(); grille.ColumnDefinitions.Add(new() { Width = new(Entetes) }); grille.ColumnDefinitions.Add(new()); grille.RowDefinitions.Add(new() { Height = new(27) }); grille.RowDefinitions.Add(new());
        void Case(UIElement x, int l, int c) { Grid.SetRow(x, l); Grid.SetColumn(x, c); grille.Children.Add(x); } Case(Ligne(null, Ui.C("bande"), 27), 0, 0); Case(new Border { Child = new Grid { Children = { Ligne(temps, Ui.C("bande"), 27), new System.Windows.Shapes.Path { Data = Geometry.Parse("M-5,8 H7 V16 L2,22 H0 L-5,16 Z"), Fill = Ui.C("hot"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, RenderTransform = iciHaut } } }, ClipToBounds = true }, 0, 1); Case(new Canvas { Children = { noms }, ClipToBounds = true }, 1, 0); noms.Width = Entetes; Case(defile, 1, 1);
        DockPanel.SetDock(barreOutils, Dock.Top); atelier.Children.Add(barreOutils); atelier.Children.Add(grille); defile.SizeChanged += (_, _) => { if (pro) Bande(); }; GestesPro(); temps.MouseRightButtonUp += (_, a) => { a.Handled = true; double x = Math.Clamp((Ou(a, temps).X + defile.HorizontalOffset) / zoom, 0, Math.Max(0, e.Duree)); OuvrirMenu([MRepere(x), M("Enlever tous les repères", () => Agir(() => e.S.Marques = null), si: e.Reperes.Count > 0), Sep, M("Tout voir", ToutVoir, "", DTout)]); };
        TextInput += (_, a) => { if (!pro || voile.Visibility == Visibility.Visible || a.OriginalSource is TextBoxBase) return; if (a.Text is "+" or "=") Zoomer(zoom * 1.4); else if (a.Text == "-") Zoomer(zoom / 1.4); else return; a.Handled = true; }; /* le caractère, pas la touche : « - » change de place selon le clavier */
    }
    void Aimanter(bool dire) { e.Aimant = !e.Aimant; aimant.IsChecked = e.Aimant; if (dire) Dire(e.Aimant ? "Aimant activé" : "Aimant coupé"); }
    void Zoomer(double z) { if (zoom == 0) return; double x = e.T * zoom - defile.HorizontalOffset; zoom = Math.Clamp(z, 2, 600); Bande(); defile.UpdateLayout(); defile.ScrollToHorizontalOffset(e.T * zoom - x); defile.UpdateLayout(); }
    void ChangerMode(bool v)
    {
        apercu.Pause(); foreach (var (k, a, b) in new[] { ("hBouton", 34.0, 30.0), ("tBouton", 14, 13), ("tTexte", 14, 13) }) Ui.Style[k] = v ? b : a; ((ToggleButton)modeSimple).IsChecked = !v; ((ToggleButton)modePro).IsChecked = v; pro = v; zoom = 0; foreach (var (b, _) in elements.Values) ((Panel)b.Parent).Children.Remove(b); elements.Clear(); objets.Children.Clear(); if (v) { onglet = "plans"; phraseOuverte = false; }
        try { Directory.CreateDirectory(Dossier); File.WriteAllText(Mode, v ? "pro" : "simple"); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } Disposer(racine.ActualWidth, racine.ActualHeight); Tout();
    }

    IEnumerable<object> SurPiste((string k, string n, string? genre, int h) r) => e.Liste(r.genre!).Cast<object>().Where(o => r.genre is not ("over" or "aud") || (((Plan)o).N ?? 1) == (r.k is "V3" or "A2" ? 2 : 1));
    void BandePro()
    {
        double D = e.Duree, vue = defile.ActualWidth - 10; if (vue <= 0) return; if (zoom == 0) zoom = Math.Clamp((vue - 40) / (D > 0 ? D : 10), 4, 400); voies.Width = Math.Max(vue, (D + 4) * zoom); temps.Zoom = zoom; temps.Reperes = e.Reperes; temps.InvalidateVisual(); var vues = new HashSet<(string, double)>(); double y = 0; int i = 0;
        foreach (var r in Rangees)
        {
            var fins = new List<double>(); IEnumerable<object> l = r.genre == null ? [] : e.Liste(r.genre).Cast<object>(); if (r.genre != null) l = SurPiste(r); double s = 0; if (r.genre != "clip") l = l.OrderBy(e.Debut);
            foreach (var o in l)
            {
                double L = Edition.Long(o), t = s; int rang = 0; if (r.genre == "clip") s += L; else { t = e.Debut(o); rang = fins.FindIndex(f => f <= t + .001); if (rang < 0) { rang = fins.Count; fins.Add(0); } fins[rang] = t + L; } var p = o as Plan; var cles = o is Posable { Kf.Count: > 0 } k ? string.Join(' ', k.Kf.Where(q => q.P <= L).Select(q => (q.P * zoom).ToString("F0", CultureInfo.InvariantCulture))) : "";
                Bloc(vues, objets, r.genre!, o, new(Math.Round(t * zoom, 2), Math.Round(Math.Max(8, L * zoom), 2), y + 3 + rang * r.h, r.h - 4, p != null ? Nom(p.Src) + Vite(p) : r.genre == "fx" ? Catalogue.Fx[((Fx)o).Type].Nom : ((Titre)o).Text, e.EstChoisi(r.genre!, o), p != null ? Affiche(p.Src) : null, cles, r.genre == "aud" ? -p!.In * zoom / p.Speed : 0, r.genre == "aud" ? e.P.Src[p!.Src].Duree * zoom / p.Speed : 0));
            }
            double h = Math.Max(1, fins.Count) * r.h; ((Border)fonds.Children[i]).Height = ((Border)noms.Children[i]).Height = h + 1; foreach (ButtonBase b in ((DockPanel)((Border)noms.Children[i]).Child).Children.OfType<ButtonBase>()) ((ToggleButton)b).IsChecked = e.S.Piste(b.Uid); i++; y += h + 1;
        }
        var mus = objets.Children.OfType<ButtonBase>().FirstOrDefault(b => b.Tag is ("mus", _)); if (e.S.Music == "aucune") objets.Children.Remove(mus); else { if (mus == null) { mus = Ui.Btn("", () => Onglet("musique"), "Element"); mus.Tag = ("mus", (object)this); mus.Background = Genres["aud"].fond; mus.Foreground = Genres["aud"].encre; mus.FontSize = 12; mus.Height = 24; objets.Children.Add(mus); } var n = Musiques.First(m => m.k == e.S.Music).n; mus.Content = new TextBlock { Text = n }; Ui.Nom(mus, $"Musique : {n}"); mus.Width = Math.Max(0, D * zoom); Canvas.SetTop(mus, y - 26); }
        objets.Height = y; Ranger(vues); Tete();
    }
    void TetePro() { iciPro.X = e.T * zoom; iciHaut.X = iciPro.X - defile.HorizontalOffset; if (apercu.Joue && apercu.Regarde == null && (iciPro.X < defile.HorizontalOffset || iciPro.X > defile.HorizontalOffset + defile.ViewportWidth - 50)) defile.ScrollToHorizontalOffset(iciPro.X - 50); }
    string? PisteSous(double y) { for (int i = 0; i < Rangees.Length; i++) { y -= ((Border)fonds.Children[i]).Height; if (y < 0) return Rangees[i].k; } return null; }
    void GestesPro()
    {
        Edition.Geste? tire = null; ButtonBase? tenu = null; double x0 = 0, dernier = 0; bool vide = false; Point? coin = null; (string, double)[] deja0 = []; var cadre = new Border { BorderBrush = Ui.C("ink"), BorderThickness = new(1), Background = Ui.Hex("#22ffffff"), IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed }; voies.Children.Add(cadre); double Ici(MouseEventArgs a) => Ou(a, voies).X;
        void Finir() { if (tire is not { } g) return; tire = null; if (tenu != null) { tenu.RenderTransform = Transform.Identity; Panel.SetZIndex(tenu, 0); } if (!g.Commence) return; e.Deposer(g, Math.Max(0, dernier / zoom)); Tout(); }
        voies.PreviewMouseLeftButtonDown += (_, a) =>
        {
            a.Handled = true; Focus(); vide = false; if (Sous(a.OriginalSource, voies) is not { } s) { vide = true; coin = Ou(a, voies); deja0 = !Ctrl() ? [] : e.Lot.Count > 0 ? [.. e.Lot] : e.Sel is { } u ? [u] : []; voies.CaptureMouse(); return; } if (s.k == "mus") { Onglet("musique"); return; }
            coin = null; if (Ctrl()) { phraseOuverte = false; apercu.Pause(); e.Cocher(s.k, s.o); Montrer(); return; } bool deja = e.Choisi == s.o && e.Lot.Count == 0; e.Choisir(s.k, s.o); phraseOuverte = false; apercu.Pause(); x0 = dernier = Ici(a); double x = x0 - Canvas.GetLeft(s.b), bord = Bord(s.b.Width); tire = e.Saisir(x >= s.b.Width - bord ? 'r' : x <= bord ? 'l' : 'm'); tenu = s.b; voies.CaptureMouse(); if (!deja) Montrer();
        };
        voies.MouseMove += (_, a) =>
        {
            if (coin is { } c0 && Ou(a, voies) is var p && ((p - c0).Length >= 5 || !vide)) { Entourer(c0, p); return; } if (tire is not { } g) return; double x = Ici(a), dx = x - x0; if (!g.Commence && Math.Abs(dx) < 4) return; dernier = x; e.Tirer(g, dx / zoom, PisteSous(Ou(a, voies).Y), zoom);
            if (g is { K: "clip", M: 'm' }) { tenu!.RenderTransform = new TranslateTransform(dx, -4); Panel.SetZIndex(tenu, 3); return; } Bande(); apercu.Placer(); Outils();
        };
        /* Un rectangle tiré depuis un endroit vide choisit tout ce qu'il touche. Avec Ctrl, il s'ajoute au choix. */
        void Entourer(Point c0, Point p)
        {
            vide = false; var z = new Rect(c0, new Point(Math.Max(0, p.X), Math.Clamp(p.Y, 0, objets.Height))); cadre.Margin = new(z.X, z.Y, 0, 0); cadre.Width = z.Width; cadre.Height = z.Height; cadre.Visibility = Visibility.Visible;
            var l = elements.Where(x => z.IntersectsWith(new(x.Value.v.X, x.Value.v.Y, x.Value.v.L, x.Value.v.H))).Select(x => x.Key).Concat(deja0).Distinct().ToList(); if (l.Count == (e.Lot.Count > 0 ? e.Lot.Count : e.Sel == null ? 0 : 1) && l.All(x => e.Lot.Contains(x) || e.Sel == x)) return; e.Choisir(l); Bande();
        }
        voies.MouseLeftButtonUp += (_, a) => { Finir(); bool tour = coin != null && !vide; coin = null; cadre.Visibility = Visibility.Collapsed; if (tour) { phraseOuverte = false; voies.ReleaseMouseCapture(); Montrer(); return; } bool rien = vide; voies.ReleaseMouseCapture(); if (rien) { e.Sel = null; Aller(Math.Max(0, Ici(a) / zoom)); Tout(); } }; voies.LostMouseCapture += (_, _) => { Finir(); vide = false; coin = null; cadre.Visibility = Visibility.Collapsed; };
        bool cherche = false; void Suivre(MouseEventArgs a) => Aller((Ou(a, temps).X + defile.HorizontalOffset) / zoom); temps.MouseLeftButtonDown += (_, a) => { Focus(); cherche = true; temps.CaptureMouse(); Suivre(a); }; temps.MouseMove += (_, a) => { if (cherche) Suivre(a); }; temps.MouseLeftButtonUp += (_, _) => temps.ReleaseMouseCapture(); temps.LostMouseCapture += (_, _) => { if (cherche) { cherche = false; Panneau(); } };
        atelier.PreviewMouseWheel += (_, a) => { if (Keyboard.Modifiers == ModifierKeys.Control) Zoomer(zoom * (a.Delta > 0 ? 1.2 : 1 / 1.2)); else if (Keyboard.Modifiers == ModifierKeys.Shift) defile.ScrollToHorizontalOffset(defile.HorizontalOffset - a.Delta); else return; a.Handled = true; };
    }
    /// Un élément vient d'être choisi : ses réglages s'ouvrent, le curseur ne bouge pas.
    void Montrer() { (Trois ? inspecteur : corps).ScrollToTop(); Tout(); }
    /// La largeur de la poignée : toujours un milieu pour déplacer, même sur un petit élément.
    static double Bord(double largeur) => Math.Min(9, largeur / 4);

    IEnumerable<UIElement> Reglages()
    {
        yield return Ui.H("Projet", haut: false); yield return Ui.P("Choisis un élément de la timeline pour le régler, ou fais un clic droit dessus pour voir tout ce que tu peux lui faire."); yield return Etiquette("Qualité de l'export", Qualite()); yield return Ui.H("Raccourcis"); var g = new Grid(); g.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new());
        foreach (var (a, b) in new[] { ("Espace", "lecture"), ("S", "couper"), ("Maj S", "couper toutes les pistes"), ("Q / W", "enlever avant / après"), ("Ctrl clic", "choisir plusieurs éléments"), ("Ctrl A", "tout choisir"), ("Suppr", "effacer"), ("Maj Suppr", "effacer et refermer"), ("G", "arrêt sur image"), ("T", "texte"), ("M", "repère"), ("Ctrl C / V / X", "copier, coller, couper"), ("Ctrl D", "dupliquer"), ("Ctrl Z / Y", "annuler, rétablir"), ("← →", "une image"), ("Maj ← →", "une seconde"), ("↑ ↓", "coupe d'avant, d'après"), ("Ctrl ← →", "décaler d'une image"), ("+ / −", "zoom"), ("N", "aimant"), ("F", "plein écran") })
        { int i = g.RowDefinitions.Count; g.RowDefinitions.Add(new()); var x = new TextBlock { Text = a, FontSize = 12.5, FontWeight = FontWeights.Medium, Margin = new(0, 0, 12, 6) }; var y = new TextBlock { Text = b, FontSize = 12.5, Foreground = Ui.C("dim"), TextWrapping = TextWrapping.Wrap }; Grid.SetRow(x, i); Grid.SetRow(y, i); Grid.SetColumn(y, 1); g.Children.Add(x); g.Children.Add(y); } yield return g;
    }

    /// L'échelle du temps. Elle ne dessine que ce qui est visible, même sur une vidéo de plusieurs heures.
    sealed class Graduation : FrameworkElement
    {
        public double Zoom = 40, Depart; public IReadOnlyList<double> Reperes = []; static readonly double[] Pas = [.1, .2, .5, 1, 2, 5, 10, 15, 30, 60, 120, 300, 600]; static readonly Typeface Police = new(Ui.Rubik, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal); static readonly Pen Trait = new(Ui.C("ascenseur"), 1);
        public static string Heure(double t, bool images) { long n = (long)Math.Round(t * 30), s = n / 30; return $"{s / 60}:{s % 60:00}" + (images ? $":{n % 30:00}" : ""); }
        static readonly Geometry Drapeau = Geometry.Parse("M0,2 H9 L6,5.5 L9,9 H1.5 V26 H0 Z");
        protected override void OnRender(DrawingContext d)
        {
            d.DrawRectangle(Brushes.Transparent, null, new(RenderSize)); double p = Pas.FirstOrDefault(x => x * Zoom >= 62, 600), ppp = VisualTreeHelper.GetDpi(this).PixelsPerDip; for (long i = (long)(Depart / (p * Zoom)); i * p * Zoom - Depart < ActualWidth; i++) { double x = Math.Round(i * p * Zoom - Depart) + .5; d.DrawLine(Trait, new(x, 16), new(x, ActualHeight)); d.DrawText(new(Heure(i * p, p < 1), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Police, 11, Ui.C("dim"), ppp), new(x + 4.5, 7)); }
            foreach (var m in Reperes) { double x = Math.Round(m * Zoom - Depart); if (x >= -8 && x <= ActualWidth) { d.PushTransform(new TranslateTransform(x, 0)); d.DrawGeometry(Ui.C("sun"), null, Drapeau); d.Pop(); } }
        }
    }
}
