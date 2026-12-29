using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
namespace Zapcut;

/// Range ses enfants en lignes, avec un écart fixe. Min à 0 : chacun sa largeur ; sinon des colonnes égales d'au moins Min.
sealed class Flux : Panel
{
    public double Ecart = 8, Min; public bool Etirer; /* pas de colonne vide */
    Size Ranger(double L, bool poser)
    {
        double x = 0, y = 0, haut = 0, large = 0; bool inf = double.IsInfinity(L); int col = Min > 0 && !inf ? Math.Max(1, (int)((L + Ecart) / (Min + Ecart))) : 0; if (Etirer) col = Math.Min(col, InternalChildren.Count); double w = col > 0 ? (L - Ecart * (col - 1)) / col : Min;
        var ligne = new List<(UIElement e, Rect r)>(); void Fin() { foreach (var (e, r) in ligne) if (poser) e.Arrange(new(r.X, r.Y, r.Width, Min > 0 ? haut : r.Height)); ligne.Clear(); }
        foreach (UIElement e in InternalChildren)
        {
            if (e.Visibility == Visibility.Collapsed) continue; if (!poser) e.Measure(new(Min > 0 ? w : L, double.PositiveInfinity)); var d = e.DesiredSize; double l = Min > 0 ? w : Math.Min(d.Width, L); if (x > 0 && x + l > L + .5) { Fin(); y += haut + Ecart; x = haut = 0; }
            ligne.Add((e, new(x, y, l, d.Height))); x += l + Ecart; haut = Math.Max(haut, d.Height); large = Math.Max(large, x - Ecart);
        }
        Fin(); return new(Min > 0 && !inf ? L : large, y + haut);
    }
    protected override Size MeasureOverride(Size s) => Ranger(s.Width, false);
    protected override Size ArrangeOverride(Size s) { Ranger(s.Width, true); return s; }
}

/// Un curseur qu'on attrape n'importe où. Debut est appelé une fois par geste : tout le geste s'annule d'un coup.
sealed class Curseur : Slider
{
    public Action? Debut; bool geste;
    public Curseur(double min, double max, double pas, double v) { Minimum = min; Maximum = Math.Max(min, max); TickFrequency = SmallChange = pas; SetResourceReference(StyleProperty, typeof(Slider)); LargeChange = Math.Max(pas, (max - min) / 10); IsSnapToTickEnabled = true; Value = v; }
    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e); Focus(); if (GetTemplateChild("PART_Track") is not Track { Thumb: { } b } t || b.IsMouseOver) return;
        Bouge(() => Value = Accrocher(t.ValueFromPoint(e.GetPosition(t)))); UpdateLayout(); b.RaiseEvent(new MouseButtonEventArgs(e.MouseDevice, e.Timestamp, MouseButton.Left) { RoutedEvent = MouseLeftButtonDownEvent }); e.Handled = true;
    }
    double Accrocher(double v) => Math.Clamp(Minimum + Math.Round((v - Minimum) / TickFrequency) * TickFrequency, Minimum, Maximum);
    void Bouge(Action f) { if (!geste) { geste = true; Debut?.Invoke(); } f(); }
    protected override void OnThumbDragDelta(DragDeltaEventArgs e) => Bouge(() => base.OnThumbDragDelta(e));
    protected override void OnThumbDragCompleted(DragCompletedEventArgs e) { base.OnThumbDragCompleted(e); geste = false; }
    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e) { base.OnPreviewMouseLeftButtonUp(e); geste = false; }
    protected override void OnPreviewKeyDown(KeyEventArgs e) { if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End && !geste) { geste = true; Debut?.Invoke(); } base.OnPreviewKeyDown(e); }
    protected override void OnPreviewKeyUp(KeyEventArgs e) { base.OnPreviewKeyUp(e); geste = false; }
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnLostKeyboardFocus(e); geste = false; }
}

/// Les petites briques de l'interface.
static class Ui
{
    public static readonly ResourceDictionary Style = (ResourceDictionary)Application.LoadComponent(new Uri("/Zapcut;component/Style.xaml", UriKind.Relative));
    public static readonly FontFamily Rubik = new(new Uri(Path.Combine(AppContext.BaseDirectory, "polices") + Path.DirectorySeparatorChar), "./#Rubik Light");
    public static Brush C(string k) => (Brush)Style[k]; public static Brush Hex(string h) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(h)); b.Freeze(); return b; }
    public static T Nom<T>(T e, string n) where T : DependencyObject { AutomationProperties.SetName(e, n); return e; }

    /// Un bouton. « appuye » en fait un choix, allumé ou non.
    public static ButtonBase Btn(object contenu, Action f, string style = "Bouton", bool? appuye = null, string? nom = null)
    {
        ButtonBase b = appuye is { } v ? new Choix { IsChecked = v } : new Button(); if (contenu is string s) { contenu = new TextBlock { Text = s, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center }; nom ??= s; }
        b.Content = contenu; b.Style = (Style)Style[style]; if (nom != null) Nom(b, nom); b.Click += (_, _) => { if (InputManager.Current.MostRecentInputDevice is MouseDevice && Window.GetWindow(b) is { } w) w.Focus(); f(); }; return b; /* après un clic, Espace doit lancer la lecture, pas recliquer */
    }
    /// L'état vient toujours du montage, jamais du clic lui-même.
    sealed class Choix : ToggleButton { bool clic; protected override void OnClick() { clic = true; base.OnClick(); clic = false; } protected override void OnToggle() { if (!clic) RaiseEvent(new(ClickEvent)); /* demandé par un lecteur d'écran */ } }
    public static ButtonBase Si(this ButtonBase b, bool actif, string? pourquoi = null) { b.IsEnabled = actif; if (!actif && pourquoi != null) { b.ToolTip = pourquoi; ToolTipService.SetShowOnDisabled(b, true); AutomationProperties.SetHelpText(b, pourquoi); } return b; }
    static T Remplir<T>(T p, IEnumerable<UIElement> l) where T : Panel { foreach (var e in l) p.Children.Add(e); return p; }
    public static Flux Bts(params IEnumerable<UIElement> l) => Remplir(new Flux { Margin = new(0, 0, 0, 12) }, l);
    public static Flux Grille(double min, params IEnumerable<UIElement> l) => Remplir(new Flux { Min = min }, l);
    public static StackPanel Pile(params IEnumerable<UIElement> l) => Remplir(new StackPanel(), l);
    public static TextBlock P(string t) => new TextBlock { Text = t, Foreground = C("dim"), TextWrapping = TextWrapping.Wrap, Margin = new(0, 0, 0, 12), LineHeight = 20 }.Taille("tTexte");
    public static TextBlock H(string t, double taille = 15, bool haut = true) => new() { Text = t, FontSize = taille, FontWeight = FontWeights.Medium, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, haut ? 20 : 0, 0, 8) };
    static TextBlock Taille(this TextBlock t, string cle) { t.SetResourceReference(TextBlock.FontSizeProperty, cle); return t; }
    /// Un dessin au trait, de la couleur du texte qui l'entoure.
    public static System.Windows.Shapes.Path Icone(string d) { var p = new System.Windows.Shapes.Path { Data = Geometry.Parse(d), StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round }; p.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new System.Windows.Data.Binding { Path = new(System.Windows.Documents.TextElement.ForegroundProperty), RelativeSource = System.Windows.Data.RelativeSource.Self }); return p; }
    public static FrameworkElement Icone22(params System.Windows.Shapes.Path[] p) { var c = Remplir(new Canvas { Width = 24, Height = 24 }, p); return new Viewbox { Width = 18, Height = 18, Child = c }; }
    /// Un bouton sans texte. Son nom s'affiche au survol, avec sa touche.
    public static ButtonBase Ic(string dessin, string nom, Action f, bool? on = null, string touche = "") { var b = Btn(Icone22(Icone(dessin)), f, "Outil", on, nom); b.Width = 34; b.Padding = new(0); b.ToolTip = touche == "" ? nom : $"{nom} ({touche})"; ToolTipService.SetShowOnDisabled(b, true); return b; }
    /// Des choix qui s'excluent, dans un même cadre.
    public static Border Segments(params IEnumerable<ButtonBase> l) => Segments(new UniformGrid { Rows = 1 }, l);
    public static Border Segments(Panel g, IEnumerable<ButtonBase> l) { foreach (var b in l) { b.Padding = new(7, 3, 7, 3); g.Children.Add(b); } return new() { Child = g, Background = C("noir"), CornerRadius = new(10), Padding = new(2), Margin = new(0, 0, 0, 12) }; }
}
