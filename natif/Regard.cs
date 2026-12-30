using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace Zapcut;

/// Mode Pro : voir un média, un effet ou un texte avant de le poser, et l'ombre de ce qu'on glisse sur la timeline.
sealed partial class Fenetre
{
    readonly StackPanel actionsRegard = new() { Orientation = Orientation.Horizontal }; readonly TextBlock nomRegard = new() { FontSize = 13, MaxWidth = 260, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 12, 0) }; Border bandeau = null!;
    readonly Border ombre = new() { CornerRadius = new(5), BorderThickness = new(1), BorderBrush = Ui.C("ink"), Opacity = .8, IsHitTestVisible = false, Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };

    void ConstruireRegard()
    {
        bandeau = new() { Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { nomRegard, actionsRegard } }, Background = Ui.C("up"), BorderBrush = Ui.C("ascenseur"), BorderThickness = new(1), CornerRadius = new(8), Padding = new(12, 6, 6, 6), Margin = new(12), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Visibility = Visibility.Collapsed };
        scene.Children.Add(bandeau); apercu.Quitte = () => { bandeau.Visibility = Visibility.Collapsed; position.Visibility = Trois && !grand ? Visibility.Collapsed : Visibility.Visible; vide.Visibility = e.Duree > 0 ? Visibility.Collapsed : Visibility.Visible; Tete(); };
        voies.Children.Add(ombre); void Suivre(DragEventArgs a) { if (a.Data.GetData("zapcut") is not string q) return; a.Handled = true; a.Effects = Ombrer(q, a.GetPosition(voies)) ? DragDropEffects.Copy : DragDropEffects.None; }
        voies.DragEnter += (_, a) => Suivre(a); voies.DragOver += (_, a) => Suivre(a); voies.DragLeave += (_, _) => ombre.Visibility = Visibility.Collapsed;
        voies.Drop += (_, a) => { if (a.Data.GetData("zapcut") is not string q) return; a.Handled = true; Lacher(q, a.GetPosition(voies)); };
    }

    /* ---------- voir avant de poser ---------- */
    void Regarder(string nom, Edition x, double de, double a, params (string n, Action f)[] poser)
    {
        nomRegard.Text = "Aperçu : " + nom; nomRegard.ToolTip = nom; actionsRegard.Children.Clear(); foreach (var (n, f) in poser) { var b = Ui.Btn(n, f, actionsRegard.Children.Count == 0 ? "Fort" : "Bouton"); b.MinHeight = 28; b.Padding = new(10, 2, 10, 2); b.Margin = new(0, 0, 6, 0); actionsRegard.Children.Add(b); }
        actionsRegard.Children.Add(Ui.Ic("M6,6 L18,18 M18,6 L6,18", "Fermer l'aperçu", apercu.Quitter, touche: "Échap")); vide.Visibility = Visibility.Collapsed; bandeau.Visibility = position.Visibility = Visibility.Visible; apercu.Regarder(x, de, a);
    }
    void VoirMedia(string k)
    {
        var s = e.P.Src[k]; double L = s.Genre == "image" ? 3 : s.Duree; var p = new Projet(); p.Src[k] = s; if (s.Genre == "audio") p.S.Aud.Add(new() { Src = k, T = 0, Out = L }); else { p.S.Clips.Add(new() { Src = k, Out = L }); p.S.Ratio = s.Forme is > 0 and < .85 ? "9:16" : s.Forme is > 0 and < 1.2 ? "1:1" : "16:9"; }
        Regarder(s.Nom ?? "Média", new() { P = p }, 0, L, s.Genre == "audio" ? [("Poser sur A1", () => PoserMedia(k, "A1"))] : [("Poser sur V1", () => PoserMedia(k, "V1")), ("Poser sur V2", () => PoserMedia(k, "V2"))]);
    }
    void PoserMedia(string k, string piste) => Agir(() => e.Poser(k, piste, e.T));
    /// Le montage tel qu'il serait avec cet effet ou ce texte sous le curseur. Sans vidéo, il est montré sur l'exemple.
    void VoirDessus(string nom, object action, Action poser)
    {
        var x = e.Doubler(); if (x.Duree <= 0) x.S.Clips.Add(new() { Src = "demo", Out = 8 }); int nf = x.S.Fx.Count; x.Appliquer([System.Text.Json.JsonSerializer.SerializeToElement(action)]);
        object o = x.S.Fx.Count > nf ? x.S.Fx[^1] : x.S.Texts[^1]; double t = x.Debut(o); Regarder(nom, x, Math.Max(0, t - .5), Math.Min(x.Duree, t + Edition.Long(o) + .5), ("Poser au curseur", poser));
    }
    double Moment0(double t) => Math.Clamp(t, 0, Math.Max(0, e.Duree - .1));
    void VoirEffet(string k) => VoirDessus(Catalogue.Fx[k].Nom, new { op = "fx", type = k, t = Moment0(e.T) }, () => PoserEffet(k, e.T));
    void VoirTexte(string style, string nom) => VoirDessus(nom, new { op = "text", text = "Ton texte", t = Moment0(e.T), style }, () => NouveauTexte(style));
    void PoserEffet(string k, double t)
    {
        if (e.Duree <= 0) { Dire("Ajoute d'abord une vidéo"); return; } apercu.Pause(); e.Garder(); double ici = Moment0(e.T); e.Appliquer([System.Text.Json.JsonSerializer.SerializeToElement(new { op = "fx", type = k, t = Moment0(t) })]); corps.ScrollToTop(); e.Choisir("fx", e.S.Fx[^1]); e.T = ici; Tout();
    }

    /* ---------- glisser sur la timeline ---------- */
    /// Se glisse vers la timeline ; un double-clic pose au curseur.
    void Glissable(UIElement x, string quoi, Action poser)
    {
        Point? pris = null; x.PreviewMouseLeftButtonDown += (_, a) => { if (a.ClickCount == 2) { a.Handled = true; pris = null; poser(); } else pris = a.GetPosition(x); }; x.PreviewMouseLeftButtonUp += (_, _) => pris = null;
        x.PreviewMouseMove += (_, a) => { if (pris is not { } p || a.LeftButton != MouseButtonState.Pressed || (a.GetPosition(x) - p).Length < 5) return; pris = null; Mouse.Capture(null); DragDrop.DoDragDrop(x, new DataObject("zapcut", quoi), DragDropEffects.Copy); ombre.Visibility = Visibility.Collapsed; };
    }
    /// Où tomberait ce qu'on glisse : la piste, le moment, la durée. quoi : un média, « fx:effet » ou « texte:style ».
    (string piste, double t, double l, string nom)? Cible(string quoi, Point p)
    {
        if (zoom <= 0 || PisteSous(p.Y) is not { } l) return null; double t = e.Accrocher(Math.Max(0, p.X / zoom), null, zoom);
        if (quoi.StartsWith("fx:")) return Catalogue.Fx.TryGetValue(quoi[3..], out var f) ? ("FX", Moment0(t), f.Duree, f.Nom) : null; if (quoi.StartsWith("texte:")) return ("T", Moment0(t), 2, "Ton texte");
        if (!e.P.Src.TryGetValue(quoi, out var s)) return null; var piste = s.Genre == "audio" ? l == "A2" ? "A2" : "A1" : l[0] == 'V' ? l : "V2"; return (piste, piste == "V1" ? e.Coupe(t) : t, s.Genre == "image" ? 3 : s.Duree, s.Nom ?? "");
    }
    internal bool Ombrer(string quoi, Point p)
    {
        if (Cible(quoi, p) is not { } c) { ombre.Visibility = Visibility.Collapsed; return false; } int i = Array.FindIndex(Rangees, r => r.k == c.piste); double y = 0; for (int j = 0; j < i; j++) y += ((Border)fonds.Children[j]).Height; var g = Genres[Rangees[i].genre!];
        ombre.Width = Math.Max(8, c.l * zoom); ombre.Height = Rangees[i].h - 4; ombre.Margin = new(c.t * zoom, y + 3, 0, 0); ombre.Background = g.fond; ombre.Child = new TextBlock { Text = $"{c.nom}  {Graduation.Heure(c.t, true)}", FontSize = 12, Foreground = g.encre, Margin = new(8, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }; ombre.Visibility = Visibility.Visible; return true;
    }
    internal Border Ombre0 => ombre;
    internal void Lacher(string quoi, Point p)
    {
        ombre.Visibility = Visibility.Collapsed; if (Cible(quoi, p) is not { } c) return; if (quoi.StartsWith("fx:")) { PoserEffet(quoi[3..], c.t); return; } if (quoi.StartsWith("texte:")) { NouveauTexte(quoi[6..], c.t); return; }
        phraseOuverte = false; Agir(() => e.Poser(quoi, c.piste, c.t));
    }
}
