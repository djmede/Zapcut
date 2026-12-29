using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Zapcut;

/// Se sert de la vraie fenêtre comme une personne : boutons, onglets, curseurs, fichiers, export. Photographie chaque écran si un dossier est donné.
static class EssaiFenetre
{
    static IEnumerable<T> Dans<T>(DependencyObject o) where T : DependencyObject { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var x = VisualTreeHelper.GetChild(o, i); if (x is T t && x is not UIElement { IsVisible: false }) yield return t; foreach (var y in Dans<T>(x)) yield return y; } }
    static async Task Calme(Fenetre f, int ms = 60) { await Task.Delay(ms); await f.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle); }
    static T Voir<T>(Fenetre f, string nom) where T : DependencyObject => Dans<T>(f).FirstOrDefault(x => AutomationProperties.GetName(x) == nom) ?? throw new IOException($"« {nom} » n'est pas à l'écran");
    static async Task Clic(Fenetre f, string nom, int ms = 60) { var b = Voir<ButtonBase>(f, nom); if (!b.IsEnabled) throw new IOException($"« {nom} » est grisé"); b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); await Calme(f, ms); }
    static async Task Curseur(Fenetre f, string nom, double v) { var c = Voir<Curseur>(f, nom); c.Debut?.Invoke(); c.Value = v; await Calme(f); }

    public static async Task Lancer(Fenetre f, string dossier, string partie, Action<string, bool, string> ok)
    {
        void Ok(string n, bool v, string i = "") => ok(n, v, i); var e = f.e; int photo = 0; async Task Photo(string nom)
        { if (dossier == "") return; await Calme(f, 250); var c = (FrameworkElement)f.Content; var r = new RenderTargetBitmap((int)c.ActualWidth, (int)c.ActualHeight, 96, 96, PixelFormats.Pbgra32); var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.DrawRectangle(f.Background, null, new(0, 0, c.ActualWidth, c.ActualHeight)); d.DrawRectangle(new VisualBrush(c) { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new(0, 0, c.ActualWidth, c.ActualHeight) }, null, new(0, 0, c.ActualWidth, c.ActualHeight)); } r.Render(v); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(r)); using var s = File.Create(Path.Combine(dossier, $"n-{++photo:00}-{nom}.png")); p.Save(s); }
        await Calme(f, 600); await Photo("bienvenue"); await Clic(f, "Mode Simple"); await Calme(f, 2500); await Photo("effets");
        foreach (var n in new[] { "Vidéos", "Texte", "Son", "Couleurs" }) { await Clic(f, n); await Photo(n); } await Clic(f, "Avec une phrase"); await Photo("phrase"); await Clic(f, "Avec les boutons");
        await Clic(f, "1"); await Photo("plan"); await Clic(f, "PLEIN GAZ"); await Photo("txt"); await Clic(f, "Explosion"); await Photo("fx"); f.Width = 616; await Photo("etroit"); f.Width = 1280; await Calme(f);
        Ok("montage du premier lancement", e.S.Clips.Count == 3 && e.S.Fx.Count == 3 && Math.Abs(e.Duree - 9.05) < .01);

        /* Boutons : chacun est essayé sur chaque écran, puis tout est annulé. Aucun ne doit planter ni abîmer le montage. */
        string Etat() => System.Text.Json.JsonSerializer.Serialize(e.S, Json.Options); string[] nonClic = ["Exporter", "Ajouter des fichiers", "Enregistrer le projet", "Ouvrir un projet", "Mon fichier", "Avec une phrase", "Avec les boutons", "Annuler", "Rétablir", "Détacher le son", "Montage automatique", "Couper les silences", "Monter sans IA"]; int essais = 0; var mal = new List<string>(); var depart = Etat();
        async Task Ecran(string nom, Func<Task> aller)
        {
            await aller(); foreach (var x in Dans<Expander>(f).ToList()) x.IsExpanded = true; await Calme(f); var noms = Dans<ButtonBase>(f).Where(b => b.IsEnabled && b.Tag == null).Select(AutomationProperties.GetName).Where(n => n != "" && !nonClic.Contains(n)).Distinct().ToList(); var reg = Dans<Curseur>(f).Select(AutomationProperties.GetName).Where(n => n != "Position dans la vidéo").ToList();
            foreach (var n in noms.Concat(reg.Select(r => "~" + r))) { await aller(); try { if (n[0] == '~') { var c = Voir<Curseur>(f, n[1..]); c.Debut?.Invoke(); c.Value = c.Value > (c.Minimum + c.Maximum) / 2 ? c.Minimum : c.Maximum; await Calme(f, 1); } else { Voir<ButtonBase>(f, n).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); await Calme(f, 1); } essais++; if (!double.IsFinite(e.Duree) || e.T > e.Duree || e.S.Clips.Any(c => c.Out <= c.In)) mal.Add($"{nom} / {n} : montage abîmé"); } catch (Exception x) when (x is not OutOfMemoryException) { mal.Add($"{nom} / {n} : {x.Message}"); } f.apercu.Pause(); for (int i = 0; i < 5 && Etat() != depart && e.PeutAnnuler; i++) await Clic(f, "Annuler", 1); if (Etat() != depart) { mal.Add($"{nom} / {n} : pas annulé"); return; } }
        }
        if (partie != "usage") {
        foreach (var (k, n) in new[] { ("effets", "Effets"), ("plans", "Vidéos"), ("texte", "Texte"), ("musique", "Son"), ("couleurs", "Couleurs") }) await Ecran(n, async () => { f.Onglet(k); await Calme(f, 1); });
        foreach (var n in new[] { "2 ×0,4", "Zoom", "PLEIN GAZ" }) await Ecran("élément " + n, async () => { f.Onglet("plans"); await Calme(f, 1); Dans<ButtonBase>(f).First(b => b.Tag != null && AutomationProperties.GetName(b) == n).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); await Calme(f, 1); });
        Ok("chaque bouton et curseur marche et s'annule", mal.Count == 0 && essais > 120, $"{essais} essayés {string.Join(" | ", mal.Take(8))}");
        }
        if (partie == "boutons") return;
        await Clic(f, "Avec les boutons"); f.Onglet("effets"); await Calme(f); var champ = Voir<TextBox>(f, "Chercher un effet"); champ.Text = "eclair"; await Calme(f); Ok("recherche d'effet", Dans<ButtonBase>(f).Any(b => AutomationProperties.GetName(b) == "Éclair" && b.Tag == null) && !Dans<ButtonBase>(f).Any(b => AutomationProperties.GetName(b) == "Neige")); champ.Text = "";

        /* Lecture */
        f.Onglet("musique"); await Calme(f); int n0 = f.apercu.Images; e.T = 0; await Clic(f, "Lecture"); await Task.Delay(1500); double t1 = e.T; bool vu = f.Bouge; await Clic(f, "Pause"); double t2 = e.T; await Task.Delay(200); Ok("lecture, niveaux du son et pause", t1 is > .8 and < 2.2 && f.apercu.Images - n0 > 15 && vu && e.T == t2, $"{t1:F1} s, {f.apercu.Images - n0} images");

        /* Vrais fichiers : import, silences, sans IA, son détaché */
        string ici = AppContext.BaseDirectory, voix = Path.GetFullPath("../tests/voix.mp4"), photo2 = Path.GetFullPath("tests/ref/image.png"), casse = Path.Combine(Fenetre.Dossier, "cassée.mp4"); Directory.CreateDirectory(Fenetre.Dossier); File.WriteAllText(casse, "rien"); f.Demander = (_, _) => [voix, casse]; f.Onglet("plans"); await Calme(f); await Clic(f, "Ajouter des fichiers"); for (int i = 0; i < 100 && f.Message == "Chargement…"; i++) await Task.Delay(50);
        Ok("fichiers ajoutés, fichier abîmé signalé", e.S.Clips.Count == 1 && e.S.Clips[0].Src != "demo" && f.Message.Contains("cassée.mp4"), f.Message); double av = e.Duree; await f.CouperSilences(); Ok("silences coupés en un clic", e.S.Clips.Count > 1 && e.Duree < av - .5 && f.Message.Contains("enlevé"), $"{f.Message} ({av:F1} s puis {e.Duree:F1} s)"); await Clic(f, "Annuler"); Ok("annuler rend la vidéo entière", Math.Abs(e.Duree - av) < .001);
        await f.Ajouter([Path.Combine(ici, "exemple.mp4"), photo2]); await Calme(f, 300); Ok("la suite se met au bout", e.S.Clips.Count == 3 && e.T > av - .1); await Photo("fichiers"); var av2 = Etat(); await f.Monter(""); Ok("montage automatique", e.S.Clips.Count >= 4 && e.S.Fx.Count >= 4 && e.S.Look == "cinema", $"{e.S.Clips.Count} plans, {e.S.Fx.Count} effets, {e.Duree:F1} s"); await Photo("automatique"); await Clic(f, "Annuler"); Ok("le montage automatique s'annule d'un coup", Etat() == av2);
        await Clic(f, "Avec une phrase"); Voir<TextBox>(f, "Ta demande").Text = "Gros éclair à 1 s et écris « Été 🔥 » au début"; await Clic(f, "Monter sans IA"); await Calme(f, 200); Ok("phrase sans IA", e.S.Fx.Any(x => x.Type == "eclair" && x.T == 1 && x.Power == 1.5) && e.S.Texts.Any(x => x.Text == "Été 🔥" && x.T == 0));
        await Clic(f, "Avec les boutons"); await Clic(f, "1"); await Clic(f, "Détacher le son"); for (int i = 0; i < 60 && e.S.Aud.Count == 0; i++) await Task.Delay(50); Ok("son détaché sur sa piste", e.S.Aud.Count == 1 && e.S.Clips[0].Vol == 0 && e.Sel?.k == "aud"); await Photo("son");
        await Souris(f, Ok); await Clavier(f, Ok);

        /* Projet, export, reprise */
        string pr = Path.Combine(Fenetre.Dossier, "essai.zapcut"), sortie = Path.Combine(Fenetre.Dossier, "sortie.mp4"); f.Destination = (x, _) => x.Contains("zapcut") ? pr : sortie; f.Onglet("plans"); await Calme(f); await Clic(f, "Enregistrer le projet"); var garde = Etat(); await Clic(f, "Tout effacer"); Ok("tout effacer grise l'export", !Voir<ButtonBase>(f, "Exporter").IsEnabled); f.Demander = (_, _) => [pr]; await Clic(f, "Ouvrir un projet"); for (int i = 0; i < 100 && f.Message.EndsWith("projet…"); i++) await Task.Delay(50); Ok("projet enregistré puis rouvert", e.S.Clips.Count == 3 && e.S.Texts.Count == 1 && e.S.Aud.Count == 1 && f.Message == "Projet ouvert", f.Message);
        File.WriteAllText(pr, "MZ"); await f.OuvrirProjet(pr, false); Ok("faux projet refusé sans rien perdre", f.Message.Contains("pas un projet") && e.S.Clips.Count == 3, f.Message);
        e.Agir(() => { foreach (var c in e.S.Clips) c.Out = Math.Min(c.Out, c.In + 1.5); foreach (var a in e.S.Aud) a.Out = a.In + 2; }); double dv = e.Duree; _ = f.Exporter(); await Photo("export"); for (int i = 0; i < 400 && !Dans<ButtonBase>(f).Any(b => AutomationProperties.GetName(b) == "Enregistrer la vidéo"); i++) await Task.Delay(50); await Photo("export-pret"); await Clic(f, "Enregistrer la vidéo"); for (int i = 0; i < 60 && !File.Exists(sortie); i++) await Task.Delay(50); await Task.Delay(200); await Clic(f, "Fermer"); using (var v = new LecteurVideo(sortie)) Ok("vidéo exportée depuis la fenêtre", Math.Abs(v.Duree - dv) < .15, $"{v.Duree:F1} s pour {dv:F1} s");
        _ = f.Exporter(); await Calme(f, 150); Dans<ButtonBase>(f).Last(b => AutomationProperties.GetName(b) == "Annuler").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); for (int i = 0; i < 100 && f.Occupee; i++) await Task.Delay(50); Ok("export annulé : retour au montage", !f.Occupee && Dans<ButtonBase>(f).All(b => AutomationProperties.GetName(b) != "Enregistrer la vidéo"));
        await Task.Delay(900); var auto = Projet.Ouvrir(Path.Combine(Fenetre.Dossier, "dernier.zapcut"), _ => false)!; Ok("montage gardé tout seul pour la prochaine ouverture", auto.S.Clips.Count == e.S.Clips.Count && auto.Perdus.Count == 0);

        /* Un long montage aux silences coupés */
        e.Agir(() => { e.S.Clips = [.. Enumerable.Range(0, 400).Select(i => new Plan { Src = "s1", In = i % 5, Out = i % 5 + .9 })]; e.S.Fx = [.. Enumerable.Range(0, 100).Select(i => new Fx { Type = "flash", T = i * 3, D = .4 })]; }); var w = System.Diagnostics.Stopwatch.StartNew(); f.Onglet("plans"); await f.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle); long m1 = w.ElapsedMilliseconds; await Clic(f, "200"); var vol = Voir<Curseur>(f, "Finit à"); w.Restart(); vol.Debut?.Invoke(); for (int i = 0; i < 10; i++) { vol.Value += .05; await f.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle); } Ok("400 plans : la fenêtre reste rapide", m1 < 1000 && w.ElapsedMilliseconds < 800, $"{m1} ms pour tout montrer, {w.ElapsedMilliseconds / 10} ms par cran de curseur");
    }

    /* Des gestes de souris simulés dans la fenêtre : la souris de la personne ne bouge pas. */
    static void Geste(Fenetre f, UIElement cible, RoutedEvent quoi, Point ou, UIElement? sur = null) { f.Ou = (_, x) => x == cible ? ou : throw new IOException("mauvais repère"); (sur ?? cible).RaiseEvent(quoi == Mouse.MouseMoveEvent ? new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = quoi } : new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = quoi }); }
    static async Task Souris(Fenetre f, Action<string, bool, string> ok)
    {
        var e = f.e; var p = f.Pistes; var a = f.apercu; Fx fx() => e.S.Fx.First(x => x.Type == "eclair"); Point En(double t) => new(12 + t * f.Pps, 60); ButtonBase B() => Voir<ButtonBase>(f, "Éclair"); double t0 = fx().T;
        void Bas(Point q, UIElement? sur = null) => Geste(f, p, Mouse.PreviewMouseDownEvent, q, sur); void Haut(Point q) => Geste(f, p, Mouse.MouseUpEvent, q); void Va(Point q) => Geste(f, p, Mouse.MouseMoveEvent, q);
        Bas(En(t0 + .1), B()); Haut(En(t0 + .1)); await Calme(f); ok("toucher un effet le choisit", e.Choisi == fx(), "");
        Bas(En(t0 + .1), B()); Va(En(t0 + 1.1)); Va(En(t0 + 2.1)); Haut(En(t0 + 2.1)); await Calme(f); double t1 = fx().T; bool deplace = Math.Abs(t1 - t0 - 2) < .02; await Clic(f, "Annuler"); ok("glisser un effet le déplace, et s'annule d'un coup", deplace && Math.Abs(fx().T - t0) < 1e-9, $"{t0:F2} s puis {t1:F2} s");
        Bas(En(5)); Haut(En(5)); await Calme(f); ok("toucher la bande vide déplace le curseur", Math.Abs(e.T - 5) < .01 && e.Sel == null, $"{e.T:F2} s");
        Bas(En(t0 + .1), B()); Haut(En(t0 + .1)); await Calme(f); var r = new Point(a.ActualWidth * .5, a.ActualHeight * .5); Geste(f, a, Mouse.MouseDownEvent, r); Geste(f, a, Mouse.MouseMoveEvent, new(0, 0)); Geste(f, a, Mouse.MouseUpEvent, new(0, 0)); await Calme(f); ok("toucher l'image place l'effet", fx().X == 0 && fx().Y == 0, $"{fx().X} {fx().Y}"); await Clic(f, "Annuler");
        Bas(En(5)); Haut(En(5)); Geste(f, a, Mouse.MouseDownEvent, r); bool joue = a.Joue; Geste(f, a, Mouse.MouseDownEvent, r); ok("toucher l'image lance puis arrête la lecture", joue && !a.Joue, ""); f.Ou = (x, y) => x.GetPosition(y);
    }
    static async Task Clavier(Fenetre f, Action<string, bool, string> ok)
    {
        var e = f.e; var src = PresentationSource.FromVisual(f)!; async Task K(Key k, UIElement? sur = null) { (sur ?? f).RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, src, Environment.TickCount, k) { RoutedEvent = Keyboard.PreviewKeyDownEvent }); await Calme(f, 1); }
        e.Sel = null; e.T = 1; int n = e.S.Clips.Count; double d = e.Duree; await K(Key.S); bool coupe = e.S.Clips.Count == n + 1; await K(Key.Right); bool avance = Math.Abs(e.T - 1 - 1 / 30.0) < 1e-6; e.T = 2; await K(Key.W); bool rogne = e.Duree < d - .1; await K(Key.Home); bool debut = e.T == 0; await K(Key.Space); bool joue = f.apercu.Joue; await K(Key.Space); await Clic(f, "Annuler"); await Clic(f, "Annuler");
        f.Onglet("effets"); await Calme(f); var t = Voir<TextBox>(f, "Chercher un effet"); await K(Key.S, t); ok("raccourcis du clavier, sans gêner l'écriture", coupe && avance && rogne && debut && joue && !f.apercu.Joue && e.S.Clips.Count == n && Math.Abs(e.Duree - d) < 1e-6, $"{coupe} {avance} {rogne} {debut} {joue}");
    }
}
