using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
namespace Zapcut;

/// Dans la fenêtre : les sous-titres, les bibliothèques d'effets, l'IA de la personne et les réglages.
sealed partial class Fenetre
{
    /// Une liste déroulante.
    static ComboBox Liste(string nom, IEnumerable<(string k, string n)> l, string choisi, Action<string> f)
    { var c = Ui.Nom(new ComboBox { ItemsSource = l.Select(x => new KeyValuePair<string, string>(x.k, x.n)).ToList(), DisplayMemberPath = "Value", SelectedValuePath = "Key" }, nom); c.SelectedValue = choisi; if (c.SelectedIndex < 0) c.SelectedIndex = 0; c.SelectionChanged += (_, _) => { if (c.SelectedValue is string k) f(k); }; return c; }
    static UIElement Etiquette(string n, UIElement x) => Ui.Pile(new TextBlock { Text = n, FontSize = 14, Foreground = Ui.C("dim"), Margin = new(0, 0, 0, 4) }, x);

    /* ---------- sous-titres ---------- */
    string vxModele = "precis", vxLangue = "fr", vxTexte = ""; double vxPart; bool vxRefaire; CancellationTokenSource? vxStop; TextBlock? vxDit; ProgressBar? vxJauge; static string VxChoix => Path.Combine(Dossier, "voix.txt"); internal bool Ecoute => vxStop != null;
    void LireChoixVoix() { try { if (File.Exists(VxChoix) && File.ReadAllText(VxChoix).Split(' ') is [var m, var l]) { if (SousTitreur.Modeles.Any(x => x.Id == m)) vxModele = m; if (SousTitreur.Langues.Any(x => x.k == l)) vxLangue = l; } } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } }
    void GarderChoixVoix() { try { Directory.CreateDirectory(Dossier); File.WriteAllText(VxChoix, $"{vxModele} {vxLangue}"); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } }
    void VxEtape(string t, double p) { vxTexte = t; vxPart = p; if (vxDit != null) vxDit.Text = t; if (vxJauge != null) vxJauge.Value = p; }
    /// Écrit ce qui est dit dans le montage. suite : juste après une phrase ou l'IA, tout s'annule d'un coup. Rend le message.
    internal async Task<string> SousTitres(bool suite = false)
    {
        if (vxStop != null) return ""; if (e.Duree <= 0) return "Ajoute d'abord une vidéo où on parle"; apercu.Pause(); if (!SousTitreur.Present) return "Le moteur des sous-titres manque. Réinstalle Zapcut."; var arret = vxStop = new(); var stop = arret.Token; void Etape(string t, int p) => Dispatcher.BeginInvoke(() => { if (vxStop == arret) VxEtape(t, p); }); VxEtape("Je prépare le son…", 0); Panneau();
        var p = e.P; var pas = e.Repere; string Parle() => JsonSerializer.Serialize(new { p.S.Clips, p.S.Over, p.S.Aud, p.S.Trk }, Json.Options); var avant = Parle(); var m = SousTitreur.Modeles.First(x => x.Id == vxModele); var langue = vxLangue;
        try
        {
            if (!m.Pret) { Etape("Téléchargement de l'IA : 0 % (une seule fois)", 0); await Task.Run(() => SousTitreur.Telecharger(m, q => Etape($"Téléchargement de l'IA : {q} % (une seule fois)", q), stop)); Etape("Je prépare le son…", 0); }
            var S = JsonSerializer.Deserialize<Montage>(JsonSerializer.Serialize(p.S, Json.Options), Json.Options)!; var src = p.Src.ToDictionary(); avant = Parle(); var son = await Task.Run(() => SousTitreur.Mixer(S, src, stop)); if (son == null) return "Je n'entends pas de voix dans ce montage"; Etape("J'écoute et j'écris : 0 %", 0);
            var l = await SousTitreur.Ecouter(m, langue, son, q => Etape($"J'écoute et j'écris : {q} %", q), stop); var ms = await Task.Run(() => Edition.Propres(l, son)); if (ms.Count == 0) return "Je n'ai pas reconnu de paroles. Vérifie la langue, ou essaie un modèle plus précis."; if (e.P != p || e.Duree <= 0) return "Le montage a été remplacé pendant l'écoute. Refais les sous-titres.";
            apercu.Pause(); bool change = Parle() != avant; vxRefaire = false; e.Sous(ms, suite && e.Repere == pas); return $"{ms.Count} mots écrits. " + (change ? "Le montage a changé pendant l'écoute : refais-les s'ils sont décalés." : "Relis-les, l'IA peut se tromper.");
        }
        catch (OperationCanceledException) { return "Annulé"; } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { return x.Message; } finally { vxStop = null; if (IsLoaded) Tout(); }
    }
    async Task CreerSousTitres() => Dire(await SousTitres());
    TextBox Ligne(Titre o)
    {
        bool on = false; var i = Ui.Nom(new TextBox { Text = o.Text.Trim(), MaxLength = 140, Margin = new(0), Padding = new(8, 9, 8, 9) }, $"Sous-titre à {Edition.Fr(o.T)} secondes"); i.GotKeyboardFocus += (_, _) => { apercu.Pause(); if (e.T < o.T || e.T > o.T + o.D) Aller(o.T + .05); };
        i.TextChanged += (_, _) => { if (!on) { e.Garder(); on = true; } Edition.Corriger(o, i.Text); apercu.Placer(); Outils(); }; i.LostKeyboardFocus += (_, _) => { if (on) Bande(); on = false; }; return i;
    }
    internal void CouperMots(Titre o) { apercu.Pause(); bool ok = e.CouperMots(o); Tout(); Dire(ok ? "Passage coupé dans la vidéo" : "Impossible de couper : il ne resterait rien"); }
    /// Des centaines de lignes : seules celles qu'on voit existent.
    sealed class Lignes(Func<Titre, UIElement> faire) : ItemsControl { protected override DependencyObject GetContainerForItemOverride() => new ContentControl { Focusable = false }; protected override bool IsItemItsOwnContainerOverride(object o) => false; protected override void PrepareContainerForItemOverride(DependencyObject c, object o) => ((ContentControl)c).Content = faire((Titre)o); protected override void ClearContainerForItemOverride(DependencyObject c, object o) => ((ContentControl)c).Content = null; }
    IEnumerable<UIElement> BoiteSous()
    {
        yield return Ui.H("Sous-titres automatiques", haut: false); vxDit = null; vxJauge = null;
        if (vxStop != null) { yield return vxDit = Ui.P(vxTexte); AutomationProperties.SetLiveSetting(vxDit, AutomationLiveSetting.Polite); yield return vxJauge = Ui.Nom(new ProgressBar { Maximum = 100, Value = vxPart, Margin = new(0, 0, 0, 12) }, "Avancement"); yield return Ui.Bts(Ui.Btn("Arrêter", () => vxStop?.Cancel())); yield break; }
        var l = e.Subs; var m = SousTitreur.Modeles.First(x => x.Id == vxModele);
        if (l.Count == 0 || vxRefaire)
        {
            yield return Ui.P("Une IA gratuite écrit ce que tu dis, directement sur ton PC : ta vidéo n'est pas envoyée sur internet. Fais-les en dernier, une fois les coupes finies.");
            yield return Etiquette("Qualité", Liste("Qualité", SousTitreur.Modeles.Select(x => (x.Id, x.Nom + (x.Pret ? " (installé)" : $", {x.Mo} Mo à télécharger"))), vxModele, k => { vxModele = k; GarderChoixVoix(); Panneau(); })); yield return Etiquette("Langue parlée", Liste("Langue parlée", SousTitreur.Langues, vxLangue, k => { vxLangue = k; GarderChoixVoix(); }));
            var b = new List<UIElement> { Ui.Btn(m.Pret ? "Créer les sous-titres" : "Télécharger et créer", async () => await CreerSousTitres(), "Fort") }; if (vxRefaire && l.Count > 0) b.Add(Ui.Btn("Retour", () => { vxRefaire = false; Panneau(); })); if (m.Pret) b.Add(Ui.Btn("Désinstaller cette IA", () => { try { File.Delete(m.Chemin); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Dire("Impossible de l'enlever pour l'instant"); } Panneau(); })); yield return Ui.Bts(b); if (l.Count == 0) yield break;
        }
        var u = e.S.Sub; yield return Ui.Bts(new[] { ("surligne", "Surligné"), ("boite", "Boîte"), ("mot", "Mot par mot"), ("simple", "Simple") }.Select(s => Act(s.Item2, () => u.Style = s.Item1, u.Style == s.Item1))); yield return Pastilles(u.Color, c => u.Color = c, true);
        yield return Ui.Bts(Act("Quelques mots", () => e.Regrouper(false), !u.Long), Act("Phrases", () => e.Regrouper(true), u.Long), Act("MAJUSCULES", () => u.Maj = !u.Maj, u.Maj)); yield return Regle("Taille", () => u.Size, v => u.Size = v, .4, 2, .05); yield return Regle("Hauteur", () => u.Y, v => u.Y = v, .05, .95, .01); yield return Ui.P("Corrige un mot en tapant. Les ciseaux coupent aussi ce passage dans la vidéo.");
        yield return Ui.Nom(new Lignes(o =>
        {
            var d = new DockPanel { Margin = new(0, 0, 4, 6) }; ButtonBase B(object c, string n, Action f, double w, Dock ou) { var b = Ui.Btn(c, f, "Outil", nom: n); b.ToolTip = n; b.Width = w; b.MinHeight = 38; b.Padding = new(0); b.Background = System.Windows.Media.Brushes.Transparent; DockPanel.SetDock(b, ou); return b; } var tc = TimeSpan.FromSeconds(o.T);
            d.Children.Add(B(new TextBlock { Text = $"{(int)tc.TotalMinutes}:{tc.Seconds:00}", FontSize = 13, Foreground = Ui.C("dim") }, $"Aller à {Edition.Fr(o.T)} secondes", () => Aller(o.T + .05), 46, Dock.Left)); d.Children.Add(B(new TextBlock { Text = "×", FontSize = 20 }, "Enlever ce sous-titre", () => Agir(() => e.S.Texts.RemoveAll(x => x.Id == o.Id)), 32, Dock.Right));
            var ci = Ui.Icone22(Ui.Icone("M6,9 a3,3 0 1 0 0,-6 a3,3 0 1 0 0,6 M6,21 a3,3 0 1 0 0,-6 a3,3 0 1 0 0,6 M20,4 L8.1,15.9 M14.5,14.5 L20,20 M8.1,8.1 L12,12")); ci.Width = ci.Height = 19; d.Children.Add(B(ci, "Couper ce passage de la vidéo", () => CouperMots(o), 34, Dock.Right)); d.Children.Add(Ligne(o)); return d;
        }) { Style = (Style)Ui.Style["Lignes"], ItemsSource = l, MaxHeight = 420, Margin = new(0, 0, 0, 12) }, "Sous-titres");
        yield return Ui.Bts(Ui.Btn("Refaire", () => { vxRefaire = true; corps.ScrollToTop(); Panneau(); }), Ui.Btn("Enregistrer en .srt", () => Ecrire("Sous-titres|*.srt", "sous-titres.srt", e.Srt())), Act("Tout enlever", () => e.S.Texts.RemoveAll(x => x.Mots != null)));
    }
    void Ecrire(string filtre, string nom, string texte) { if (Destination(filtre, nom) is not { } f) return; try { File.WriteAllText(f, texte); Dire($"Enregistré : {Path.GetFileName(f)}"); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Dire("Le fichier n'a pas pu être enregistré"); } }

    /* ---------- bibliothèques d'effets ---------- */
    bool ajouteLib; const string FiltreLib = "Bibliothèque d'effets|*.json;*.zapfx";
    internal async Task AjouterLib(Func<Task<string>> lire) { if (occupe) return; occupe = true; try { var m = Bibliotheques.Ajouter(await lire()); ajouteLib = false; Panneau(); apercu.Placer(); Dire(m); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Dire(x.Message); } finally { occupe = false; } }
    UIElement BoiteLib()
    {
        var u = Ui.Nom(new TextBox { Tag = "https://…/effets.json" }, "Lien de la bibliothèque"); var p = Ui.Pile(Ui.P("Une bibliothèque contient seulement des réglages, jamais de programme : elle ne peut rien lancer sur ton PC."),
            Ui.Bts(Ui.Btn("Depuis un fichier", async () => { if (Demander(FiltreLib, false) is [var f]) await AjouterLib(() => Task.FromResult(Bibliotheques.Texte(f))); }, "Fort"), Ui.Btn("Modèle et mode d'emploi", () => Ecrire("Bibliothèque d'effets|*.json", "mes-premiers-effets.json", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "effets", "modele.json"))))), u,
            Ui.Bts(Ui.Btn("Ajouter depuis ce lien", async () => await AjouterLib(() => u.Text.Trim() == "" ? throw new IOException("Colle un lien.") : Reseau.Lien(u.Text.Trim())))), Ui.P("Tu as des effets en vidéo sur fond noir (flammes, fumée, lumières) ? Ajoute-les comme une vidéo « Par-dessus », puis active « Fond noir transparent »."));
        foreach (var b in p.Children.OfType<Flux>().SelectMany(f => f.Children.OfType<ButtonBase>()).Skip(1)) b.Background = Ui.C("hi"); return new Border { Background = Ui.C("up"), CornerRadius = new(14), Padding = new(12), Margin = new(0, 0, 0, 12), Child = p };
    }
    UIElement TitreLib(Bibliotheque l)
    {
        if (l.Id == "zapcut") return Ui.H(l.Nom); var d = new DockPanel { Margin = new(0, 18, 0, 8) }; void B(string n, Action f) { var b = Ui.Btn(n, f, "Outil", nom: $"{n} : {l.Nom}"); b.Margin = new(6, 0, 0, 0); DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); }
        B("Retirer", () => { try { Bibliotheques.Retirer(l.Id); Dire("Bibliothèque retirée. Tes montages gardent leurs effets."); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Dire("Impossible de la retirer pour l'instant"); } Panneau(); }); B("Partager", () => Ecrire("Bibliothèque d'effets|*.json", l.Id + ".json", Bibliotheques.Ecrire(l, true))); var t = Ui.H(l.Nom, haut: false); t.Margin = new(0); d.Children.Add(t); return d;
    }

    /* ---------- l'IA de la personne ---------- */
    CancellationTokenSource? arret; bool autre; string colle = ""; object? marque; readonly Dictionary<string, byte[]> planches = []; internal Action<string> Copier = Clipboard.SetText; internal Action<string> Ouvrir = u => Process.Start(new ProcessStartInfo(u) { UseShellExecute = true });
    IEnumerable<UIElement> ChoixIA()
    {
        bool libre = travail == ""; var b = new List<UIElement> { Ui.Btn("Monter avec mon IA", async () => { if (Ia.Etat.Prete) await Monter(phrase, true); else OuvrirReglages(); }, "Fort").Si(libre), Ui.Btn("Monter sans IA", async () => await Monter(phrase)).Si(libre), Ui.Btn("Autre IA", () => { autre = !autre; Panneau(); }, appuye: autre).Si(libre) }; if (arret != null) b.Add(Ui.Btn("Arrêter", () => arret?.Cancel())); yield return Ui.Bts(b);
        if (autre)
        {
            yield return Ui.P("1. Copie la demande et colle-la dans ChatGPT, Gemini ou une autre IA. 2. Colle sa réponse ici."); var t = Ui.Nom(new TextBox { Text = colle, Tag = "Colle ici la réponse de ton IA", TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, MinHeight = 69, MaxHeight = 160, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, "Réponse de ton IA"); t.TextChanged += (_, _) => colle = t.Text; yield return t;
            yield return Ui.Bts(Ui.Btn("Copier la demande", async () => await CopierDemande()).Si(libre), Ui.Btn("Monter avec cette réponse", async () => { if (Ia.Reponse(colle) is not { } r) { note = "Cette réponse n'est pas au bon format. Recopie-la en entier."; Panneau(); return; } await Travailler(async _ => await Executer(r.actes, r.note)); }, "Fort").Si(libre));
        }
        var dit = Ui.P(travail != "" ? travail : note != "" ? note : Ia.Etat.Prete ? "« Mon IA » utilise ta clé. Elle reçoit ta phrase, le contenu de ton montage (textes et sous-titres compris) et quelques images de tes vidéos." : "Pour « Mon IA », ajoute d'abord ta clé (certaines sont gratuites). Sinon, monte sans IA."); AutomationProperties.SetLiveSetting(dit, AutomationLiveSetting.Polite); yield return dit;
        if (libre && marque != null && e.Repere == marque) yield return Ui.Bts(Ui.Btn("Revenir en arrière", () => { Sauter(e.Annuler); marque = null; note = "C'est annulé : ton montage est comme avant."; Panneau(); }));
    }
    /// Un travail long, qu'on peut arrêter avant qu'il touche au montage.
    async Task Travailler(Func<CancellationToken, Task> f)
    {
        if (travail != "") return; if (e.S.Clips.Count == 0) { Dire("Ajoute d'abord une vidéo"); return; } apercu.Pause(); note = ""; marque = null; travail = "Je regarde tes vidéos…"; arret = new(); Panneau();
        try { await f(arret.Token); } catch (OperationCanceledException) { note = "Arrêté. Ton montage n'a pas changé."; } catch (Exception x) when (x is IOException or KeyNotFoundException) { note = x is IOException && x.Message.Length > 0 ? x.Message : "Une vidéo n'a pas pu être lue."; } finally { travail = ""; arret = null; if (IsLoaded) Tout(); }
    }
    Dictionary<string, List<(double, double)>> Vus() => e.P.Src.Keys.Where(k => regardes.ContainsKey(Cle(k))).ToDictionary(k => k, k => regardes[Cle(k)]);
    async Task DemanderIA(string q, CancellationToken stop)
    {
        var p = e.P; foreach (var k in e.Utilises) await Regarder(k, stop); if (e.P != p) return; travail = "L'IA fait le montage…"; Panneau(); var vues = e.Utilises.Take(6).ToList(); var r = Ia.Reponse(await Ia.Demander(e.Demande(q, vues, Vus()), [.. vues.Select(k => planches[Cle(k)])], stop)) ?? throw new IOException("L'IA a mal répondu. Réessaie ou change de modèle."); if (e.P == p) await Executer(r.actes, r.note, stop);
    }
    /// Exécute les actions d'une IA. Tout s'annule d'un coup, sous-titres compris.
    async Task Executer(List<JsonElement> actes, string dit, CancellationToken stop = default)
    {
        bool A(string op) => actes.Any(a => a.Champ("op").Texte() == op); var p = e.P; if (A("silences")) { travail = "J'écoute la vidéo…"; Panneau(); var ks = e.Utilises.Concat(actes.SelectMany(a => a.Champ("clips").Liste()).Select(c => c.Champ("src").Texte()).OfType<string>()).Distinct().Where(k => p.Src.TryGetValue(k, out var s) && s.Genre == "video").ToList(); foreach (var k in ks) await Entendre(k); stop.ThrowIfCancellationRequested(); e.Ecoutes = ks.ToDictionary(k => k, k => entendus[Cle(k)]); }
        if (e.P != p) return; apercu.Pause(); var avant = e.Repere; note = e.Finir(actes, dit); zoom = 0; if (e.Repere == avant) return; marque = e.Repere; if (!A("subtitles")) return; var m = SousTitreur.Modeles.First(x => x.Id == vxModele);
        if (!SousTitreur.Present || !m.Pret) { note += " Pour les sous-titres, va dans l'onglet Texte : il faut d'abord télécharger leur IA."; return; } travail = "J'écris les sous-titres…"; using (stop.Register(() => vxStop?.Cancel())) note += " " + await SousTitres(true);
    }
    async Task CopierDemande()
    {
        if (phrase.Trim() == "") { note = "Écris ta demande en haut."; Panneau(); return; } string? q = null; await Travailler(async stop => { foreach (var k in e.Utilises) await Regarder(k, stop); q = e.Demande(phrase.Trim(), null, Vus()); }); if (q == null) return;
        try { Copier(q); Dire("Demande copiée"); } catch (ExternalException) { colle = q; Panneau(); Dire("Copie le texte affiché, puis remplace-le par la réponse"); }
    }

    /* ---------- réglages ---------- */
    Action<MiseAJour.Etat>? voirMaj; string annoncee = "";
    /// Affiche l'état des mises à jour, dans les réglages et sur leur bouton.
    void SuivreMaj(MiseAJour.Etat m) => Dispatcher.BeginInvoke(() =>
    {
        voirMaj?.Invoke(m); bool neuf = m.Etape is "dispo" or "prete"; pastille.Visibility = neuf ? Visibility.Visible : Visibility.Collapsed; AutomationProperties.SetHelpText(reglages, neuf ? "Mise à jour disponible" : ""); if (m.Etape == "dispo" && annoncee != m.Suivante && voirMaj == null) { annoncee = m.Suivante; Dire($"Zapcut {m.Suivante} est disponible, dans les réglages"); }
    });
    /// Cherche une mise à jour peu après le démarrage. seul : pour l'essai de l'installateur, tout s'enchaîne sans clic.
    internal async void SurveillerMaj(bool seul)
    {
        MiseAJour.Demarrer(); MiseAJour.Change += SuivreMaj; Closed += (_, _) => MiseAJour.Change -= SuivreMaj; if (seul) { await MiseAJour.Chercher(); await MiseAJour.Telecharger(); await InstallerMaj(); if (IsLoaded) { Console.WriteLine($"{MiseAJour.Ou}"); Environment.ExitCode = 3; Close(); } } else if (MiseAJour.Auto) { await Task.Delay(4000); if (IsLoaded) await MiseAJour.Chercher(); }
    }
    internal async Task InstallerMaj() { apercu.Pause(); vxStop?.Cancel(); arret?.Cancel(); Sauver(); if (await MiseAJour.Installer()) Close(); }
    internal void OuvrirReglages()
    {
        apercu.Pause(); var (ia, modele, prete) = Ia.Etat; if (ia == "") ia = "anthropic"; bool trouve = false; var travaille = new CancellationTokenSource(); TextBlock P(string t = "") => new() { Text = t, Foreground = Ui.C("dim"), FontSize = 15, TextWrapping = TextWrapping.Wrap, Margin = new(0, 0, 0, 14), LineHeight = 21 };
        var dit = P(prete ? $"Modèle actuel : {modele}" : ""); AutomationProperties.SetLiveSetting(dit, AutomationLiveSetting.Polite); var info = P(); string vide = prete ? "Clé déjà enregistrée" : "Colle ta clé ici"; var cle = Ui.Nom(new PasswordBox { Tag = vide }, "Clé API"); var choix = new ContentControl { Focusable = false }; ComboBox? modeles = null; ButtonBase ok = null!, efface = null!;
        void Fermer() { voirMaj = null; travaille.Cancel(); cle.Clear(); FermerVoile(); Panneau(); } void Info() { var o = Ia.Offres.First(x => x.Id == ia); info.Text = o.Prix + " Avec une offre gratuite, le fournisseur peut réutiliser ce que tu envoies : évite pour une vidéo confidentielle."; } void Texte(string t) { ((TextBlock)ok.Content).Text = t; Ui.Nom(ok, t); } void Zero() { trouve = false; choix.Content = null; Texte("Vérifier la clé"); dit.Text = ""; Info(); }
        ok = Ui.Btn("Vérifier la clé", async () =>
        {
            ok.IsEnabled = false; try
            {
                if (!trouve) { var (p, k) = (ia, cle.Password); dit.Text = "Vérification…"; var l = await Ia.Modeles(p, k, travaille.Token); if (p != ia || k != cle.Password) return; if (l.Count == 0) throw new IOException("Aucun modèle disponible avec cette clé."); modeles = Liste("Modèle", l, p == Ia.Etat.Ia ? Ia.Etat.Modele : "", _ => { }); choix.Content = Etiquette("Modèle", modeles); trouve = true; Texte("Enregistrer"); dit.Text = "Clé acceptée. Choisis un modèle."; }
                else { Ia.Garder(ia, cle.Password, (string)modeles!.SelectedValue); Fermer(); Dire("IA enregistrée"); }
            }
            catch (OperationCanceledException) { } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { dit.Text = x.Message; } finally { ok.IsEnabled = true; }
        }, "Fort"); efface = Ui.Btn("Effacer la clé", () => { try { Ia.Effacer(); efface!.Visibility = Visibility.Collapsed; cle.Clear(); cle.Tag = vide = "Colle ta clé ici"; Zero(); dit.Text = "Clé effacée de ce PC."; } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { dit.Text = "La clé n'a pas pu être effacée. Réessaie."; } }); efface.Visibility = prete ? Visibility.Visible : Visibility.Collapsed; cle.PasswordChanged += (_, _) => { cle.Tag = cle.SecurePassword.Length > 0 ? "" : vide; if (voile.Visibility == Visibility.Visible) Zero(); };
        var fermer = Ui.Btn("Fermer", Fermer); var lien = Ui.Btn("Créer une clé", () => Ouvrir(Ia.Offres.First(o => o.Id == ia).Page)); foreach (var b in new[] { fermer, lien, efface }) b.Background = Ui.C("hi"); Info(); var quoi = Liste("IA", Ia.Offres.Select(o => (o.Id, o.Nom)), ia, k => { ia = k; Zero(); }); static TextBlock H(string t) => new() { Text = t, FontSize = 22, FontWeight = FontWeights.Bold, Margin = new(0, 0, 0, 8) }; static UIElement Trait() => new Border { Height = 1, Background = Ui.C("hi"), Margin = new(0, 6, 0, 18) };
        /* Mises à jour */
        var ditMaj = P(); AutomationProperties.SetLiveSetting(ditMaj, AutomationLiveSetting.Polite); var jauge = Ui.Nom(new ProgressBar { Maximum = 100, Margin = new(0, 0, 0, 12) }, "Avancement de la mise à jour"); ButtonBase agir = null!, auto = null!; agir = Ui.Btn("Chercher une mise à jour", async () => { switch (MiseAJour.Ou.Etape) { case "dispo": await MiseAJour.Telecharger(); break; case "prete": await InstallerMaj(); break; default: await MiseAJour.Chercher(); break; } }, "Fort"); auto = Ui.Btn("Vérifier au démarrage", () => { MiseAJour.Auto = !MiseAJour.Auto; ((ToggleButton)auto).IsChecked = MiseAJour.Auto; }, appuye: MiseAJour.Auto);
        void VoirMaj(MiseAJour.Etat m) { var v = $"Tu as la version {m.Version}."; ditMaj.Text = m.Etape switch { "off" or "erreur" => $"{v} {m.Message}", "cherche" => "Recherche en cours…", "derniere" => $"{v} C'est la plus récente.", "dispo" => $"La version {m.Suivante} est disponible. {v}", "telecharge" => $"Téléchargement de la version {m.Suivante} : {m.Pour} %", "prete" => $"La version {m.Suivante} est prête. Zapcut va se fermer, s'installer et se rouvrir avec ton montage.", _ => v }; jauge.Visibility = m.Etape == "telecharge" ? Visibility.Visible : Visibility.Collapsed; jauge.Value = m.Pour; var n = m.Etape switch { "dispo" => "Télécharger", "prete" => "Installer et redémarrer", _ => "Chercher une mise à jour" }; ((TextBlock)agir.Content).Text = n; Ui.Nom(agir, n); agir.IsEnabled = m.Etape is not ("off" or "cherche" or "telecharge"); }
        voirMaj = VoirMaj; VoirMaj(MiseAJour.Ou); auto.Background = Ui.C("hi"); var maj = Ui.Pile(ditMaj, jauge, Ui.Bts(agir, auto));
        var pile = Ui.Pile(H("Mises à jour"), maj, Trait(), H("Ton IA"), P("Facultatif. Utilise ta propre clé : elle est chiffrée sur ce PC. Quand tu cliques sur « Monter avec mon IA », ta phrase, le contenu de ton montage et quelques images de tes vidéos sont envoyés au fournisseur choisi."), Etiquette("IA", quoi), Etiquette("Clé API", cle), info, choix, dit, Ui.Bts(ok, lien, efface), Trait(), Ui.Bts(fermer));
        Voile(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(20), Content = new Border { Background = Ui.C("up"), CornerRadius = new(20), Padding = new(22), Width = Math.Min(460, ActualWidth - 70), Child = pile } }, "#e6051719", fermer);
    }
}
