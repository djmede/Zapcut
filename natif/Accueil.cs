using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
namespace Zapcut;

/// L'écran des projets : nouveau, ouvrir, exemple, et tous les montages gardés. Chaque montage a son fichier dans « projets », écrit tout seul.
sealed partial class Fenetre
{
    internal static string Projets => Path.Combine(Dossier, "projets"); internal string? Courant { get; private set; } string nom = "Exemple"; string? renomme; bool accueil, parNom;
    readonly TextBox titreProjet = Ui.Nom(new TextBox { MaxLength = 60, FontSize = 13, Margin = new(8, 0, 0, 0), Padding = new(6, 4, 6, 4), MinWidth = 60, MaxWidth = 220, Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Renommer le projet" }, "Nom du projet");
    internal Func<string, bool> Confirmer = null!;

    /// Un nom de fichier sûr et libre.
    internal static string Libre(string n)
    {
        n = string.Concat(n.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? ' ' : c)).Trim(' ', '.'); if (n == "") n = "Projet"; if (n.Length > 60) n = n[..60].Trim(' ', '.'); for (int i = 1; ; i++) { var f = Path.Combine(Projets, (i == 1 ? n : $"{n} ({i})") + ".zapcut"); if (!File.Exists(f)) return f; }
    }
    void Nommer(string n) { nom = n; titreProjet.Text = n; }
    /// Garde le montage en cours. Tant que rien n'a changé dans un nouveau projet, aucun fichier n'est créé.
    void Sauver()
    {
        if (Courant == null && !e.PeutAnnuler) return; try { Directory.CreateDirectory(Projets); if (Courant == null) { rebaptiser?.Invoke(); Courant = Libre(nom); Nommer(Path.GetFileNameWithoutExtension(Courant)); } e.P.Enregistrer(Courant); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Dire("Attention : le projet n'a pas pu être gardé"); }
    }
    Action? rebaptiser;
    /// Un nom encore en train d'être tapé compte aussi.
    void GarderTout() { rebaptiser?.Invoke(); if (garde.IsEnabled) { garde.Stop(); Sauver(); } }
    /// Le montage laissé par une version d'avant l'écran des projets devient le premier de la liste.
    static void Reprendre() { try { if (Directory.Exists(Projets) || ARouvrir is not { } f) return; Directory.CreateDirectory(Projets); File.Copy(f, Libre("Mon dernier montage")); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } }
    void Changer(Projet p, string n, string? fichier) { GarderTout(); apercu.Pause(); apercu.Vider(); e.Ouvrir(p); Courant = fichier; Nommer(n); zoom = 0; marque = null; note = ""; onglet = "plans"; phraseOuverte = false; FermerAccueil(); Tout(); }
    /// format vide : celui de la première vidéo.
    internal void Nouveau(string format) { if (occupe || travail != "" || Ecoute) { Dire("Attends la fin du travail en cours"); return; } Changer(new(), "Nouveau projet", null); if (format != "") { e.S.Ratio = format; e.FormatChoisi = true; Tout(); } }
    void Exemple() { if (occupe) return; if (accueil && Courant == null && !e.PeutAnnuler && e.S.Clips.Count == 3 && nom == "Exemple") { onglet = "effets"; FermerAccueil(); Tout(); return; } Changer(Projet.Depart(), "Exemple", null); onglet = "effets"; e.T = 4.78; Tout(); }
    async void ChoisirProjet() { if (Demander("Projet Zapcut|*.zapcut", false) is [var f]) await OuvrirProjet(f, false); }
    void FermerAccueil() { if (!accueil) return; accueil = false; try { Directory.CreateDirectory(Dossier); File.WriteAllText(Vu, ""); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } FermerVoile(); }
    void Renommer(string f, string n)
    {
        n = n.Trim(); if (n == "" || n == Path.GetFileNameWithoutExtension(f)) return; try { var g = Path.Combine(Path.GetDirectoryName(f)!, n + ".zapcut"); if (!g.Equals(f, StringComparison.OrdinalIgnoreCase)) g = Libre(n); /* « vlog » devient « Vlog », pas « Vlog (2) » */ File.Move(f, g); if (f == Courant) { Courant = g; Nommer(Path.GetFileNameWithoutExtension(g)); } } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Dire("Le projet n'a pas pu être renommé"); }
    }
    static string Quand(DateTime d) { var j = (DateTime.Today - d.Date).Days; return j switch { 0 => $"Aujourd'hui, {d:HH:mm}", 1 => $"Hier, {d:HH:mm}", < 7 => $"Il y a {j} jours", _ => d.ToString("d MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) }; }

    internal void Accueil()
    {
        apercu.Quitter(); apercu.Pause(); GarderTout(); accueil = true; List<FileInfo> l = []; try { if (Directory.Exists(Projets)) l = [.. new DirectoryInfo(Projets).EnumerateFiles("*.zapcut").OrderByDescending(f => f.LastWriteTimeUtc)]; } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
        ButtonBase Ligne(string t, string dessin, Action f, string style = "Outil") { var ic = Ui.Icone22(Ui.Icone(dessin)); ic.Margin = new(0, 0, 10, 0); var b = Ui.Btn(new StackPanel { Orientation = Orientation.Horizontal, Children = { ic, new TextBlock { Text = t, VerticalAlignment = VerticalAlignment.Center } } }, f, style, nom: t); b.FontSize = 14; b.MinHeight = 34; b.Margin = new(0, 0, 0, 4); b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Padding = new(10, 4, 10, 4); return b; }
        ButtonBase Carte(UIElement ic, string t, string d, Action f, string? nom = null) { var g = new DockPanel(); DockPanel.SetDock(ic, Dock.Left); g.Children.Add(new Border { Child = ic, Width = 34, VerticalAlignment = VerticalAlignment.Top, Padding = new(0, 2, 0, 0) }); g.Children.Add(Ui.Pile(new TextBlock { Text = t, FontSize = 14, FontWeight = FontWeights.Medium }, new TextBlock { Text = d, FontSize = 12.5, Foreground = Ui.C("dim"), TextWrapping = TextWrapping.Wrap, Margin = new(0, 2, 0, 0) })); var b = Ui.Btn(g, f, nom: nom ?? t); b.Padding = new(12, 10, 12, 10); b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.VerticalContentAlignment = VerticalAlignment.Top; return b; }
        UIElement D(string d) { var x = Ui.Icone22(Ui.Icone(d)); x.HorizontalAlignment = HorizontalAlignment.Left; return x; } static UIElement Cadre(double w, double h) => new Border { Width = w, Height = h, CornerRadius = new(2), BorderThickness = new(1.5), BorderBrush = Ui.C("ink"), HorizontalAlignment = HorizontalAlignment.Left };
        ButtonBase Choix(string n, bool v) => Ui.Btn(n, () => { ChangerMode(v); Accueil(); }, "Moitie", pro == v, "Mode " + n);

        /* À gauche : ce qui sert tout le temps. */
        var neuf = Ligne("Nouveau projet", DPlus, () => Nouveau(""), "Fort"); neuf.Background = Ui.C("hot"); neuf.Foreground = Ui.C("brun"); neuf.Margin = new(0, 0, 0, 12); var modes = Ui.Segments(Choix("Simple", false), Choix("Pro", true)); modes.Margin = new(0, 0, 0, 12);
        var bas = Ui.Pile(new TextBlock { Text = "Interface", FontSize = 12.5, Foreground = Ui.C("dim"), Margin = new(2, 0, 0, 6) }, modes, Ligne("Réglages", DReglages, () => { FermerAccueil(); OuvrirReglages(); }), new TextBlock { Text = $"Version {MiseAJour.Actuelle} bêta", FontSize = 12, Foreground = Ui.C("dim"), Margin = new(10, 6, 0, 0) }); DockPanel.SetDock(bas, Dock.Bottom);
        var gauche = new Border { Background = Ui.C("bande"), BorderBrush = Ui.C("trait"), BorderThickness = new(0, 0, 1, 0), Padding = new(16, 24, 16, 16), Width = 220, Child = new DockPanel { Children = { bas, Ui.Pile(new TextBlock { Inlines = { "Zapcut", new System.Windows.Documents.Run(" bêta") { FontSize = 12.5, FontWeight = FontWeights.Normal, Foreground = Ui.C("dim") } }, FontSize = 22, FontWeight = FontWeights.Medium, Margin = new(2, 0, 0, 20) }, neuf, Ligne("Ouvrir un projet", DDossier, ChoisirProjet), Ligne("Essayer l'exemple", DFilm, Exemple), Ligne("Voir le site", DBulle, () => Ouvrir("https://djmede.github.io/Zapcut/"))) } } };

        /* Au milieu : commencer, puis tous les projets. */
        var rapides = Ui.Grille(200, Carte(D(DOnde), "Couper les silences", "Choisis une vidéo où tu parles, les blancs partent tout seuls", async () => await Rapide("silences"), "Départ : couper les silences"), Carte(D(DTexte), "Sous-titrer une vidéo", "Ce que tu dis est écrit sur ton PC, sans internet", async () => await Rapide("sous"), "Départ : sous-titrer"), Carte(D(DBaguette), "Montage automatique", "Zapcut choisit les plans, les effets et la musique", async () => await Rapide("auto"), "Départ : montage automatique"), Carte(D(DBulle), "Monter avec une phrase", "Écris ce que tu veux, avec ou sans IA", async () => await Rapide("phrase"), "Départ : une phrase")); rapides.Etirer = true;
        var tailles = Ui.Grille(200, Carte(Cadre(10, 17), "Vertical", "TikTok, Reels, Shorts", () => Nouveau("9:16"), "Nouveau projet vertical"), Carte(Cadre(19, 11), "Horizontal", "YouTube", () => Nouveau("16:9"), "Nouveau projet horizontal"), Carte(Cadre(14, 14), "Carré", "Instagram", () => Nouveau("1:1"), "Nouveau projet carré")); tailles.Etirer = true;
        var barre = new DockPanel { Margin = new(0, 24, 0, 12) }; var grille = Ui.Grille(170); grille.Ecart = 16; ButtonBase recents = null!, noms = null!; var cherche = Ui.Nom(new TextBox { Tag = "Chercher", Width = 180, Margin = new(0, 0, 8, 0), Padding = new(6, 5, 6, 5), FontSize = 13 }, "Chercher un projet"); void Trier(bool n) { parNom = n; Lister(); }
        recents = Ui.Btn("Récents", () => Trier(false), "Moitie", !parNom, "Trier par date"); noms = Ui.Btn("Nom", () => Trier(true), "Moitie", parNom, "Trier par nom"); var tri = Ui.Segments(recents, noms); tri.Margin = new(0); var droite = new StackPanel { Orientation = Orientation.Horizontal, Children = { cherche, tri } }; DockPanel.SetDock(droite, Dock.Right); if (l.Count > 0) barre.Children.Add(droite); var titre = Ui.H("Mes projets", 16, false); titre.Margin = new(0); barre.Children.Add(titre); cherche.TextChanged += (_, _) => Lister();
        void Lister()
        {
            ((ToggleButton)recents).IsChecked = !parNom; ((ToggleButton)noms).IsChecked = parNom; var q = Edition.Plat(cherche.Text).Split(' ', StringSplitOptions.RemoveEmptyEntries); grille.Children.Clear(); var bons = l.Where(f => { var n = Edition.Plat(Path.GetFileNameWithoutExtension(f.Name)); return q.All(m => n.Contains(m, StringComparison.Ordinal)); }); foreach (var f in (parNom ? bons.OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase) : bons).Take(60)) grille.Children.Add(Un(f)); /* shortcut: 60 projets affichés, les autres se trouvent par la recherche */
        }
        Lister(); var p = Ui.Pile(Ui.H("Partir d'une vidéo", 16, false), rapides, Ui.H("Partir d'un format", 16), tailles, barre, l.Count > 0 ? grille : Ui.P("Tes montages arriveront ici tout seuls : rien à enregistrer. Pour découvrir Zapcut, essaie d'abord l'exemple.")); p.MaxWidth = 1000; p.Margin = new(32, 24, 32, 32);
        var tout = new DockPanel { Background = Ui.C("bg") }; if (ActualWidth < 760) { gauche.Width = double.NaN; gauche.BorderThickness = new(0, 0, 0, 1); p.Children.Insert(0, gauche); p.Margin = new(16); } else tout.Children.Add(gauche); tout.Children.Add(new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }); Voile(tout, "#161718", neuf);
        UIElement Un(FileInfo f)
        {
            var n = Path.GetFileNameWithoutExtension(f.Name); var im = new System.Windows.Shapes.Rectangle { RadiusX = 8, RadiusY = 8, Fill = Brushes.Transparent }; var pellicule = Ui.Icone22(Ui.Icone(DFilm)); pellicule.Opacity = .4; var image = new Grid { Children = { new Border { Background = Ui.C("up"), CornerRadius = new(8) }, pellicule, im } }; void Montrer(System.Windows.Media.Imaging.BitmapSource b) => im.Fill = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; if (Vignettes.Donner($"projet|{f.FullName}|{f.LastWriteTimeUtc.Ticks}", () => Vignettes.Couverture(f.FullName), Dispatcher, Montrer) is { } v) Montrer(v);
            var date = new TextBlock { Text = Quand(f.LastWriteTime), FontSize = 12, Foreground = Ui.C("dim"), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new(4, 2, 4, 6) }; Task.Run(() => Infos(f.FullName)).ContinueWith(t => { if (t.Result != "") date.Text += "\n" + t.Result; }, TaskScheduler.FromCurrentSynchronizationContext()); if (renomme == f.FullName)
            {
                var t = Ui.Nom(new TextBox { Text = n, MaxLength = 60, FontSize = 14, Margin = new(0, 6, 0, 4), Padding = new(6, 4, 6, 4) }, "Nouveau nom"); bool fait = false; void Fin(bool oui) { if (fait) return; fait = true; renomme = null; if (oui) Renommer(f.FullName, t.Text); Dispatcher.BeginInvoke(() => { if (accueil) Accueil(); }); } t.LostKeyboardFocus += (_, _) => Fin(true); t.KeyDown += (_, a) => { if (a.Key is Key.Enter or Key.Escape) { a.Handled = true; Fin(a.Key == Key.Enter); } }; t.Loaded += (_, _) => Dispatcher.BeginInvoke(() => { t.Focus(); t.SelectAll(); }, System.Windows.Threading.DispatcherPriority.Background); return Ui.Pile(new Seize { Child = image }, t, date);
            }
            var b = Ui.Btn(Ui.Pile(new Seize { Child = image }, new TextBlock { Text = n, FontSize = 14, FontWeight = FontWeights.Medium, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new(4, 8, 4, 0) }, date), async () => await OuvrirProjet(f.FullName, true), "Tuile", nom: n); b.Background = Brushes.Transparent; b.ToolTip = n;
            b.MouseRightButtonUp += (_, a) => { a.Handled = true; OuvrirMenu(MenuProjet(f.FullName)); }; return b;
        }
    }
    /// La durée et le format, lus sans ouvrir le projet.
    static string Infos(string f)
    {
        try { using var d = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(f)); var s = System.Text.Json.JsonSerializer.Deserialize<Montage>(d.RootElement.Champ("S"), Json.Options)!; return $"{Graduation.Heure(s.Duree, false)}, {Formats.FirstOrDefault(x => x.k == s.Ratio).n?.ToLowerInvariant()}"; } catch (Exception x) when (x is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException or FormatException) { return ""; }
    }
    /// Un départ rapide : choisir des vidéos, et le premier travail se fait tout de suite.
    async Task Rapide(string quoi)
    {
        if (Demander(Medias.Filtre, true) is not { Length: > 0 } l) return; Nouveau(""); if (accueil) return; await Ajouter(l); if (e.S.Clips.Count == 0) return;
        switch (quoi) { case "silences": await CouperSilences(); break; case "auto": await Automatique(); break; case "phrase": phraseOuverte = true; Tout(); break; default: Onglet("texte"); if (SousTitreur.Modeles.First(m => m.Id == vxModele).Pret) await CreerSousTitres(); break; }
    }
    IEnumerable<MenuItem?> MenuProjet(string f) =>
    [
        M("Ouvrir", async () => await OuvrirProjet(f, true), "", DDossier), M("Exporter la vidéo", async () => { await OuvrirProjet(f, true); if (!accueil) await Exporter(); }, "", DImport), Sep, M("Montrer dans le dossier", () => System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{f}\"")), M("Renommer", () => { renomme = f; Accueil(); }), M("Dupliquer", () => { try { File.Copy(f, Libre(Path.GetFileNameWithoutExtension(f) + " copie")); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Dire("Le projet n'a pas pu être copié"); } Accueil(); }, "", DDouble), Sep,
        M("Mettre à la corbeille", () => { if (!Confirmer($"Mettre « {Path.GetFileNameWithoutExtension(f)} » à la corbeille ? Tes vidéos restent sur ton PC.")) return; try { Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(f, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); if (f == Courant) { garde.Stop(); apercu.Vider(); e.Ouvrir(Projet.Depart()); e.T = 4.78; Courant = null; Nommer("Exemple"); garde.Stop(); } } catch (Exception x) when (x is IOException or UnauthorizedAccessException or OperationCanceledException) { Dire("Le projet n'a pas pu être supprimé"); } Accueil(); }, "", DPoubelle)
    ];
}
