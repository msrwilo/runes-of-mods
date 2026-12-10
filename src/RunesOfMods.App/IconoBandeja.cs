using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace RunesOfMods.App;

/// <summary>
/// Icono provisional (brief de diseño): círculo en hueso con un punto de estado.
/// El dibujo definitivo lo da el chat de la guía.
/// </summary>
internal static class IconoBandeja
{
    public static Icon Dibujar(Color punto, int lado = 32)
    {
        using var bmp = new Bitmap(lado, lado);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            float borde = lado * 0.10f;
            using var pluma = new Pen(Colores.Hueso, borde);
            g.DrawEllipse(pluma, borde, borde, lado - 2 * borde - 1, lado - 2 * borde - 1);
            float d = lado * 0.40f;
            using var relleno = new SolidBrush(punto);
            using var contorno = new Pen(Colores.Fondo, lado * 0.06f);
            var caja = new RectangleF(lado - d - 1, lado - d - 1, d, d);
            g.FillEllipse(relleno, caja);
            g.DrawEllipse(contorno, caja);
        }
        IntPtr h = bmp.GetHicon();
        try { return (Icon)Icon.FromHandle(h).Clone(); }
        finally { DestroyIcon(h); }
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);
}
