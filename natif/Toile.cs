using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using SkiaSharp;
namespace Zapcut;

/// Surface de dessin de l'export : la carte graphique si elle marche, sinon le processeur. À créer et utiliser sur un seul fil.
public sealed class Toile : IDisposable
{
    readonly NativeWindow? gl; readonly GRContext? ctx; readonly SKSurface s; readonly SKImageInfo info; readonly SKBitmap sortie;
    public bool Carte => ctx != null; public Cx Dessin { get; }
    public Toile(int W, int H, bool carte = true)
    {
        info = new(W, H, SKColorType.Bgra8888, SKAlphaType.Premul); sortie = new(info); SKSurface? g = null;
        if (carte)
            try
            {
                GLFWProvider.CheckForMainThread = false; /* l'export a son propre fil */
                gl = new NativeWindow(new NativeWindowSettings { StartVisible = false, StartFocused = false, ClientSize = (1, 1), Profile = ContextProfile.Any, APIVersion = new(3, 3), Flags = ContextFlags.Default });
                gl.Context.MakeCurrent(); using var i = GRGlInterface.Create(); ctx = i == null ? null : GRContext.CreateGl(i); g = ctx == null ? null : SKSurface.Create(ctx, true, info);
            }
            catch (GLFWException) { }
        if (g == null) { ctx?.Dispose(); ctx = null; gl?.Dispose(); gl = null; }
        s = g ?? SKSurface.Create(info); Dessin = new(s);
    }
    /// Redevient la surface active quand plusieurs sont ouvertes.
    public Toile Prendre() { gl?.Context.MakeCurrent(); return this; }
    public ReadOnlySpan<byte> Lire()
    {
        ctx?.Flush(); if (!s.ReadPixels(info, sortie.GetPixels(), sortie.RowBytes, 0, 0)) throw new System.IO.IOException("La carte graphique n'a pas rendu l'image.");
        return sortie.GetPixelSpan();
    }
    public void Dispose() { Prendre(); Dessin.Dispose(); s.Dispose(); ctx?.Dispose(); gl?.Dispose(); sortie.Dispose(); }
}
