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
    static string Mode => Path.Combine(Dossier, "mode"); const int Entetes = 76;
    static readonly (string k, string n, string? genre, int h)[] Rangees = [("T", "Texte", "text", 30), ("FX", "Effets", "fx", 30), ("V3", "V3", "over", 44), ("V2", "V2", "over", 44), ("V1", "V1", "clip", 56), ("A1", "A1", "aud", 44), ("A2", "A2", "aud", 44), ("M", "Musique", null, 28)];
    const string Oeil = "M2,12 C2,12 6,6 12,6 S22,12 22,12 S18,18 12,18 S2,12 2,12 Z M9,12 a3,3 0 1 0 6,0 a3,3 0 1 0 -6,0", HautParleur = "M4,9 v6 h4 l5,4 V5 L8,9 Z M16,9 a4,4 0 0 1 0,6";
    readonly DockPanel atelier = new() { Background = Ui.C("bande"), ClipToBounds = true, Visibility = Visibility.Collapsed }; readonly ScrollViewer defile = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Visible, Focusable = false }, inspecteur = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Visibility = Visibility.Collapsed };
    readonly Grid voies = new() { Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left, AllowDrop = true }; readonly Canvas objets = new(); readonly StackPanel fonds = new() { VerticalAlignment = VerticalAlignment.Top }, noms = new() { VerticalAlignment = VerticalAlignment.Top }; readonly Graduation temps = new() { Height = 26, Cursor = Cursors.SizeWE }; readonly TranslateTransform iciPro = new();
    ToggleButton boutonPro = null!, aimant = null!; bool pro; double zoom; bool Trois => pro && racine.ActualWidth >= 1000; internal UIElement VoiesPro => voies; internal UIElement Temps => temps; internal double Zoom => zoom; internal ScrollViewer Defile => defile;

    void ConstruireTimeline()
    {
        ButtonBase O(string n, Action f, string? nom = null, bool? on = null) { var b = Ui.Btn(n, f, "Outil", on, nom); b.Margin = new(0, 0, 4, 0); return b; }
        var outils = new DockPanel { Margin = new(8, 6, 4, 6) }; var g = new StackPanel { Orientation = Orientation.Horizontal }; var d = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; aimant = (ToggleButton)O("Aimant", () => Aimanter(false), on: true);
        foreach (var b in new[] { O("Couper", Couper), O("Rogner avant", () => Rogner(false)), O("Rogner après", () => Rogner(true)), O("Dupliquer", () => Faire(e.Dupliquer)), O("Supprimer", () => Faire(e.Supprimer)), aimant }) g.Children.Add(b); foreach (var b in new[] { O("−", () => Zoomer(zoom / 1.4), "Dézoomer"), O("Tout voir", () => { zoom = 0; Bande(); defile.ScrollToLeftEnd(); }), O("+", () => Zoomer(zoom * 1.4), "Zoomer") }) d.Children.Add(b);
        DockPanel.SetDock(g, Dock.Left); outils.Children.Add(g); outils.Children.Add(d); var barreOutils = new ScrollViewer { Content = outils, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };

        /* L'échelle du temps et les noms de pistes restent en place : ils suivent le défilement de la partie centrale. */
        var glisseNoms = new TranslateTransform(); noms.RenderTransform = glisseNoms; defile.ScrollChanged += (_, _) => { temps.Depart = defile.HorizontalOffset; temps.InvalidateVisual(); glisseNoms.Y = -defile.VerticalOffset; };
        Border Ligne(UIElement? x, Brush? f, double h) => new() { Child = x, Background = f, BorderBrush = Ui.C("up"), BorderThickness = new(0, 1, 0, 0), Height = h };
        foreach (var r in Rangees)
        {
            var t = new DockPanel { Margin = new(6, 0, 0, 0) }; void Bascule(string s, string dessin, string quoi)
            { var b = Ui.Btn(Ui.Icone22(Ui.Icone(dessin)), () => Agir(() => e.S.Trk[r.k + s] = e.S.Piste(r.k + s) ? 0 : 1), "Voie", false, $"{quoi} {r.n}"); b.ToolTip = $"{quoi} {r.n}"; ((FrameworkElement)b.Content).Width = ((FrameworkElement)b.Content).Height = 17; b.Uid = r.k + s; DockPanel.SetDock(b, Dock.Right); t.Children.Insert(0, b); }
            if (r.k is "T" or "FX" || r.k[0] == 'V') Bascule("h", Oeil, "Cacher"); if (r.k[0] is 'V' or 'A' or 'M') Bascule("m", HautParleur, "Couper le son de"); t.Children.Add(new TextBlock { Text = r.n, FontSize = 13, VerticalAlignment = VerticalAlignment.Center }); noms.Children.Add(Ligne(t, Ui.Hex("#0f3136"), r.h + 1)); fonds.Children.Add(Ligne(null, null, r.h + 1));
        }
        voies.Children.Add(fonds); voies.Children.Add(objets); voies.Children.Add(new System.Windows.Shapes.Rectangle { Fill = Brushes.White, Width = 2, HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false, RenderTransform = iciPro }); defile.Content = voies; defile.Resources[SystemColors.ControlBrushKey] = Brushes.Transparent; /* le coin entre les deux ascenseurs */
        var grille = new Grid(); grille.ColumnDefinitions.Add(new() { Width = new(Entetes) }); grille.ColumnDefinitions.Add(new()); grille.RowDefinitions.Add(new() { Height = new(27) }); grille.RowDefinitions.Add(new());
        void Case(UIElement x, int l, int c) { Grid.SetRow(x, l); Grid.SetColumn(x, c); grille.Children.Add(x); } Case(Ligne(null, Ui.Hex("#0f3136"), 27), 0, 0); Case(new Border { Child = Ligne(temps, Ui.Hex("#0f3136"), 27), ClipToBounds = true }, 0, 1); Case(new Canvas { Children = { noms }, ClipToBounds = true }, 1, 0); noms.Width = Entetes; Case(defile, 1, 1);
        DockPanel.SetDock(barreOutils, Dock.Top); atelier.Children.Add(barreOutils); atelier.Children.Add(grille); defile.SizeChanged += (_, _) => { if (pro) Bande(); }; GestesPro();
        TextInput += (_, a) => { if (!pro || voile.Visibility == Visibility.Visible || a.OriginalSource is TextBoxBase) return; if (a.Text is "+" or "=") Zoomer(zoom * 1.4); else if (a.Text == "-") Zoomer(zoom / 1.4); else return; a.Handled = true; }; /* le caractère, pas la touche : « - » change de place selon le clavier */
    }
    void Aimanter(bool dire) { e.Aimant = !e.Aimant; aimant.IsChecked = e.Aimant; if (dire) Dire(e.Aimant ? "Aimant activé" : "Aimant coupé"); }
    void Zoomer(double z) { if (zoom == 0) return; double x = e.T * zoom - defile.HorizontalOffset; zoom = Math.Clamp(z, 2, 600); Bande(); defile.UpdateLayout(); defile.ScrollToHorizontalOffset(e.T * zoom - x); defile.UpdateLayout(); }
    void ChangerMode(bool v)
    {
        pro = v; zoom = 0; foreach (var (b, _) in elements.Values) ((Panel)b.Parent).Children.Remove(b); elements.Clear(); objets.Children.Clear(); boutonPro.IsChecked = v; bande.Visibility = v ? Visibility.Collapsed : Visibility.Visible; atelier.Visibility = v ? Visibility.Visible : Visibility.Collapsed; if (v) { onglet = "plans"; phraseOuverte = false; }
        try { Directory.CreateDirectory(Dossier); File.WriteAllText(Mode, v ? "pro" : "simple"); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } Disposer(racine.ActualWidth, racine.ActualHeight); Tout();
    }

    void BandePro()
    {
        double D = e.Duree, vue = defile.ActualWidth - 10; if (vue <= 0) return; if (zoom == 0) zoom = Math.Clamp((vue - 40) / (D > 0 ? D : 10), 4, 400); voies.Width = Math.Max(vue, (D + 4) * zoom); temps.Zoom = zoom; temps.InvalidateVisual(); var vues = new HashSet<(string, double)>(); double y = 0; int i = 0;
        foreach (var r in Rangees)
        {
            var fins = new List<double>(); IEnumerable<object> l = r.genre == null ? [] : e.Liste(r.genre).Cast<object>(); if (r.genre is "over" or "aud") l = l.Where(o => (((Plan)o).N ?? 1) == (r.k is "V3" or "A2" ? 2 : 1)); double s = 0; if (r.genre != "clip") l = l.OrderBy(e.Debut);
            foreach (var o in l)
            {
                double L = Edition.Long(o), t = s; int rang = 0; if (r.genre == "clip") s += L; else { t = e.Debut(o); rang = fins.FindIndex(f => f <= t + .001); if (rang < 0) { rang = fins.Count; fins.Add(0); } fins[rang] = t + L; } var p = o as Plan; var cles = o is Posable { Kf.Count: > 0 } k ? string.Join(' ', k.Kf.Where(q => q.P <= L).Select(q => (q.P * zoom).ToString("F0", CultureInfo.InvariantCulture))) : "";
                Bloc(vues, objets, r.genre!, o, new(Math.Round(t * zoom, 2), Math.Round(Math.Max(8, L * zoom), 2), y + 3 + rang * r.h, r.h - 4, p != null ? Nom(p.Src) + Vite(p) : r.genre == "fx" ? Catalogue.Fx[((Fx)o).Type].Nom : ((Titre)o).Text, e.Sel == (r.genre, Edition.IdDe(o)), p != null ? Affiche(p.Src) : null, cles, r.genre == "aud" ? -p!.In * zoom / p.Speed : 0, r.genre == "aud" ? e.P.Src[p!.Src].Duree * zoom / p.Speed : 0));
            }
            double h = Math.Max(1, fins.Count) * r.h; ((Border)fonds.Children[i]).Height = ((Border)noms.Children[i]).Height = h + 1; foreach (ButtonBase b in ((DockPanel)((Border)noms.Children[i]).Child).Children.OfType<ButtonBase>()) ((ToggleButton)b).IsChecked = e.S.Piste(b.Uid); i++; y += h + 1;
        }
        var mus = objets.Children.OfType<ButtonBase>().FirstOrDefault(b => b.Tag is ("mus", _)); if (e.S.Music == "aucune") objets.Children.Remove(mus); else { if (mus == null) { mus = Ui.Btn("", () => Onglet("musique"), "Element"); mus.Tag = ("mus", (object)this); mus.Background = Ui.Hex("#3f8f7a"); mus.Foreground = Brushes.White; mus.FontSize = 12; mus.Height = 24; objets.Children.Add(mus); } var n = Musiques.First(m => m.k == e.S.Music).n; mus.Content = new TextBlock { Text = n }; Ui.Nom(mus, $"Musique : {n}"); mus.Width = Math.Max(0, D * zoom); Canvas.SetTop(mus, y - 26); }
        objets.Height = y; Ranger(vues); Tete();
    }
    void TetePro() { iciPro.X = e.T * zoom; if (apercu.Joue && (iciPro.X < defile.HorizontalOffset || iciPro.X > defile.HorizontalOffset + defile.ViewportWidth - 50)) defile.ScrollToHorizontalOffset(iciPro.X - 50); }
    string? PisteSous(double y) { for (int i = 0; i < Rangees.Length; i++) { y -= ((Border)fonds.Children[i]).Height; if (y < 0) return Rangees[i].k; } return null; }
    void GestesPro()
    {
        Edition.Geste? tire = null; ButtonBase? tenu = null; double x0 = 0, dernier = 0; bool vide = false; double Ici(MouseEventArgs a) => Ou(a, voies).X;
        void Finir() { if (tire is not { } g) return; tire = null; if (tenu != null) { tenu.RenderTransform = Transform.Identity; Panel.SetZIndex(tenu, 0); } if (!g.Commence) return; e.Deposer(g, Math.Max(0, dernier / zoom)); Tout(); }
        voies.PreviewMouseLeftButtonDown += (_, a) =>
        {
            a.Handled = true; Focus(); vide = false; if (Sous(a.OriginalSource, voies) is not { } s) { vide = true; voies.CaptureMouse(); return; } if (s.k == "mus") { Onglet("musique"); return; }
            bool deja = e.Choisi == s.o; e.Choisir(s.k, s.o); phraseOuverte = false; apercu.Pause(); x0 = dernier = Ici(a); double x = x0 - Canvas.GetLeft(s.b), bord = Bord(s.b.Width); tire = e.Saisir(x >= s.b.Width - bord ? 'r' : x <= bord ? 'l' : 'm'); tenu = s.b; voies.CaptureMouse(); if (!deja) Montrer();
        };
        voies.MouseMove += (_, a) =>
        {
            if (tire is not { } g) return; double x = Ici(a), dx = x - x0; if (!g.Commence && Math.Abs(dx) < 4) return; dernier = x; e.Tirer(g, dx / zoom, PisteSous(Ou(a, voies).Y), zoom);
            if (g is { K: "clip", M: 'm' }) { tenu!.RenderTransform = new TranslateTransform(dx, -4); Panel.SetZIndex(tenu, 3); return; } Bande(); apercu.Placer(); Outils();
        };
        voies.MouseLeftButtonUp += (_, a) => { Finir(); bool rien = vide; voies.ReleaseMouseCapture(); if (rien) { e.Sel = null; Aller(Math.Max(0, Ici(a) / zoom)); Tout(); } }; voies.LostMouseCapture += (_, _) => { Finir(); vide = false; };
        voies.Drop += (_, a) => { if (a.Data.GetData("zapcut") is not string k) return; a.Handled = true; Lacher(k, a.GetPosition(voies)); };
        bool cherche = false; void Suivre(MouseEventArgs a) => Aller((Ou(a, temps).X + defile.HorizontalOffset) / zoom); temps.MouseLeftButtonDown += (_, a) => { Focus(); cherche = true; temps.CaptureMouse(); Suivre(a); }; temps.MouseMove += (_, a) => { if (cherche) Suivre(a); }; temps.MouseLeftButtonUp += (_, _) => temps.ReleaseMouseCapture(); temps.LostMouseCapture += (_, _) => { if (cherche) { cherche = false; Panneau(); } };
        atelier.PreviewMouseWheel += (_, a) => { if (Keyboard.Modifiers == ModifierKeys.Control) Zoomer(zoom * (a.Delta > 0 ? 1.2 : 1 / 1.2)); else if (Keyboard.Modifiers == ModifierKeys.Shift) defile.ScrollToHorizontalOffset(defile.HorizontalOffset - a.Delta); else return; a.Handled = true; };
    }
    /// Un élément vient d'être choisi : ses réglages s'ouvrent, le curseur ne bouge pas.
    void Montrer() { (Trois ? inspecteur : corps).ScrollToTop(); Tout(); }
    /// Un média de la bibliothèque lâché sur une piste.
    internal void Lacher(string k, Point p) { if (!e.P.Src.TryGetValue(k, out var s) || PisteSous(p.Y) is not { } l) return; double t = e.Accrocher(Math.Max(0, p.X / zoom), null, zoom); phraseOuverte = false; Agir(() => e.Poser(k, s.Genre == "audio" ? l == "A2" ? "A2" : "A1" : l[0] == 'V' ? l : "V2", t)); }
    /// La largeur de la poignée : toujours un milieu pour déplacer, même sur un petit élément.
    static double Bord(double largeur) => Math.Min(9, largeur / 4);

    IEnumerable<UIElement> Reglages()
    {
        yield return Ui.H("Projet", 17, false); yield return Ui.P("Sélectionne un élément de la timeline pour le régler."); yield return Format(); yield return Qualite(); yield return Ui.H("Raccourcis", 17, false); var g = new Grid(); g.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new());
        foreach (var (a, b) in new[] { ("Espace", "lecture"), ("S", "couper"), ("Suppr", "effacer"), ("Q / W", "couper le début / la fin"), ("Ctrl + C / V", "copier, coller"), ("Ctrl + D", "dupliquer"), ("Ctrl + Z / Y", "annuler, rétablir"), ("← →", "une image"), ("Maj + ← →", "une seconde"), ("+ / −", "zoom"), ("N", "aimant") })
        { int i = g.RowDefinitions.Count; g.RowDefinitions.Add(new()); var x = new TextBlock { Text = a, FontSize = 14, FontWeight = FontWeights.Bold, Margin = new(0, 0, 14, 7) }; var y = new TextBlock { Text = b, FontSize = 14, Foreground = Ui.C("dim"), TextWrapping = TextWrapping.Wrap }; Grid.SetRow(x, i); Grid.SetRow(y, i); Grid.SetColumn(y, 1); g.Children.Add(x); g.Children.Add(y); } yield return g;
    }

    /// L'échelle du temps. Elle ne dessine que ce qui est visible, même sur une vidéo de plusieurs heures.
    sealed class Graduation : FrameworkElement
    {
        public double Zoom = 40, Depart; static readonly double[] Pas = [.1, .2, .5, 1, 2, 5, 10, 15, 30, 60, 120, 300, 600]; static readonly Typeface Police = new(Ui.Rubik, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal); static readonly Pen Trait = new(Ui.C("ascenseur"), 1);
        public static string Heure(double t, bool images) { long n = (long)Math.Round(t * 30), s = n / 30; return $"{s / 60}:{s % 60:00}" + (images ? $":{n % 30:00}" : ""); }
        protected override void OnRender(DrawingContext d)
        {
            d.DrawRectangle(Brushes.Transparent, null, new(RenderSize)); double p = Pas.FirstOrDefault(x => x * Zoom >= 62, 600), ppp = VisualTreeHelper.GetDpi(this).PixelsPerDip; for (long i = (long)(Depart / (p * Zoom)); i * p * Zoom - Depart < ActualWidth; i++) { double x = Math.Round(i * p * Zoom - Depart) + .5; d.DrawLine(Trait, new(x, 0), new(x, ActualHeight)); d.DrawText(new(Heure(i * p, p < 1), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Police, 12, Ui.C("dim"), ppp), new(x + 4.5, 5)); }
        }
    }
}
