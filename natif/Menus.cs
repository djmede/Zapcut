using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
namespace Zapcut;

/// Les menus : le clic droit sur la timeline, et la barre de menus. Les deux modes ont exactement les mêmes.
sealed partial class Fenetre
{
    /* Les dessins des boutons, dans un carré de 24. */
    internal const string DCiseaux = "M6,9 a3,3 0 1 0 0,-6 a3,3 0 1 0 0,6 M6,21 a3,3 0 1 0 0,-6 a3,3 0 1 0 0,6 M20,4 L8.1,15.9 M14.5,14.5 L20,20 M8.1,8.1 L12,12", DAvant = "M10,3 V21 M10,7 H20 V17 H10 M6,7 H4 V17 H6", DApres = "M14,3 V21 M14,7 H4 V17 H14 M18,7 H20 V17 H18", DDouble = "M9,9 H20 V20 H9 Z M5,15 H4 V4 H15 V5", DPoubelle = "M4,7 H20 M9,7 V4 H15 V7 M6,7 L7,20 H17 L18,7 M10,11 V16 M14,11 V16",
        DRefermer = "M2,12 H9 M6,9 L9,12 L6,15 M22,12 H15 M18,9 L15,12 L18,15 M12,4 V20", DGel = "M12,3 V21 M4.2,7.5 L19.8,16.5 M4.2,16.5 L19.8,7.5", DDrapeau = "M6,21 V4 H18 L15,8.5 L18,13 H6", DAimant = "M5,4 H9 V12 A3,3 0 0 0 15,12 V4 H19 V12 A7,7 0 0 1 5,12 Z M5,8 H9 M15,8 H19", DMoins = "M5,12 H19", DPlus = "M12,5 V19 M5,12 H19", DTout = "M4,9 V4 H9 M20,9 V4 H15 M4,15 V20 H9 M20,15 V20 H15", DPrec = "M6,6 V18 M18,6 L10,12 L18,18 Z", DSuiv = "M18,6 V18 M6,6 L14,12 L6,18 Z", DMoinsUne = "M15,6 L9,12 L15,18", DPlusUne = "M9,6 L15,12 L9,18",
        DMaison = "M4,11 L12,4 L20,11 V20 H14 V14 H10 V20 H4 Z", DImport = "M12,16 V4 M7,9 L12,4 L17,9 M4,16 V20 H20 V16", DBaguette = "M5,19 L16,8 M18,3 V7 M16,5 H20 M8,4 V7 M6.5,5.5 H9.5 M19,12 V15 M17.5,13.5 H20.5", DOnde = "M4,11 V13 M8,8 V16 M12,5 V19 M16,9 V15 M20,11 V13", DFilm = "M4,5 H20 V19 H4 Z M8,5 V19 M16,5 V19 M4,12 H8 M16,12 H20", DEclair = "M13,3 L5,13 H11 L10,21 L19,10 H13 Z", DTexte = "M5,8 V5 H19 V8 M12,5 V19 M9,19 H15", DNote = "M9,18 V6 L19,4 V16 M9,18 a2.5,2.5 0 1 1 -5,0 a2.5,2.5 0 1 1 5,0 M19,16 a2.5,2.5 0 1 1 -5,0 a2.5,2.5 0 1 1 5,0", DGoutte = "M12,3 C12,3 6,10 6,14.5 A6,6 0 0 0 18,14.5 C18,10 12,3 12,3 Z", DBulle = "M4,5 H20 V16 H11 L7,20 V16 H4 Z",
        DTourner = "M19,12 A7,7 0 1 1 16.5,6.6 M17,3 V7 H13", DMiroir = "M12,4 V20 M9,8 L3,16 H9 Z M15,8 L21,16 H15 Z", DGauche = "M20,12 H5 M10,7 L5,12 L10,17", DDroite = "M4,12 H19 M14,7 L19,12 L14,17", DCopier = "M8,4 H16 V7 H8 Z M8,5.5 H5 V20 H19 V5.5 H16", DMenu = "M4,7 H20 M4,12 H20 M4,17 H20", DDossier = "M3,6 H10 L12,8 H21 V19 H3 Z", DEtoile = "M12,3 L14.7,8.8 L21,9.6 L16.4,14 L17.6,20.3 L12,17.2 L6.4,20.3 L7.6,14 L3,9.6 L9.3,8.8 Z", DValide = "M5,12 L10,17 L19,7", DMixage = "M6,4 V20 M12,4 V20 M18,4 V20 M4,14 H8 M10,8 H14 M16,16 H20", DReglages = "M4,7 h9 M17,7 h3 M4,17 h3 M11,17 h9 M13,7 a2,2 0 1 0 4,0 a2,2 0 1 0 -4,0 M7,17 a2,2 0 1 0 4,0 a2,2 0 1 0 -4,0";

    internal ContextMenu? MenuOuvert; static MenuItem? Sep => null;
    MenuItem M(string n, Action f, string touche = "", string dessin = "", bool si = true, bool coche = false)
    {
        var m = Ui.Nom(new MenuItem { Header = new TextBlock { Text = n }, InputGestureText = touche, IsEnabled = si, IsChecked = coche }, n); if (dessin != "") m.Icon = Ui.Icone22(Ui.Icone(dessin)); m.Click += (_, _) => { Focus(); f(); }; return m;
    }
    MenuItem Suite(string n, IEnumerable<MenuItem?> l, string dessin = "", bool si = true) { var m = Ui.Nom(new MenuItem { Header = new TextBlock { Text = n }, IsEnabled = si }, n); if (dessin != "") m.Icon = Ui.Icone22(Ui.Icone(dessin)); Remplir(m, l); return m; }
    static void Remplir(ItemsControl m, IEnumerable<MenuItem?> l) { foreach (var x in l) if (x != null) m.Items.Add(x); else if (m.Items.Count > 0 && m.Items[^1] is MenuItem) m.Items.Add(new Separator()); if (m.Items.Count > 0 && m.Items[^1] is Separator) m.Items.RemoveAt(m.Items.Count - 1); }
    /// sous : le bouton sous lequel s'ouvre le menu, sinon il s'ouvre à la souris.
    void OuvrirMenu(IEnumerable<MenuItem?> l, UIElement? sous = null)
    {
        apercu.Pause(); var m = new ContextMenu { FontFamily = Ui.Rubik, PlacementTarget = sous ?? this, Placement = sous != null ? PlacementMode.Bottom : PlacementMode.MousePoint, VerticalOffset = sous != null ? 4 : 0 }; Remplir(m, l); MenuOuvert = m; m.Closed += (_, _) => { if (MenuOuvert == m) MenuOuvert = null; }; m.IsOpen = true;
    }
    /// Agit là où la souris a cliqué : le curseur y va d'abord.
    void En(double t, Action f) { if (Math.Abs(t - e.T) > .0005) Aller(t); f(); }

    /// Tout ce qu'on peut faire à un élément. t : l'instant sous la souris.
    IEnumerable<MenuItem?> MenuElement(string k, object o, double t)
    {
        double s = e.Debut(o), L = Edition.Long(o); bool dedans = t > s + .06 && t < s + L - .06, mots = o is Titre { Mots: not null }; var p = o as Plan; var src = p == null ? null : e.P.Src[p.Src]; int i = k == "clip" ? e.S.Clips.IndexOf(p!) : -1;
        if (mots) yield return M("Couper ce passage de la vidéo", () => CouperMots((Titre)o), "", DCiseaux); else yield return M("Couper en deux ici", () => En(t, Couper), "S", DCiseaux, dedans);
        yield return M("Enlever ce qui est avant", () => En(t, () => Rogner(false)), "Q", DAvant, dedans); yield return M("Enlever ce qui est après", () => En(t, () => Rogner(true)), "W", DApres, dedans); if (k == "clip") yield return M("Arrêt sur image ici", () => En(t, async () => await Geler()), "G", DGel, src!.Genre != "image"); yield return Sep;
        if (p != null)
        {
            if (k != "aud" && src!.Genre != "image") yield return Suite("Vitesse", new[] { .25, .5, 1, 1.5, 2, 4 }.Select(v => M("× " + v.ToString(System.Globalization.CultureInfo.InvariantCulture).Replace('.', ','), () => Agir(() => p.Speed = v), coche: p.Speed == v)), DEclair);
            if (src!.Genre != "image") { yield return M("Couper le son", () => Agir(() => p.Vol = p.Vol == 0 ? 1 : 0), "", HautParleur, coche: p.Vol == 0); yield return Suite("Volume", new[] { .25, .5, 1, 1.5 }.Where(v => k != "clip" || v <= 1).Select(v => M($"{v * 100:F0} %", () => Agir(() => p.Vol = v), coche: p.Vol == v)), DOnde); }
            if (k == "clip" && src.Genre == "video") yield return M("Détacher le son", async () => await Detacher(p), "", DNote);
            if (k != "aud") { yield return M("Pivoter", () => Agir(() => p.Rot = (p.Rot + 1) % 4), "", DTourner); yield return M("Miroir", () => Agir(() => p.Flip = !p.Flip), "", DMiroir, coche: p.Flip); }
            if (k == "clip" && i < e.S.Clips.Count - 1) yield return Suite("Transition avec le suivant", LesTransitions(x => e.Transition(p, x)), DGoutte);
            yield return Suite("Mettre sur la piste", (k == "aud" ? new[] { ("A1", "Son 1"), ("A2", "Son 2") } : [("V1", "V1, la principale"), ("V2", "V2, par-dessus"), ("V3", "V3, tout au-dessus")]).Select(x => M(x.Item2, () => Faire(() => e.Vers(x.Item1)), coche: k == "clip" ? x.Item1 == "V1" : (p.N == 2) == x.Item1 is "V3" or "A2" && x.Item1 != "V1")), DDouble);
            if (k == "clip") { yield return M("Avancer d'une place", () => Faire(() => e.Echanger(p, -1)), "", DGauche, i > 0); yield return M("Reculer d'une place", () => Faire(() => e.Echanger(p, 1)), "", DDroite, i < e.S.Clips.Count - 1); }
            yield return Sep;
        }
        if (o is Fx f) { yield return Suite("Force", new[] { (.5, "Douce"), (1, "Normale"), (1.5, "Forte"), (2, "Maximum") }.Select(x => M(x.Item2, () => Agir(() => f.Power = x.Item1), coche: f.Power == x.Item1)), DEclair); yield return M("Garder dans mes effets", () => GarderEffet(f), "", DEtoile); yield return Sep; }
        if (o is Titre q && !mots) { yield return Suite("Style", Styles.Select(x => M(x.n, () => Agir(() => q.Style = x.k), coche: q.Style == x.k)), DTexte); yield return Suite("Couleur", Teintes.Select(x => M(x.n, () => Agir(() => q.Color = x.k), coche: q.Color == x.k)), DGoutte); yield return Sep; }
        foreach (var x in MenuCopie(t)) yield return x;
    }
    IEnumerable<MenuItem?> MenuLot() => [M($"Supprimer les {e.Lot.Count} éléments", () => Faire(e.Supprimer), "Suppr", DPoubelle), M("Supprimer et refermer les trous", () => Faire(e.Refermer), "Maj Suppr", DRefermer), Sep, M("Ne plus rien choisir", () => { e.Sel = null; Tout(); }, "Échap")];
    IEnumerable<MenuItem> LesTransitions(Action<string> f) => new[] { ("Aucune", ""), ("Fondu", "fondu"), ("Flash", "flash"), ("Glitch", "glitch"), ("Zoom", "zoom") }.Select(x => M(x.Item1, () => Faire(() => f(x.Item2))));
    IEnumerable<MenuItem?> MenuCopie(double t)
    {
        bool la = e.Choisi is { } o, copiable = la && e.Choisi is not Titre { Mots: not null }; yield return M("Couper", CouperCopier, "Ctrl X", DCiseaux, copiable); yield return M("Copier", CopierChoix, "Ctrl C", DCopier, copiable); yield return M("Coller ici", () => En(t, () => Faire(e.Coller)), "Ctrl V", "", e.PeutColler); yield return M("Dupliquer", () => Faire(e.Dupliquer), "Ctrl D", DDouble, copiable);
        yield return M("Copier les réglages", () => { if (e.CopierReglages()) Dire("Réglages copiés : colle-les sur un autre élément"); }, "Ctrl Maj C", "", copiable); yield return M("Coller les réglages", () => Faire(e.CollerReglages), "Ctrl Maj V", "", e.PeutAppliquer); yield return Sep;
        yield return M("Supprimer", () => Faire(e.Supprimer), "Suppr", DPoubelle, la); yield return M("Supprimer et refermer le trou", () => Faire(e.Refermer), "Maj Suppr", DRefermer, la);
    }
    /// Un endroit vide de la timeline.
    IEnumerable<MenuItem?> MenuVide(double t) =>
    [
        M("Coller ici", () => En(t, () => Faire(e.Coller)), "Ctrl V", DCopier, e.PeutColler), M("Écrire un texte ici", () => En(t, () => NouveauTexte("impact")), "T", DTexte, e.Duree > 0), M("Ajouter des fichiers", async () => await Ajouter(Demander(Medias.Filtre, true)), "Ctrl I", DImport), Sep,
        M("Couper toutes les pistes ici", () => En(t, CouperTout), "Maj S", DCiseaux, e.Duree > 0), M("Arrêt sur image ici", () => En(t, async () => await Geler()), "G", DGel, e.Duree > 0), MRepere(t), Sep, M("Tout choisir", () => Faire(e.ToutChoisir), "Ctrl A", "", e.Duree > 0), M("Tout voir", ToutVoir, "", DTout, pro)
    ];
    MenuItem MRepere(double t) { double pres = 6 / PxS; bool la = e.Reperes.Any(m => Math.Abs(m - t) <= pres); return M(la ? "Enlever ce repère" : "Poser un repère ici", () => Faire(() => e.Marquer(t, pres)), "M", DDrapeau); }
    /// Le nom d'une piste, en mode Pro.
    IEnumerable<MenuItem?> MenuPiste((string k, string n, string? genre, int h) r)
    {
        bool cache = r.k is "T" or "FX" || r.k[0] == 'V', son = r.k is not "T"; void B(string q) => Agir(() => e.S.Trk[q] = e.S.Piste(q) ? 0 : 1); var l = r.genre == null ? [] : SurPiste(r).ToList();
        if (cache) yield return M("Cacher la piste", () => B(r.k + "h"), "", Oeil, coche: e.S.Piste(r.k + "h")); if (son) { yield return M("Couper le son", () => B(r.k + "m"), "", HautParleur, coche: e.S.Piste(r.k + "m")); yield return M("Écouter seulement cette piste", () => Faire(() => e.Seule(r.k)), "", DOnde, coche: e.EstSeule(r.k)); } yield return Sep;
        if (r.genre != null) yield return M("Vider la piste", () => Agir(() => { var li = e.Liste(r.genre); foreach (var o in l) li.Remove(o); e.Sel = null; }), "", DPoubelle, l.Count > 0); else yield return M("Choisir la musique", () => Onglet("musique"), "", DNote);
    }
    IEnumerable<MenuItem?> MenuMusique() => [M("Choisir la musique", () => Onglet("musique"), "", DNote), M("Couper le son", () => Agir(() => e.S.Trk["Mm"] = e.S.Piste("Mm") ? 0 : 1), "", HautParleur, coche: e.S.Piste("Mm")), Sep, M("Enlever la musique", () => Agir(() => e.S.Music = "aucune"), "", DPoubelle)];

    /* ---------- barre de menus ---------- */
    IEnumerable<MenuItem?> MenuFichier() =>
    [
        M("Mes projets", Accueil, "", DMaison), M("Nouveau projet", () => Nouveau(""), "Ctrl N", DPlus), M("Ouvrir un projet", ChoisirProjet, "Ctrl O", DDossier), M("Enregistrer le projet", EnregistrerProjet, "Ctrl S"), Sep,
        M("Ajouter des fichiers", async () => await Ajouter(Demander(Medias.Filtre, true)), "Ctrl I", DImport), Sep, M("Exporter la vidéo", async () => await Exporter(), "Ctrl E", "", e.Duree > 0), M("Enregistrer l'image affichée", EnregistrerImage, "", "", e.Duree > 0), Sep, M("Réglages", OuvrirReglages)
    ];
    IEnumerable<MenuItem?> MenuEdition() => [M("Annuler", () => Sauter(e.Annuler), "Ctrl Z", "", e.PeutAnnuler), M("Rétablir", () => Sauter(e.Retablir), "Ctrl Y", "", e.PeutRefaire), Sep, .. e.Lot.Count > 0 ? MenuLot() : MenuCopie(e.T), Sep, M("Tout choisir", () => Faire(e.ToutChoisir), "Ctrl A", "", e.Duree > 0), M("Tout effacer", ToutEffacer, "", "", e.Duree > 0)];
    IEnumerable<MenuItem?> MenuChoix() => e.Lot.Count > 0 ? MenuLot() : e.Choisi is { } o ? MenuElement(e.Sel!.Value.k, o, e.T) : [M("Choisis d'abord un élément de la timeline", () => { }, si: false)];
    IEnumerable<MenuItem?> MenuOutils()
    {
        bool la = e.S.Clips.Count > 0 && travail == ""; return [M("Montage automatique", async () => await Automatique(), "", DBaguette, la), M("Couper les silences", async () => await CouperSilences(), "", DOnde, la), M("Sous-titres automatiques", () => Onglet("texte"), "", DTexte), Sep,
            M("Couper toutes les pistes ici", CouperTout, "Maj S", DCiseaux, e.Duree > 0), M("Arrêt sur image ici", async () => await Geler(), "G", DGel, e.Duree > 0), MRepere(e.T), M("Enlever tous les repères", () => Agir(() => e.S.Marques = null), "", "", e.Reperes.Count > 0), Sep,
            Suite("Transition entre tous les plans", LesTransitions(e.Transitions), DGoutte, e.S.Clips.Count > 1), Suite("Format", Formats.Select(x => M(x.n, () => Formater(x.k), coche: e.S.Ratio == x.k)), DTout), Suite("Qualité de l'export", [M("720p, rapide", () => Agir(() => e.S.Hd = false), coche: !e.S.Hd), M("1080p", () => Agir(() => e.S.Hd = true), coche: e.S.Hd)])];
    }
    IEnumerable<MenuItem?> MenuAffichage() =>
    [
        M("Plein écran", PleinEcran, "F", DTout), M("Table de mixage", () => Tiroir("mixage"), "", DMixage, coche: tiroir == "mixage"), M("Table des couleurs", () => Tiroir("couleurs"), "", DGoutte, coche: tiroir == "couleurs"), Sep, M("Zoomer", () => Zoomer(zoom * 1.4), "+", DPlus, pro), M("Dézoomer", () => Zoomer(zoom / 1.4), "−", DMoins, pro), M("Tout voir", ToutVoir, "", "", pro), M("Aimant", () => Aimanter(true), "N", "", pro, e.Aimant), Sep, M("Mode Simple", () => ChangerMode(false), coche: !pro), M("Mode Pro", () => ChangerMode(true), coche: pro)
    ];
    static readonly string[] NomsMenus = ["Fichier", "Édition", "Élément", "Outils", "Affichage"]; IEnumerable<MenuItem?> LeMenu(string n) => n switch { "Fichier" => MenuFichier(), "Édition" => MenuEdition(), "Élément" => MenuChoix(), "Outils" => MenuOutils(), _ => MenuAffichage() };

    /* ---------- ce que font les menus ---------- */
    void CopierChoix() { if (e.Copier()) Dire("Copié"); else if (e.Lot.Count > 0) Dire("Copie un seul élément à la fois"); }
    void CouperCopier() { if (e.Copier()) Faire(e.Supprimer); else if (e.Lot.Count > 0) Dire("Coupe un seul élément à la fois"); }
    void CouperTout() => Agir(() => { if (!e.CouperTout()) Dire("Place le curseur au milieu d'un élément"); });
    void ToutVoir() { zoom = 0; Bande(); Defile.ScrollToLeftEnd(); }
    void Repere() => Faire(() => Dire(e.Marquer(e.T) ? "Repère posé" : "Repère enlevé"));
    void Formater(string k) { e.FormatChoisi = true; Agir(() => e.S.Ratio = k); }
    void ToutEffacer() => Agir(() => { var S = e.S; S.Clips.Clear(); S.Fx.Clear(); S.Texts.Clear(); S.Over.Clear(); S.Aud.Clear(); S.Trk.Clear(); S.Marques = null; S.Music = "aucune"; S.Look = "aucun"; e.T = 0; e.Sel = null; });
    async Task Automatique() { Dire("Je regarde tes vidéos…"); await Monter(""); Dire(note); }
    void GarderEffet(Fx o) { try { var m = Bibliotheques.Garder(e.S, o); Panneau(); Dire(m); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Dire(x.Message); } }
    /// Décale l'élément choisi d'une image.
    void Pousser(int n) { if (e.Choisi is { } o && e.Sel!.Value.k != "clip") Agir(() => Edition.Placer(o, Math.Max(0, e.Debut(o) + n / 30.0))); }
    void NouveauTexte(string style, double? quand = null)
    {
        if (e.Duree <= 0) { Dire("Ajoute d'abord une vidéo"); return; } phraseOuverte = false; Agir(() => { e.Appliquer([System.Text.Json.JsonSerializer.SerializeToElement(new { op = "text", text = "Ton texte", t = quand ?? e.T, style })]); e.Choisir("text", e.S.Texts[^1]); e.T = Math.Min(e.Duree - .01, (quand ?? e.T) + .5); });
        Dispatcher.BeginInvoke(() => { if (((StackPanel)(Trois ? inspecteur : corps).Content).Children.OfType<TextBox>().FirstOrDefault() is { } x) { x.Focus(); x.SelectAll(); } }, System.Windows.Threading.DispatcherPriority.Input);
    }
    internal async Task Geler()
    {
        if (occupe) return; if (e.S.A(e.T) is not { } a || e.P.Src[a.c.Src] is not { Genre: "video" } s) { Dire("Place le curseur sur une vidéo"); return; } apercu.Pause(); double t = e.T, m = a.c.In + (t - a.s) * a.c.Speed; var p = e.P; occupe = true;
        try
        {
            var f = Path.Combine(Dossier, "images", $"{Guid.NewGuid():N}.png"); var q = await Task.Run(() => { Directory.CreateDirectory(Path.GetDirectoryName(f)!); using var im = Vignettes.Image(s, m); Png(im, f); return Medias.Examiner(f); }); if (q == null) throw new IOException(); if (e.P != p) return;
            var k = e.NouvelleSource(q with { Nom = "Image de " + s.Nom }); e.T = t; Agir(() => e.Geler(k)); Dire("Image figée pendant 2 secondes");
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Dire("L'image n'a pas pu être figée"); } finally { occupe = false; }
    }
    static void Png(SkiaSharp.SKImage im, string f) { using var d = im.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100); using var w = File.Create(f); d.SaveTo(w); }
    /// L'image sous le curseur, avec ses effets : pour une miniature.
    void EnregistrerImage()
    {
        apercu.Pause(); if (e.Duree <= 0 || Destination("Image PNG|*.png", nom + ".png") is not { } f) return; var (L, H) = e.S.Taille;
        try { using var md = new Medias(e.P); using var s = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(L, H, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Premul)); using var c = new Cx(s); Peinture.Composer(c, L, H, e.S, Math.Min(e.T, e.Duree - .001), md.Image); using var im = s.Snapshot(); Png(im, f); Dire($"Enregistré : {Path.GetFileName(f)}"); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Dire("L'image n'a pas pu être enregistrée"); }
    }
    bool grand; (WindowStyle s, WindowState w) avantGrand;
    void PleinEcran()
    {
        grand = !grand; if (grand) { avantGrand = (WindowStyle, WindowState); WindowState = WindowState.Normal; WindowStyle = WindowStyle.None; WindowState = WindowState.Maximized; } else { WindowStyle = avantGrand.s; WindowState = avantGrand.w; } Disposer(racine.ActualWidth, racine.ActualHeight); Tout();
    }
    /// Le clic droit sur la bande simple ou sur la timeline du mode Pro.
    void ClicDroit(UIElement ou, Func<Point, double> temps)
    {
        ou.MouseRightButtonDown += (_, a) => { a.Handled = true; Focus(); }; /* le menu s'ouvre au relâchement, comme partout dans Windows */
        ou.MouseRightButtonUp += (_, a) =>
        {
            a.Handled = true; if (ou.IsMouseCaptured) return; double t = Math.Clamp(temps(Ou(a, ou)), 0, Math.Max(0, e.Duree)); if (Sous(a.OriginalSource, ou) is not { } s) { e.Sel = null; Tout(); OuvrirMenu(MenuVide(t)); return; }
            if (s.k == "mus") { OuvrirMenu(MenuMusique()); return; } if (e.Lot.Count > 0 && e.EstChoisi(s.k, s.o)) { OuvrirMenu(MenuLot()); return; } if (e.Choisi != s.o) { e.Choisir(s.k, s.o); phraseOuverte = false; Montrer(); } OuvrirMenu(MenuElement(s.k, s.o, t));
        };
    }
}
