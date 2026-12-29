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
    /* Quatre octets par point : d'abord la lumière (W x H), puis les couleurs, une pour quatre points. C'est le format NV12 attendu par les encodeurs. */
    static readonly SKRuntimeEffect Effet = SKRuntimeEffect.CreateShader("""
        uniform shader im; uniform float H;
        half lu(float x, float y) { return dot(im.eval(float2(x + .5, y + .5)).rgb, half3(.182586, .614231, .062007)) + .062745; }
        half4 main(float2 p) {
            float x = floor(p.x) * 4, y = floor(p.y);
            if (y < H) return half4(lu(x, y), lu(x + 1, y), lu(x + 2, y), lu(x + 3, y));
            y = (y - H) * 2 + 1; half3 a = im.eval(float2(x + 1, y)).rgb, b = im.eval(float2(x + 3, y)).rgb, u = half3(-.100644, -.338572, .439216), v = half3(.439216, -.398942, -.040274);
            return half4(dot(a, u), dot(a, v), dot(b, u), dot(b, v)) + .501961;
        }
        """, out var err) ?? throw new InvalidOperationException(err);
    /// Largeur envoyée à l'encodeur : un multiple de 4, à recadrer s'il dépasse.
    public static int Large(int w) => (w + 3) / 4 * 4;
    readonly Queue<SKSurface> nv = new(), libres = new(); SKPaint? encre; SKImageInfo Nv => new(Large(info.Width) / 4, info.Height * 3 / 2, SKColorType.Rgba8888, SKAlphaType.Premul);
    /// L'image en NV12 (BT.709), convertie par la carte graphique : 2,7 fois moins à relire que l'image entière.
    /// Lance la conversion sans l'attendre : pendant ce temps, on dessine l'image suivante. Relire() rend les images dans l'ordre.
    public void Convertir()
    {
        var c = libres.Count > 0 ? libres.Dequeue() : ctx != null ? SKSurface.Create(ctx, true, Nv) : SKSurface.Create(Nv); encre ??= new() { BlendMode = SKBlendMode.Src };
        using var im = s.Snapshot(); using var t = im.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, Cx.Lisse); using var u = new SKRuntimeEffectUniforms(Effet) { ["H"] = (float)info.Height }; using var e = new SKRuntimeEffectChildren(Effet) { ["im"] = t }; using var sh = Effet.ToShader(u, e);
        encre.Shader = sh; c.Canvas.DrawPaint(encre); encre.Shader = null; ctx?.Flush(); nv.Enqueue(c);
    }
    public unsafe void Relire(byte[] sortie) { var c = nv.Dequeue(); libres.Enqueue(c); fixed (byte* o = sortie) if (!c.ReadPixels(Nv, (nint)o, Nv.RowBytes, 0, 0)) throw new System.IO.IOException("La carte graphique n'a pas rendu l'image."); }
    public void Dispose() { Prendre(); foreach (var c in nv.Concat(libres)) c.Dispose(); encre?.Dispose(); Dessin.Dispose(); s.Dispose(); ctx?.Dispose(); gl?.Dispose(); sortie.Dispose(); }
}
