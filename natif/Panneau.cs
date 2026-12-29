using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Zapcut;

/// Le panneau : onglets, réglages de l'élément choisi, phrases. Refait en entier à chaque changement, comme panel() dans app/index.html.
sealed partial class Fenetre
{
    readonly ScrollViewer corps = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }; readonly Grid modes = new(); readonly DockPanel onglets = new() { Margin = new(12, 6, 12, 0) }; ButtonBase parBoutons = null!, parPhrase = null!; string onglet = "effets", phrase = "", note = "", travail = "", cherche = ""; bool phraseOuverte; readonly HashSet<string> ouverts = []; readonly List<(int voie, Border barre, ScaleTransform h)> niveaux = [];
    readonly Dictionary<string, List<(double, double)>?> entendus = []; readonly Dictionary<string, List<(double, double)>> regardes = [];
    static readonly (string k, string n)[] Onglets = [("effets", "Effets"), ("plans", "Vidéos"), ("texte", "Texte"), ("musique", "Son"), ("couleurs", "Couleurs")], Styles = [("impact", "Impact"), ("doux", "Doux"), ("machine", "Machine"), ("secoue", "Secoué")], Couleurs = [("aucun", "Normal"), ("cinema", "Cinéma"), ("chaud", "Chaud"), ("froid", "Froid"), ("nb", "Noir et blanc"), ("retro", "Rétro")],
        Musiques = [("aucune", "Aucune"), ("energie", "Énergie"), ("calme", "Calme"), ("suspense", "Suspense"), ("perso", "Mon fichier")], Formats = [("16:9", "Horizontal"), ("9:16", "Vertical"), ("1:1", "Carré")], Teintes = [("#ffffff", "Blanc"), ("#ffd27a", "Jaune"), ("#ff6f4e", "Corail"), ("#8fd8e8", "Bleu"), ("#7be0a8", "Vert")]; static readonly (string k, string n, int v)[] Voies = [("V1", "Vidéo", 0), ("V2", "V2", 1), ("V3", "V3", 2), ("A1", "Son 1", 3), ("A2", "Son 2", 4), ("M", "Musique", 6), ("FX", "Effets", 5), ("G", "Général", 7)];

    void ConstruirePanneau()
    {
        parBoutons = Ui.Btn("Avec les boutons", () => { phraseOuverte = false; Panneau(); }, "Moitie", true); parPhrase = Ui.Btn("Avec une phrase", () => { phraseOuverte = true; if (!Trois) e.Sel = null; Tout(); }, "Moitie", false); parBoutons.Margin = new(0, 0, 4, 0); modes.ColumnDefinitions.Add(new()); modes.ColumnDefinitions.Add(new()); Grid.SetColumn(parPhrase, 1); modes.Children.Add(parBoutons); modes.Children.Add(parPhrase);
        var cadre = new Border { Child = modes, Background = Ui.C("up"), CornerRadius = new(14), Padding = new(4), Margin = new(12, 10, 12, 0) }; foreach (UIElement x in new UIElement[] { cadre, onglets }) { DockPanel.SetDock(x, Dock.Top); panneau.Children.Add(x); } panneau.Children.Add(corps);
    }
    internal void Onglet(string k) { onglet = k; phraseOuverte = false; e.Sel = null; corps.ScrollToTop(); Tout(); }
    void Panneau()
    {
        ((ToggleButton)parBoutons).IsChecked = !phraseOuverte; ((ToggleButton)parPhrase).IsChecked = phraseOuverte; bool trois = Trois; var o = phraseOuverte && !trois ? null : e.Choisi; onglets.Visibility = phraseOuverte || o != null && !trois ? Visibility.Collapsed : Visibility.Visible; niveaux.Clear();
        onglets.Children.Clear(); var g = new UniformiseLarge(); foreach (var (k, n) in Onglets) { var b = Ui.Btn(pro && k == "plans" ? "Médias" : n, () => { onglet = k; corps.ScrollToTop(); Panneau(); }, "Onglet", onglet == k); if (pro) { b.Padding = new(5, 6, 5, 6); b.FontSize = 15; } g.Children.Add(b); } onglets.Children.Add(g);
        IEnumerable<UIElement>? reglages = o switch { null => null, Fx f => Effet(f), Titre t => Texte(t), Plan { T: null } c => Clip(c), Plan p when e.Sel!.Value.k == "aud" => Son(p), Plan p => Incruste(p), _ => null }; IEnumerable<UIElement> l = phraseOuverte ? Phrase() : !trois && reglages != null ? reglages : onglet switch { "effets" => Effets(), "plans" => Videos(), "texte" => Textes(), "musique" => Sons(), _ => Ambiances() };
        StackPanel Pile(IEnumerable<UIElement> x) { var p = Ui.Pile(x); p.Margin = new(12); return p; } corps.Content = Pile(l); inspecteur.Visibility = trois ? Visibility.Visible : Visibility.Collapsed; inspecteur.Content = trois ? Pile(reglages ?? Reglages()) : null;
    }
    /// Partage la place restante entre les onglets, comme flex:1 0 auto.
    sealed class UniformiseLarge : Panel
    {
        protected override Size MeasureOverride(Size s) { double h = 0, l = 0; foreach (UIElement x in InternalChildren) { x.Measure(new(double.PositiveInfinity, s.Height)); h = Math.Max(h, x.DesiredSize.Height); l += x.DesiredSize.Width; } return new(double.IsInfinity(s.Width) ? l : s.Width, h); }
        protected override Size ArrangeOverride(Size s) { double tot = 0; foreach (UIElement x in InternalChildren) tot += x.DesiredSize.Width; double p = Math.Max(0, (s.Width - tot - 2 * (InternalChildren.Count - 1)) / InternalChildren.Count), g = 0; foreach (UIElement x in InternalChildren) { double w = x.DesiredSize.Width + p; x.Arrange(new(g, 0, w, s.Height)); g += w + 2; } return s; }
    }

    /* ---------- briques ---------- */
    ButtonBase Act(string n, Action f, bool? on = null, string style = "Bouton") => Ui.Btn(n, () => Agir(f), style, on);
    /// Un réglage avec son curseur. Tout le geste s'annule d'un coup. vif : utile pendant la lecture, donc on ne l'arrête pas.
    UIElement Regle(string nom, Func<double> lire, Action<double> ecrire, double a, double b, double pas, string unite = "", Action? apres = null, bool vif = false)
    {
        var v = new TextBlock { Text = Edition.Fr(lire()) + unite, FontSize = 14, FontWeight = FontWeights.Medium, HorizontalAlignment = HorizontalAlignment.Right }; var c = Ui.Nom(new Curseur(a, b, pas, lire()), nom); c.Debut = () => { if (!vif) apercu.Pause(); e.Garder(); };
        c.ValueChanged += (_, x) => { ecrire(x.NewValue); v.Text = Edition.Fr(lire()) + unite; apres?.Invoke(); if (e.T > e.Duree) e.T = Math.Max(0, e.Duree - .01); Bande(); if (!apercu.Joue) apercu.Placer(); Outils(); };
        var t = new Grid(); t.Children.Add(new TextBlock { Text = nom, FontSize = 14, Foreground = Ui.C("dim") }); t.Children.Add(v); return Ui.Pile(t, c, new Border { Height = 8 });
    }
    Expander Boite(string n, params UIElement[] l) { var x = new Expander { Header = n, IsExpanded = ouverts.Contains(n), Content = Ui.Pile(l) }; x.Expanded += (_, _) => ouverts.Add(n); x.Collapsed += (_, _) => ouverts.Remove(n); return x; }
    UIElement Entete(string n, bool copier = true)
    {
        var d = new DockPanel { Margin = new(0, 0, 0, 8) }; var b = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(8, 0, 0, 0) }; void Aj(ButtonBase x) { if (b.Children.Count > 0) x.Margin = new(8, 0, 0, 0); b.Children.Add(x); } if (copier) Aj(Ui.Btn("Copier", () => Faire(e.CopierApres))); Aj(Ui.Btn("Supprimer", () => Faire(e.Supprimer))); Aj(Ui.Btn("OK", () => { e.Sel = null; Tout(); }, "Fort"));
        bool serre = Trois && copier; DockPanel.SetDock(b, serre ? Dock.Bottom : Dock.Right); if (serre) b.Margin = new(0, 8, 0, 0); d.Children.Add(b); var t = Ui.H(n, 17, false); t.Margin = new(0); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = n; d.Children.Add(t); return d;
    }
    UIElement Moment(object o, Action? apres, double max) => Regle("Moment", () => e.Debut(o), v => Edition.Placer(o, v), 0, max, .05, " s", apres);
    void Vers(double t) => e.T = Math.Max(0, Math.Min(e.Duree - .01, t));
    UIElement Vitesses(Plan o) => Ui.Bts(new[] { .25, .4, 1, 2, 4 }.Select(v => Act(v == 1 ? "Normale" : "×" + v.ToString(System.Globalization.CultureInfo.InvariantCulture).Replace('.', ','), () => o.Speed = v, o.Speed == v)));
    ButtonBase CouperIci(string quoi) => Act("Couper ici", () => { if (!e.CouperIci()) Dire($"Place le curseur au milieu {quoi}"); });
    IEnumerable<UIElement> Bornes(Plan o) => e.P.Src[o.Src] is { Genre: "image" } ? [Regle("Durée", () => o.Out, v => o.Out = Math.Max(v, o.In + .1), .1, 60, .1, " s")] : [Regle("Commence à", () => o.In, v => o.In = Math.Min(v, o.Out - .1), 0, e.P.Src[o.Src].Duree, .05, " s"), Regle("Finit à", () => o.Out, v => o.Out = Math.Max(v, o.In + .1), .1, e.P.Src[o.Src].Duree, .05, " s")];
    UIElement Fondus(Plan o) => Boite("Fondus", Regle("À l'entrée", () => o.Fi, v => o.Fi = v, 0, 3, .1, " s"), Regle("À la sortie", () => o.Fo, v => o.Fo = v, 0, 3, .1, " s"));
    UIElement Teinte(Plan o) => Boite("Couleurs et flou", Regle("Lumière", () => o.Lu, v => o.Lu = v, .2, 2, .05, vif: true), Regle("Contraste", () => o.Co, v => o.Co = v, .2, 2, .05, vif: true), Regle("Saturation", () => o.Sa, v => o.Sa = v, 0, 2.5, .05, vif: true), Regle("Flou", () => o.Fl, v => o.Fl = v, 0, 30, 1, vif: true), Ui.Bts(Act("Remettre à zéro", () => { o.Lu = o.Co = o.Sa = 1; o.Fl = 0; })));
    UIElement Mouvements(Posable o)
    {
        double L = Edition.Long(o), fin = Math.Min(.6, L / 2); Cle Ici() => o.Tr(e.Local(o)); static Cle K(Cle m, double p, Action<Cle>? f = null) { var k = Edition.Image(m, p); f?.Invoke(k); return k; } ButtonBase Pre(string n, Func<Cle, List<Cle>> f) => Act(n, () => { o.Kf = f(Edition.Image(o.Tr(0), 0)); e.T = Math.Min(e.Debut(o) + .01, e.Duree); });
        var cles = new List<ButtonBase> { Act("Poser une image clé", () => { double p = e.Local(o); var m = Edition.Image(o.Tr(p), p); o.Kf = [.. o.Kf.Where(k => Math.Abs(k.P - p) >= .05).Append(m).OrderBy(k => k.P)]; }) }; if (o.Kf.Count > 0) cles.Add(Act("Enlever l'animation", () => { var m = Ici(); (o.X, o.Y, o.Z, o.R, o.Op) = (m.X, m.Y, m.Z, m.R, m.O); o.Kf = []; }));
        return Boite("Position et mouvement", Regle("Horizontal", () => Ici().X, v => e.Bouger(o, x: v), -.5, 1.5, .01), Regle("Vertical", () => Ici().Y, v => e.Bouger(o, y: v), -.5, 1.5, .01), Regle("Échelle", () => Ici().Z, v => e.Bouger(o, z: v), .05, 4, .05), Regle("Rotation", () => Ici().R, v => e.Bouger(o, r: v), -360, 360, 1, "°"), Regle("Opacité", () => Ici().O, v => e.Bouger(o, op: v), 0, 1, .05),
            Ui.P(o.Kf.Count > 0 ? $"{o.Kf.Count} images clés. Déplace le curseur, change un réglage : le mouvement se fait entre les deux." : "Pour animer, choisis un mouvement ou pose une image clé."), Ui.Bts(cles),
            Ui.Bts(Pre("Zoom lent", m => [K(m, 0), K(m, L, k => k.Z *= 1.3)]), Pre("Arrive de gauche", m => [K(m, 0, k => k.X = -.4), K(m, fin)]), Pre("Arrive du bas", m => [K(m, 0, k => k.Y = 1.4), K(m, fin)]), Pre("Apparaît", m => [K(m, 0, k => { k.Z *= .2; k.O = 0; }), K(m, fin)]), Pre("Tourne", m => [K(m, 0, k => k.R = 0), K(m, L, k => k.R = 360)]), Pre("Traverse", m => [K(m, 0, k => k.X = -.4), K(m, L, k => k.X = 1.4)])));
    }
    UIElement Pastilles(string coul, Action<string> f, bool blancFin = false) => Ui.Bts((blancFin ? Teintes.OrderBy(t => t.k == "#ffffff") : Teintes.AsEnumerable()).Select(t => { var b = Ui.Btn("", () => Agir(() => f(t.k)), "Pastille", coul == t.k, t.n); b.Background = Ui.Hex(t.k); b.ToolTip = t.n; return b; }));
    ButtonBase Tuile(string cle, string nom, Func<SkiaSharp.SKImage> dessin, Action f, bool? on = null)
    {
        var im = new System.Windows.Shapes.Rectangle { RadiusX = 11, RadiusY = 11 }; void Montrer(BitmapSource b) => im.Fill = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; if (Vignettes.Donner(cle, dessin, Dispatcher, Montrer) is { } p) Montrer(p); var cadre = new Seize { Child = im, Margin = new(0, 0, 0, 0) };
        return Ui.Btn(Ui.Pile(cadre, new TextBlock { Text = nom, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new(4, 6, 4, 8) }), f, "Tuile", on, nom);
    }
    sealed class Seize : Decorator { protected override Size MeasureOverride(Size s) { double w = double.IsInfinity(s.Width) ? 104 : s.Width; var d = new Size(w, w * 10 / 16); Child.Measure(d); return d; } protected override Size ArrangeOverride(Size s) { Child.Arrange(new(0, 0, s.Width, s.Width * 10 / 16)); return s; } }
    BitmapSource? Affiche(string k) => e.P.Src[k] is var s ? Vignettes.Donner($"{s.Genre}|{s.Chemin}", () => Vignettes.Affiche(s), Dispatcher, _ => { Bande(); if (onglet == "plans" && (Trois || e.Choisi == null) && !phraseOuverte) Panneau(); }) : null;

    /* ---------- élément choisi ---------- */
    IEnumerable<UIElement> Effet(Fx o)
    {
        var m = Catalogue.Fx[o.Type]; double D = e.Duree; yield return Entete(m.Nom); if (m.Place) yield return Ui.P("Touche l'image pour choisir l'endroit."); yield return Moment(o, () => Vers(o.T + m.Vignette), Math.Max(.1, D - .1));
        yield return Regle("Durée", () => o.D, v => o.D = v, .1, Math.Max(1, Math.Min(20, D)), .1, " s"); yield return Regle("Force", () => o.Power, v => o.Power = v, .2, 2, .1); yield return Ui.Bts(Ui.Btn("Garder dans mes effets", () => { try { var m = Bibliotheques.Garder(e.S, o); Panneau(); Dire(m); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Dire(x.Message); } }));
    }
    IEnumerable<UIElement> Texte(Titre o)
    {
        double D = e.Duree; if (o.Mots != null) { yield return Entete("Sous-titre"); var mots = Ligne(o); mots.Margin = new(0, 0, 0, 12); yield return mots; yield return Ui.Bts(Ui.Btn("Couper ce passage de la vidéo", () => CouperMots(o)), Ui.Btn("Tous les sous-titres", () => Onglet("texte"))); yield return Moment(o, () => Vers(o.T + .1), Math.Max(.1, D - .1)); yield return Regle("Durée", () => o.D, v => o.D = v, .2, 20, .05, " s"); yield return Ui.P("Touche l'image pour monter ou descendre tous les sous-titres."); yield break; }
        yield return Entete("Texte"); bool on = false; var i = Ui.Nom(new TextBox { Text = o.Text, MaxLength = 140, Name = "txt" }, "Texte"); i.TextChanged += (_, _) => { if (!on) { e.Garder(); on = true; } o.Text = i.Text == "" ? " " : i.Text; Bande(); apercu.Placer(); Outils(); }; yield return i;
        yield return Ui.Bts(Styles.Select(s => Act(s.n, () => o.Style = s.k, o.Style == s.k))); yield return Pastilles(o.Color, c => o.Color = c); yield return Ui.P("Touche l'image pour déplacer le texte."); yield return Moment(o, () => Vers(o.T + .5), Math.Max(.1, D - .1)); yield return Regle("Durée", () => o.D, v => o.D = v, .3, Math.Max(1, D), .1, " s"); yield return Regle("Taille", () => o.Size, v => o.Size = v, .4, 2, .1); yield return Mouvements(o);
    }
    IEnumerable<UIElement> Son(Plan o)
    {
        yield return Entete(e.P.Src[o.Src].Nom ?? "Son"); yield return Ui.Bts(CouperIci("de l'extrait"), Act("Piste 2", () => o.N = o.N == 2 ? 1 : 2, o.N == 2)); yield return Regle("Volume", () => o.Vol, v => o.Vol = v, 0, 1.5, .05, vif: true); yield return Moment(o, null, Math.Max(1, e.Duree)); foreach (var x in Bornes(o)) yield return x; yield return Fondus(o);
    }
    IEnumerable<UIElement> Incruste(Plan o)
    {
        var s = e.P.Src[o.Src]; yield return Entete(s.Nom ?? "Vidéo"); yield return Ui.P("Glisse sur l'image pour la déplacer."); yield return Ui.Bts(CouperIci("de l'extrait"), Act("Au-dessus", () => o.N = o.N == 2 ? 1 : 2, o.N == 2), Act("Pivoter", () => o.Rot = (o.Rot + 1) % 4), Act("Miroir", () => o.Flip = !o.Flip, o.Flip));
        yield return Ui.Bts(new[] { ("Rectangle", ""), ("Arrondi", "arrondi"), ("Rond", "rond") }.Select(f => Act(f.Item1, () => o.Shape = f.Item2, o.Shape == f.Item2))); yield return Ui.Bts(Act("Fond noir transparent", () => o.Bm = o.Bm == "ecran" ? "" : "ecran", o.Bm == "ecran"), Act("Fond blanc transparent", () => o.Bm = o.Bm == "produit" ? "" : "produit", o.Bm == "produit"), Act("Plein écran", () => { o.X = o.Y = .5; o.Z = 1.01; o.Kf = []; }));
        yield return Moment(o, null, Math.Max(1, e.Duree)); foreach (var x in Bornes(o)) yield return x; if (s.Genre == "video") yield return Regle("Son", () => o.Vol, v => o.Vol = v, 0, 1.5, .05, vif: true); if (s.Genre != "image") yield return Vitesses(o); yield return Mouvements(o); yield return Teinte(o); yield return Fondus(o);
    }
    IEnumerable<UIElement> Clip(Plan o)
    {
        int i = e.S.Clips.IndexOf(o); var s = e.P.Src[o.Src]; double max = s.Duree; void Va(bool fin) => e.T = e.Debut(o) + (fin ? o.Duree - .03 : 0);
        yield return Entete($"Plan {i + 1}", false); yield return Ui.Bts(CouperIci("du plan"), Ui.Btn("Dupliquer", () => Faire(e.Dupliquer)), Ui.Btn("← Avant", () => Faire(() => e.Echanger(o, -1))).Si(i > 0), Act("Pivoter", () => o.Rot = (o.Rot + 1) % 4), Act("Miroir", () => o.Flip = !o.Flip, o.Flip), Ui.Btn("Après →", () => Faire(() => e.Echanger(o, 1))).Si(i < e.S.Clips.Count - 1)); yield return Vitesses(o);
        if (s.Genre != "image") yield return Regle("Commence à", () => o.In, v => o.In = Math.Min(v, o.Out - .1), 0, max, .05, " s", () => Va(false)); yield return Regle(s.Genre == "image" ? "Durée" : "Finit à", () => o.Out, v => o.Out = Math.Max(v, o.In + .1), .1, max, .05, " s", () => Va(true)); if (s.Genre == "video") yield return Regle("Son de la vidéo", () => o.Vol, v => o.Vol = v, 0, 1, .1, vif: true);
        if (s.Genre != "demo") { var b = new List<UIElement> { Act(o.Fit == "entier" ? "Remplir l'écran" : "Voir l'image entière", () => o.Fit = o.Fit == "entier" ? "" : "entier") }; if (s.Genre == "video") b.Add(Ui.Btn("Détacher le son", async () => await Detacher(o))); yield return Ui.Bts(b); } yield return Mouvements(o); yield return Teinte(o); yield return Fondus(o);
    }
    async Task Detacher(Plan o)
    {
        if (o.Speed != 1) { Dire("Remets la vitesse normale pour détacher le son"); return; } if (occupe) return; occupe = true; Dire("Je récupère le son…"); var v = e.P.Src[o.Src];
        try { var s = await Task.Run(() => Medias.Examiner(v.Chemin!, "", true)); if (s == null) { Dire("Cette vidéo n'a pas de son lisible"); return; } var k = e.P.Src.FirstOrDefault(x => x.Value is { Genre: "audio", SonSeul: true } a && a.Chemin == v.Chemin).Key ?? e.NouvelleSource(s with { Nom = "Son de " + v.Nom }); Faire(() => e.Detacher(o, k)); Dire("Son détaché"); } finally { occupe = false; }
    }

    /* ---------- onglets ---------- */
    IEnumerable<UIElement> Effets()
    {
        var c = Ui.Nom(new TextBox { Text = cherche, Tag = "Chercher un effet" }, "Chercher un effet"); var suite = new StackPanel(); c.TextChanged += (_, _) => { cherche = c.Text; Remplir(); }; yield return c; yield return Ui.Bts(Ui.Btn("Ajouter une bibliothèque", () => { ajouteLib = !ajouteLib; Panneau(); }, appuye: ajouteLib)); if (ajouteLib) yield return BoiteLib(); yield return suite; Remplir();
        void Remplir()
        {
            suite.Children.Clear(); var q = Edition.Plat(cherche.Trim()); IEnumerable<string> Bons(IEnumerable<string> ks) => ks.Where(k => q == "" || Edition.Plat(Catalogue.Fx[k].Nom).Contains(q, StringComparison.Ordinal)); var base0 = Bons(Catalogue.Origine).ToList(); if (base0.Count > 0) { suite.Children.Add(Ui.H("Essentiels", haut: false)); suite.Children.Add(Ui.Grille(104, base0.Select(Un))); }
            foreach (var l in Catalogue.Libs) { var ks = Bons(l.Cles).ToList(); if (ks.Count == 0) continue; suite.Children.Add(TitreLib(l)); var d = string.Join(". ", new[] { l.Auteur != "" ? $"Par {l.Auteur}" : "", l.Licence }.Where(x => x != "")); if (d != "") suite.Children.Add(Ui.P(d)); suite.Children.Add(Ui.Grille(104, ks.Select(Un))); } if (suite.Children.Count == 0) suite.Children.Add(Ui.P("Aucun effet trouvé."));
        }
        ButtonBase Un(string k)
        {
            var m = Catalogue.Fx[k]; return Tuile(k, m.Nom, () => Vignettes.Modele(new() { Fx = [new() { Type = k, D = m.Duree, Seed = 77, Power = k == "zoom" ? 1.2 : 1, X = m.Lib != null ? .5 : k == "zoom" ? .48 : .62, Y = m.Lib != null ? .5 : k == "eclair" ? .8 : .6 }] }, m.Vignette), () =>
            {
                if (e.Duree <= 0) { Dire("Ajoute d'abord une vidéo"); return; } apercu.Pause(); e.Garder(); double t = Math.Clamp(e.T, 0, Math.Max(0, e.Duree - .1)); e.Appliquer([System.Text.Json.JsonSerializer.SerializeToElement(new { op = "fx", type = k, t })]); corps.ScrollToTop(); e.Choisir("fx", e.S.Fx[^1]); e.T = t; Tout(); apercu.Lire();
            });
        }
    }
    IEnumerable<UIElement> Videos()
    {
        yield return Ui.Bts(Ui.Btn("Ajouter des fichiers", async () => await Ajouter(Demander(Medias.Filtre, true)), "Fort"), Ui.Btn("Montage automatique", async () => { Dire("Je regarde tes vidéos…"); await Monter(""); Dire(note); }).Si(travail == ""), Ui.Btn("Couper les silences", async () => await CouperSilences()).Si(travail == ""), CouperIci("du plan"),
            Act("Tout effacer", () => { var S = e.S; S.Clips.Clear(); S.Fx.Clear(); S.Texts.Clear(); S.Over.Clear(); S.Aud.Clear(); S.Trk.Clear(); S.Music = "aucune"; S.Look = "aucun"; e.T = 0; }));
        var g = Ui.Grille(134, e.P.Src.Where(x => x.Key != "demo" || e.S.Clips.Concat(e.S.Over).Any(c => c.Src == "demo")).Select(x => Media(x.Key, x.Value))); g.Margin = new(0, 0, 0, 12); yield return g;
        yield return Ui.P(pro ? "Glisse un média sur une piste, ou touche V1 ou V2." : "« Par-dessus » pose une image dans l'image. Touche un élément de la bande pour le régler. Tes fichiers restent sur ton appareil."); yield return Ui.Bts(Ui.Btn("Enregistrer le projet", EnregistrerProjet), Ui.Btn("Ouvrir un projet", async () => { if (Demander("Projet Zapcut|*.zapcut", false) is [var f]) await OuvrirProjet(f, false); }));
        yield return Format(); yield return Ui.P("Transition entre tous les plans"); yield return Ui.Bts(new[] { ("Aucune", ""), ("Fondu", "fondu"), ("Flash", "flash"), ("Glitch", "glitch"), ("Zoom", "zoom") }.Select(t => Ui.Btn(t.Item1, () => { if (e.S.Clips.Count < 2) Dire("Il faut au moins deux plans"); else Agir(() => e.Transitions(t.Item2)); })));
        yield return Ui.P("Qualité de l'export"); yield return Qualite();
    }
    UIElement Format() => Ui.Bts(Formats.Select(r => Act(r.n, () => e.S.Ratio = r.k, e.S.Ratio == r.k))); UIElement Qualite() => Ui.Bts(Act("720p, rapide", () => e.S.Hd = false, !e.S.Hd), Act("1080p", () => e.S.Hd = true, e.S.Hd));
    UIElement Media(string k, Source s)
    {
        var im = new Border { Height = 66, CornerRadius = new(12, 12, 0, 0), Background = Affiche(k) is { } a ? new ImageBrush(a) { Stretch = Stretch.UniformToFill } : Ui.C("noir") }; ButtonBase Petit(string n, Action f) { var b = Act(n, f); b.MinHeight = 36; b.Padding = new(4); b.FontSize = 13; b.Background = Ui.C("hi"); Ui.Nom(b, $"{n} : {s.Nom}"); return b; }
        var l = s.Genre == "audio" ? new[] { Petit("Ajouter", () => e.Poser(k, "A1", e.T)) } : [Petit(pro ? "V1" : "À la suite", () => e.Poser(k, "V1", pro ? e.T : 1e9)), Petit(pro ? "V2" : "Par-dessus", () => e.Poser(k, "V2", e.T))]; var g = new Grid { Margin = new(6) }; for (int i = 0; i < l.Length; i++) { g.ColumnDefinitions.Add(new()); Grid.SetColumn(l[i], i); if (i > 0) l[i].Margin = new(4, 0, 0, 0); g.Children.Add(l[i]); }
        var carte = new Border { Background = Ui.C("up"), CornerRadius = new(12), Child = Ui.Pile(im, new TextBlock { Text = s.Nom, ToolTip = s.Nom, FontSize = 13, Margin = new(8, 6, 8, 0), TextTrimming = TextTrimming.CharacterEllipsis }, g) };
        if (pro) { Point? pris = null; carte.Cursor = System.Windows.Input.Cursors.Hand; carte.MouseLeftButtonDown += (_, a) => pris = a.GetPosition(carte); carte.MouseLeftButtonUp += (_, _) => pris = null; carte.MouseMove += (_, a) => { if (pris is not { } p || a.LeftButton != System.Windows.Input.MouseButtonState.Pressed || (a.GetPosition(carte) - p).Length < 5) return; pris = null; DragDrop.DoDragDrop(carte, new DataObject("zapcut", k), DragDropEffects.Copy); }; } return carte;
    }
    IEnumerable<UIElement> Textes()
    {
        foreach (var x in BoiteSous()) yield return x; yield return Ui.H("Ajouter un texte"); yield return Ui.P("Choisis un style, puis tape ton texte.");
        yield return Ui.Grille(104, Styles.Select(s => Tuile("t" + s.k, s.n, () => Vignettes.Modele(new() { Texts = [new() { Text = "Salut", D = 9, Style = s.k, Size = 2.6, Color = "#ffd27a" }] }, 1, true), () =>
        { if (e.Duree <= 0) return; Agir(() => { e.Appliquer([System.Text.Json.JsonSerializer.SerializeToElement(new { op = "text", text = "Ton texte", t = e.T, style = s.k })]); e.Choisir("text", e.S.Texts[^1]); e.T = Math.Min(e.Duree - .01, e.T + .5); }); Dispatcher.BeginInvoke(() => { if (((StackPanel)(Trois ? inspecteur : corps).Content).Children.OfType<TextBox>().FirstOrDefault() is { } x) { x.Focus(); x.SelectAll(); } }, System.Windows.Threading.DispatcherPriority.Input); })));
    }
    IEnumerable<UIElement> Sons()
    {
        yield return Ui.H("Table de mixage", 18.7); var g = new UniformGrid { Rows = 1, Columns = 8, Margin = new(-1.5, 4, -1.5, 18) }; foreach (var v in Voies) g.Children.Add(Tranche(v.k, v.n, v.v)); yield return g;
        yield return Ui.Bts(Act("Baisser la musique quand on parle", () => e.S.Duck = !e.S.Duck, e.S.Duck), Act("Remettre à zéro", () => { e.S.Mix.Clear(); e.S.Mvol = .6; foreach (var v in Voies) e.S.Trk.Remove(v.k + "m"); }));
        yield return Ui.H("Musique"); yield return Ui.Bts(Musiques.Select(m => Ui.Btn(m.n, async () => await Musique(m.k), appuye: e.S.Music == m.k)));
    }
    async Task Musique(string k)
    {
        if (k == "perso" && e.P.Perso == null) { if (Demander(Medias.FiltreSon, false) is not [var f]) return; if (await Task.Run(() => Medias.Examiner(f, "", true)) == null) { Dire("Ce fichier audio ne peut pas être lu"); return; } e.P.Perso = f; }
        Agir(() => e.S.Music = k); if (k != "aucune") apercu.Lire();
    }
    UIElement Tranche(string k, string nom, int voie)
    {
        double Vol() => k == "M" ? e.S.Mvol : e.S.Mix.GetValueOrDefault(k, 1); static string Pc(double v) => $"{Math.Floor(v * 100 + .5)} %"; var pc = new TextBlock { Text = Pc(Vol()), FontSize = 12, Foreground = Ui.C("dim"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 6, 0, 6) }; void Mettre(double v) { if (k == "M") e.S.Mvol = v; else e.S.Mix[k] = v; pc.Text = Pc(v); apercu.Regler(); Outils(); }
        var c = Ui.Nom(new Curseur(0, 1.5, .01, Vol()) { Orientation = Orientation.Vertical }, $"Volume {nom}"); c.Debut = e.Garder; c.ValueChanged += (_, a) => Mettre(a.NewValue); c.MouseDoubleClick += (_, _) => { e.Garder(); c.Value = 1; };
        var h = new ScaleTransform(1, 0, 0, 138); var plein = new Border { Background = new LinearGradientBrush([new((Color)ColorConverter.ConvertFromString("#7fcfb4"), .6), new((Color)ColorConverter.ConvertFromString("#ffd27a"), .85), new((Color)ColorConverter.ConvertFromString("#ff6f4e"), 1)], new(0, 1), new(0, 0)), CornerRadius = new(4), RenderTransform = h }; var vu = new Border { Width = 7, CornerRadius = new(4), Background = Ui.C("noir"), Child = plein, ClipToBounds = true }; niveaux.Add((voie, vu, h));
        var f = new StackPanel { Orientation = Orientation.Horizontal, Height = 138, HorizontalAlignment = HorizontalAlignment.Center }; f.Children.Add(vu); f.Children.Add(c); UIElement bas = k == "G" ? new Border { Height = 32 } : Ui.Btn("M", () => { e.Garder(); e.S.Trk[k + "m"] = e.S.Piste(k + "m") ? 0 : 1; apercu.Regler(); if (pro) Bande(); Panneau(); Outils(); }, "Muet", e.S.Piste(k + "m"), $"Muet {nom}");
        return new Border { Background = Ui.C(k == "G" ? "hi" : "up"), CornerRadius = new(10), Padding = new(0, 8, 0, 8), Margin = new(1.5, 0, 1.5, 0), Child = Ui.Pile(new TextBlock { Text = nom, FontSize = 11.5, FontWeight = FontWeights.Medium, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 0, 0, 6) }, f, pc, bas) };
    }
    void Niveaux() { foreach (var (v, b, h) in niveaux) { double n = apercu.Joue ? apercu.Niveau(v) : 0; h.ScaleY = Math.Max(n > 0 ? Math.Clamp(1 + Math.Log10(n) / 2.4, 0, 1) : 0, apercu.Joue ? h.ScaleY - .04 : 0); /* le son arrive par paquets : la barre redescend en douceur */ b.Background = Ui.C(n > .98 ? "hot" : "noir"); } }
    IEnumerable<UIElement> Ambiances() => [Ui.Grille(104, Couleurs.Select(l => Tuile("l" + l.k, l.n, () => Vignettes.Modele(new() { Look = l.k }, 0), () => Agir(() => e.S.Look = l.k), e.S.Look == l.k)))];

    /* ---------- phrases ---------- */
    IEnumerable<UIElement> Phrase()
    {
        var t = Ui.Nom(new TextBox { Text = phrase, Tag = "Ralenti et zoom à 2 s, puis grosse explosion à 4 s", TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, MinHeight = 69, MaxHeight = 160, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, "Ta demande"); t.TextChanged += (_, _) => phrase = t.Text; yield return t; yield return new Border { Height = 6 };
        foreach (var x in ChoixIA()) yield return x;
        yield return Ui.Bts(new[] { "Fais un montage complet de 15 s, nerveux, avec des cuts", "Coupe les silences", "Gros éclair et secousse à 6 s", "Écris « LÉGENDAIRE » au début", "Style cinéma, musique suspense" }.Select(x => Ui.Btn(x, () => { phrase = x; Panneau(); }).Si(travail == "")));
    }
    /// Fait ce que dit la phrase, avec ou sans IA, ou un montage complet si elle est vide. Tout s'annule d'un coup.
    internal async Task Monter(string texte, bool ia = false)
    {
        var q = texte.Trim(); var f = Edition.Plat(q); if (travail != "") return; if (e.S.Clips.Count == 0) { Dire("Ajoute d'abord une vidéo"); return; } if (ia && q == "") { note = "Écris ce que tu veux."; Panneau(); return; } marque = null; if (System.Text.RegularExpressions.Regex.IsMatch(f, "(coupe|enlev|supprim|retir).*(silence|blancs)")) { await CouperSilences(); note = message.Text; Panneau(); return; }
        if (System.Text.RegularExpressions.Regex.IsMatch(f, "sous.?titr") && !f.Contains("montage")) { note = ""; Onglet("texte"); await CreerSousTitres(); return; } if (ia) { await Travailler(s => DemanderIA(q, s)); return; } if (!Edition.Complet(q)) { note = ""; apercu.Pause(); Finir(e.SansIA(q, regardes)); Tout(); return; }
        await Travailler(async s => { var p = e.P; try { foreach (var k in e.Utilises) await Regarder(k, s); } catch (IOException) { throw new IOException("Une vidéo n'a pas pu être lue."); } if (e.P == p) Finir(e.SansIA(q, Vus())); }); void Finir(List<System.Text.Json.JsonElement> l) { var avant = e.Repere; note = e.Finir(l); if (e.Repere != avant) marque = e.Repere; }
    }
    string Cle(string k) => e.P.Src[k] is var s ? $"{s.Genre}|{s.Chemin}" : ""; async Task Regarder(string k, CancellationToken stop) { var s = e.P.Src[k]; var c = Cle(k); if (!regardes.ContainsKey(c)) (regardes[c], planches[c]) = await Task.Run(() => Zapcut.Ecoute.Regarder(s, stop)); }
    async Task Entendre(string k) { var s = e.P.Src[k]; var c = Cle(k); if (!entendus.ContainsKey(c)) entendus[c] = await Task.Run(() => Zapcut.Ecoute.Voix(s.Chemin!)); }
    internal async Task CouperSilences()
    {
        if (travail != "") return; var ks = e.Utilises.Where(k => e.P.Src[k].Genre == "video").ToList(); if (ks.Count == 0) { Dire("Ajoute d'abord une vidéo où on parle"); return; } apercu.Pause(); travail = "J'écoute la vidéo…"; Dire(travail); Panneau(); var p = e.P;
        try { foreach (var k in ks) { await Entendre(k); if (e.P != p) return; } apercu.Pause(); Dire(e.Silences(ks.ToDictionary(k => k, k => entendus[Cle(k)]))); zoom = 0; } finally { travail = ""; Tout(); }
    }
}
