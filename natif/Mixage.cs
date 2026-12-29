using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
namespace Zapcut;

/// La table de mixage, sous la lecture : elle prend la place de la timeline, dans les deux modes.
public sealed partial class Fenetre
{
    readonly Border table = new(); ToggleButton boutonMix = null!, boutonTeintes = null!; string tiroir = ""; Plan? teinte;
    /// Ouvre un tiroir à la place de la timeline, ou le referme.
    void Tiroir(string k) { tiroir = tiroir == k ? "" : k; Disposer(racine.ActualWidth, racine.ActualHeight); Table(); Bande(); }
    /// Le plan ou l'incrustation choisi, sinon le plan sous le curseur.
    Plan? Vise => e.Sel?.k is "clip" or "over" ? e.Choisi as Plan : e.S.A(e.T)?.c;
    /// Un réglage à sa valeur d'origine n'est pas écrit dans le projet.
    void Poser(string k, double v, double origine = 0) { if (Math.Abs(v - origine) < 1e-9) e.S.Mix.Remove(k); else e.S.Mix[k] = v; apercu.Regler(); Outils(); }
    double Mix(string k, double origine = 0) => e.S.Mix.GetValueOrDefault(k, origine);
    /// Change le son sans arrêter la lecture : on règle en écoutant.
    void Regler(Action f) { e.Garder(); f(); apercu.Regler(); Table(); Panneau(); Outils(); }

    void Table()
    {
        niveaux.Clear(); boutonMix.IsChecked = tiroir == "mixage"; boutonTeintes.IsChecked = tiroir == "couleurs"; table.Background = Ui.C("bande"); table.Padding = new(12, 8, 12, 8); if (tiroir == "") { table.Child = null; return; } if (tiroir == "couleurs") { TableCouleurs(); return; }
        double haut = Trois && !grand ? Math.Clamp(racine.ActualHeight * .44 - 167, 112, 320) : 112; /* les curseurs grandissent avec la fenêtre */
        var baisser = Ui.Btn("Baisser la musique quand on parle", () => Regler(() => e.S.Duck = !e.S.Duck), appuye: e.S.Duck); var zero = Ui.Btn("Remettre à zéro", () => Regler(() => { e.S.Mix.Clear(); e.S.Mvol = .6; e.S.Duck = false; foreach (var v in Voies) e.S.Trk.Remove(v.k + "m"); }));
        var outils = Ui.Bts(baisser); outils.Margin = new(0); outils.VerticalAlignment = VerticalAlignment.Center; if (e.S.Duck) outils.Children.Add(new Border { Width = 190, Child = Mini("Musique quand on parle", "Reste", 0, .8, .05, () => Mix("D", .25), v => Poser("D", v, .25), v => $"{Math.Round(v * 100)} %", .25) }); outils.Children.Add(zero);
        var entete = EnteteTiroir("Table de mixage", outils);
        var g = new UniformGrid { Rows = 1, MinWidth = Voies.Length * 150, HorizontalAlignment = HorizontalAlignment.Left }; g.SetBinding(WidthProperty, new System.Windows.Data.Binding("ViewportWidth") { RelativeSource = new(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(ScrollViewer), 1) }); foreach (var v in Voies) g.Children.Add(Tranche(v.k, v.n, v.v, haut));
        table.Child = new DockPanel { Children = { entete, new ScrollViewer { Content = g, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false } } };
    }
    DockPanel EnteteTiroir(string nom, UIElement outils)
    {
        var titre = Ui.H(nom, 14, false); titre.Margin = new(0, 0, 16, 0); titre.VerticalAlignment = VerticalAlignment.Center; var fermer = Ui.Ic("M6,6 L18,18 M18,6 L6,18", "Fermer la table", () => Tiroir(tiroir)); DockPanel.SetDock(fermer, Dock.Right); DockPanel.SetDock(titre, Dock.Left);
        var d = new DockPanel { Margin = new(0, 0, 0, 8), Children = { fermer, titre, outils } }; DockPanel.SetDock(d, Dock.Top); return d;
    }
    /// Les couleurs du plan à gauche, l'ambiance de toute la vidéo à droite.
    void TableCouleurs()
    {
        var o = teinte = Vise; var outils = Ui.Bts(); outils.Margin = new(0); outils.VerticalAlignment = VerticalAlignment.Center; ScrollViewer Defilant(UIElement x) => new() { Content = x, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }; UIElement gauche = Ui.P("Place le curseur sur un plan pour régler ses couleurs.");
        if (o != null)
        {
            outils.Children.Add(Act("Même réglage sur tous les plans", () => { foreach (var c in e.S.Clips) (c.Lu, c.Co, c.Sa, c.Fl) = (o.Lu, o.Co, o.Sa, o.Fl); Dire("Couleurs copiées sur tous les plans"); })); outils.Children.Add(Act("Couleurs d'origine", () => { o.Lu = o.Co = o.Sa = 1; o.Fl = 0; }));
            int i = e.S.Clips.IndexOf(o); var n = Ui.P(i < 0 ? "Vidéo posée par-dessus" : $"Plan {i + 1}"); n.Margin = new(0, 0, 0, 6); gauche = Ui.Pile([n, .. Nuances(o)]);
        }
        var g = new Grid { MaxHeight = grand || !pro ? 230 : double.PositiveInfinity }; g.ColumnDefinitions.Add(new() { Width = new(.32, GridUnitType.Star), MaxWidth = 460 }); g.ColumnDefinitions.Add(new() { Width = new(.68, GridUnitType.Star) }); var a = Defilant(gauche); a.Padding = new(0, 0, 16, 0); var b = Defilant(Ui.Pile(Ambiances())); Grid.SetColumn(b, 1); g.Children.Add(a); g.Children.Add(b);
        table.Child = new DockPanel { Children = { EnteteTiroir("Couleurs", outils), g } };
    }
    /// Mode Pro : les gestes rapides sur le plan, à droite du lecteur.
    UIElement Rapides()
    {
        ButtonBase B(string d, string n, Action<Plan> f, bool clip = false) => Ui.Ic(d, n, () => { if (Vise is not { } p || clip && p.T != null) Dire("Place le curseur sur un plan de la piste principale"); else f(p); }); var boucle = Ui.Ic("M7,7 H17 A4,4 0 0 1 17,17 H7 A4,4 0 0 1 7,7 M10,4 L7,7 L10,10", "Lecture en boucle", () => { apercu.EnBoucle = !apercu.EnBoucle; Dire(apercu.EnBoucle ? "Lecture en boucle" : "Lecture normale"); }, false); boucle.Click += (_, _) => ((ToggleButton)boucle).IsChecked = apercu.EnBoucle;
        var p = new StackPanel { Margin = new(3, 6, 3, 6) }; foreach (var x in new[] {
            B(DTourner, "Pivoter le plan", p => Agir(() => p.Rot = (p.Rot + 1) % 4)), B(DMiroir, "Retourner le plan en miroir", p => Agir(() => p.Flip = !p.Flip)), B("M3,6 H21 V18 H3 Z M8,6 V18 M16,6 V18", "Remplir l'écran ou voir l'image entière", p => Agir(() => p.Fit = p.Fit == "entier" ? "" : "entier"), true),
            B("M3,5 H21 V19 H3 Z M12,12 H18 V16 H12 Z", "Mettre le plan par-dessus", p => { if (e.S.Clips.Count < 2) { Dire("Il faut au moins deux plans"); return; } e.Choisir("clip", p); Faire(() => e.Vers("V2")); }, true), B(HautParleur, "Couper ou remettre le son du plan", p => Agir(() => p.Vol = p.Vol == 0 ? 1 : 0)), B(DNote, "Détacher le son du plan", async p => await Detacher(p), true),
            boucle, Ui.Ic(DImport, "Enregistrer l'image affichée", EnregistrerImage) }) p.Children.Add(x);
        return new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false };
    }
    /// Un petit curseur avec son nom et sa valeur. Double clic : valeur d'origine.
    UIElement Mini(string nom, string court, double a, double b, double pas, Func<double> lire, Action<double> ecrire, Func<double, string> dire, double origine = 0)
    {
        var v = new TextBlock { Text = dire(lire()), FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Right }; var c = Ui.Nom(new Curseur(a, b, pas, lire()), nom); c.Debut = e.Garder; c.ValueChanged += (_, x) => { ecrire(Math.Round(x.NewValue, 2)); v.Text = dire(lire()); }; c.MouseDoubleClick += (_, _) => { e.Garder(); c.Value = origine; };
        return Ui.Pile(new Grid { Children = { new TextBlock { Text = court, FontSize = 11.5, Foreground = Ui.C("dim") }, v } }, c);
    }
    UIElement Tranche(string k, string nom, int voie, double haut)
    {
        static string Pc(double v) => $"{Math.Floor(v * 100 + .5)} %"; double Vol() => k == "M" ? e.S.Mvol : Mix(k, 1); double normal = k == "M" ? .6 : 1; var pc = new TextBlock { Text = Pc(Vol()), FontSize = 12, Foreground = Ui.C("dim") }; DockPanel.SetDock(pc, Dock.Right);
        var c = Ui.Nom(new Curseur(0, 1.5, .01, Vol()) { Orientation = Orientation.Vertical }, $"Volume {nom}"); c.Debut = e.Garder; c.MouseDoubleClick += (_, _) => { e.Garder(); c.Value = normal; };
        c.ValueChanged += (_, a) => { double v = Math.Round(a.NewValue, 2); if (k == "M") { e.S.Mvol = v; apercu.Regler(); Outils(); } else Poser(k, v, 1); pc.Text = Pc(v); };
        var h = new ScaleTransform(1, 0, 0, haut); static GradientStop S(string c, double o) => new((Color)ColorConverter.ConvertFromString(c), o); var plein = new Border { Background = new LinearGradientBrush([S("#7fcfb4", .6), S("#ffd27a", .85), S("#ff6f4e", 1)], new(0, 1), new(0, 0)), CornerRadius = new(3), RenderTransform = h }; var vu = new Border { Width = 6, CornerRadius = new(3), Background = Ui.C("noir"), Child = plein, ClipToBounds = true }; niveaux.Add((voie, vu, h));
        var corps = new DockPanel { Height = haut, Margin = new(0, 6, 0, 6) }; DockPanel.SetDock(vu, Dock.Left); DockPanel.SetDock(c, Dock.Left); corps.Children.Add(vu); corps.Children.Add(c); UIElement bas;
        if (k == "G") { corps.Children.Add(new TextBlock { Text = "Tout le son passe ici, puis par un limiteur qui l'empêche de saturer.", MaxWidth = 90, FontSize = 11.5, Foreground = Ui.C("dim"), TextWrapping = TextWrapping.Wrap, Margin = new(6, 0, 0, 0) }); bas = new Border { Height = 28 }; }
        else
        {
            static string Db(double v) => v == 0 ? "0 dB" : $"{(v > 0 ? "+" : "−")}{Math.Abs(v)} dB"; static string Cote(double v) => v == 0 ? "Milieu" : $"{Math.Round(Math.Abs(v) * 100)} % {(v < 0 ? "G" : "D")}"; UIElement R(string n, string s, double m, double pas, Func<double, string> d) => Mini($"{n} {nom}", n, -m, m, pas, () => Mix(k + s), v => Poser(k + s, v), d);
            corps.Children.Add(new Border { Margin = new(6, 0, 0, 0), Child = new UniformGrid { Columns = 1, Children = { R("Aigus", "a", 12, 1, Db), R("Graves", "b", 12, 1, Db), R("Côté", "p", 1, .05, Cote) } } });
            ButtonBase B(string t, string n, bool on, string aide, Action f) { var b = Ui.Btn(t, () => Regler(f), "Moitie", on, $"{n} {nom}"); b.ToolTip = aide; b.FontSize = 12; return b; }
            var l = new List<ButtonBase> { B("Muet", "Muet", e.S.Piste(k + "m"), "Couper le son de cette piste", () => e.S.Trk[k + "m"] = e.S.Piste(k + "m") ? 0 : 1), B("Seul", "Seul", Mix(k + "s") > 0, "N'écouter que cette piste. L'export aussi.", () => Poser(k + "s", Mix(k + "s") > 0 ? 0 : 1)) };
            if (k is not ("FX" or "M")) l.Add(B("Voix", "Voix claire", Mix(k + "v") > 0, "Voix claire : enlève le grondement et remonte ce qui est dit doucement", () => Poser(k + "v", Mix(k + "v") > 0 ? 0 : 1))); var s = Ui.Segments(l); s.Margin = new(0); bas = s;
        }
        return new Border { Background = Ui.C(k == "G" ? "hi" : "up"), CornerRadius = new(8), Padding = new(8), Margin = new(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Top, Child = Ui.Pile(new DockPanel { Children = { pc, new TextBlock { Text = nom, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 12.5, FontWeight = FontWeights.Medium } } }, corps, bas) };
    }
}
