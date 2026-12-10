using System.IO.Compression;
using System.Text;

namespace RunesOfMods.Nucleo.Juego;

/// <summary>
/// Iconos de los objetos del juego (pestaña Tienda). El juego los guarda como .dds sueltos en Resource\interface\icons;
/// aquí se leen (sin tocarlos), se pasan a PNG y se guardan en una caché propia (datos\iconos) para que la ventana los muestre.
/// No abre los .fdb: lo que no está suelto simplemente no tiene icono y la pantalla pone el general.
/// </summary>
public sealed class IconosJuego(Func<string> carpetaJuego, string carpetaCache)
{
    private const int MaximoBytes = 4 * 1024 * 1024;

    /// <summary>
    /// El texto «interface/icons/item_potion_020_006» que trae ImageObjectDB, ya como «data:image/png;base64,…».
    /// Null si el nombre no es de una carpeta del juego, el archivo no está o no se sabe leer.
    /// </summary>
    public string? DataUrl(string? campo)
    {
        var png = Png(campo);
        return png is null ? null : "data:image/png;base64," + Convert.ToBase64String(png);
    }

    public byte[]? Png(string? campo)
    {
        var nombre = NombreSeguro(campo);
        if (nombre is null) return null;
        var cache = Path.Combine(carpetaCache, nombre.Replace('/', '_') + ".png");
        try
        {
            if (File.Exists(cache)) return File.ReadAllBytes(cache);
            var origen = Path.Combine(carpetaJuego(), "Resource", nombre.Replace('/', Path.DirectorySeparatorChar) + ".dds");
            var info = new FileInfo(origen);
            if (!info.Exists || info.Length is < 128 or > MaximoBytes) return null;
            var png = Dds.APng(File.ReadAllBytes(origen));
            if (png is null) return null;
            Directory.CreateDirectory(carpetaCache);
            File.WriteAllBytes(cache, png);
            return png;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Solo «interface/…» con letras, números, guion, punto y guion bajo; sin «..». Lo demás no se lee.</summary>
    public static string? NombreSeguro(string? campo)
    {
        if (string.IsNullOrWhiteSpace(campo)) return null;
        var n = campo.Trim().Replace('\\', '/');
        if (n.EndsWith(".dds", StringComparison.OrdinalIgnoreCase)) n = n[..^4];
        if (!n.StartsWith("interface/", StringComparison.OrdinalIgnoreCase) || n.Contains("..") || n.Length > 200) return null;
        foreach (var c in n)
            if (!(char.IsAsciiLetterOrDigit(c) || c is '/' or '_' or '-' or '.' or '#' or ' ')) return null;
        return n;
    }
}

/// <summary>Lector mínimo de .dds (sin MIP) y escritor de PNG. Sirve a los iconos del juego: 32 bits y DXT1/3/5.</summary>
public static class Dds
{
    /// <summary>PNG RGBA del .dds, o null si el formato no es de los que se leen.</summary>
    public static byte[]? APng(byte[] d)
    {
        var px = Leer(d, out int ancho, out int alto);
        return px is null ? null : CodificarPng(px, ancho, alto);
    }

    /// <summary>Pixeles RGBA (4 bytes por pixel, fila por fila) o null.</summary>
    public static byte[]? Leer(byte[] d, out int ancho, out int alto)
    {
        ancho = alto = 0;
        if (d.Length < 128 || d[0] != 'D' || d[1] != 'D' || d[2] != 'S' || d[3] != ' ') return null;
        alto = (int)U32(d, 12);
        ancho = (int)U32(d, 16);
        if (ancho is < 1 or > 1024 || alto is < 1 or > 1024) return null;
        uint banderas = U32(d, 80), cuatro = U32(d, 84);
        var salida = new byte[ancho * alto * 4];

        if ((banderas & 0x4) != 0)   // comprimido (FourCC)
        {
            string fcc = Encoding.ASCII.GetString(d, 84, 4);
            int bloque = fcc == "DXT1" ? 8 : fcc is "DXT3" or "DXT5" ? 16 : 0;
            if (bloque == 0) return null;
            int bw = (ancho + 3) / 4, bh = (alto + 3) / 4;
            if (d.Length < 128 + bw * bh * bloque) return null;
            int p = 128;
            for (int by = 0; by < bh; by++)
                for (int bx = 0; bx < bw; bx++, p += bloque)
                {
                    var alfas = new byte[16];
                    Array.Fill(alfas, (byte)255);
                    if (fcc == "DXT3")
                        for (int i = 0; i < 16; i++) alfas[i] = (byte)(((d[p + i / 2] >> (4 * (i & 1))) & 0xF) * 17);
                    else if (fcc == "DXT5") AlfasDxt5(d, p, alfas);
                    int c = fcc == "DXT1" ? p : p + 8;
                    var cols = Colores(d, c, fcc == "DXT1");
                    uint bits = U32(d, c + 4);
                    for (int i = 0; i < 16; i++)
                    {
                        int x = bx * 4 + (i & 3), y = by * 4 + (i >> 2);
                        if (x >= ancho || y >= alto) continue;
                        var k = cols[(bits >> (2 * i)) & 3];
                        int o = (y * ancho + x) * 4;
                        salida[o] = k.R; salida[o + 1] = k.G; salida[o + 2] = k.B;
                        salida[o + 3] = fcc == "DXT1" ? k.A : alfas[i];
                    }
                }
            return salida;
        }

        // Sin comprimir: 24 o 32 bits con máscaras de 8 bits por canal.
        int bits8 = (int)U32(d, 88);
        if (bits8 is not (24 or 32) || (banderas & 0x40) == 0 && (banderas & 0x2) == 0) return null;
        uint mr = U32(d, 92), mg = U32(d, 96), mb = U32(d, 100), ma = (banderas & 0x1) != 0 ? U32(d, 104) : 0;
        int bytes = bits8 / 8;
        if (d.Length < 128 + ancho * alto * bytes) return null;
        int sr = Desplazamiento(mr), sg = Desplazamiento(mg), sb = Desplazamiento(mb), sa = Desplazamiento(ma);
        for (int i = 0; i < ancho * alto; i++)
        {
            uint v = d[128 + i * bytes];
            for (int j = 1; j < bytes; j++) v |= (uint)d[128 + i * bytes + j] << (8 * j);
            salida[i * 4] = (byte)((v & mr) >> sr);
            salida[i * 4 + 1] = (byte)((v & mg) >> sg);
            salida[i * 4 + 2] = (byte)((v & mb) >> sb);
            salida[i * 4 + 3] = ma == 0 ? (byte)255 : (byte)((v & ma) >> sa);
        }
        _ = cuatro;
        return salida;
    }

    private static int Desplazamiento(uint mascara)
    {
        if (mascara == 0) return 0;
        int s = 0;
        while ((mascara & 1) == 0) { mascara >>= 1; s++; }
        return s;
    }

    private static uint U32(byte[] d, int i) => (uint)(d[i] | d[i + 1] << 8 | d[i + 2] << 16 | d[i + 3] << 24);

    private static (byte R, byte G, byte B, byte A)[] Colores(byte[] d, int i, bool dxt1)
    {
        ushort c0 = (ushort)(d[i] | d[i + 1] << 8), c1 = (ushort)(d[i + 2] | d[i + 3] << 8);
        var a = Rgb565(c0); var b = Rgb565(c1);
        var r = new (byte, byte, byte, byte)[4];
        r[0] = (a.R, a.G, a.B, 255);
        r[1] = (b.R, b.G, b.B, 255);
        if (!dxt1 || c0 > c1)
        {
            r[2] = ((byte)((2 * a.R + b.R) / 3), (byte)((2 * a.G + b.G) / 3), (byte)((2 * a.B + b.B) / 3), 255);
            r[3] = ((byte)((a.R + 2 * b.R) / 3), (byte)((a.G + 2 * b.G) / 3), (byte)((a.B + 2 * b.B) / 3), 255);
        }
        else
        {
            r[2] = ((byte)((a.R + b.R) / 2), (byte)((a.G + b.G) / 2), (byte)((a.B + b.B) / 2), 255);
            r[3] = (0, 0, 0, 0);
        }
        return r;
    }

    private static (byte R, byte G, byte B) Rgb565(ushort c) =>
        ((byte)((c >> 11 & 31) * 255 / 31), (byte)((c >> 5 & 63) * 255 / 63), (byte)((c & 31) * 255 / 31));

    private static void AlfasDxt5(byte[] d, int p, byte[] alfas)
    {
        int a0 = d[p], a1 = d[p + 1];
        var tabla = new int[8];
        tabla[0] = a0; tabla[1] = a1;
        if (a0 > a1) for (int i = 1; i <= 6; i++) tabla[i + 1] = ((7 - i) * a0 + i * a1) / 7;
        else { for (int i = 1; i <= 4; i++) tabla[i + 1] = ((5 - i) * a0 + i * a1) / 5; tabla[6] = 0; tabla[7] = 255; }
        ulong bits = 0;
        for (int i = 0; i < 6; i++) bits |= (ulong)d[p + 2 + i] << (8 * i);
        for (int i = 0; i < 16; i++) alfas[i] = (byte)tabla[(bits >> (3 * i)) & 7];
    }

    // ───────────── PNG ─────────────

    public static byte[] CodificarPng(byte[] rgba, int ancho, int alto)
    {
        using var datos = new MemoryStream();
        using (var z = new ZLibStream(datos, CompressionLevel.Optimal, leaveOpen: true))
        {
            for (int y = 0; y < alto; y++)
            {
                z.WriteByte(0);   // sin filtro
                z.Write(rgba, y * ancho * 4, ancho * 4);
            }
        }
        using var png = new MemoryStream();
        png.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        var ihdr = new byte[13];
        Escribir32(ihdr, 0, ancho); Escribir32(ihdr, 4, alto);
        ihdr[8] = 8; ihdr[9] = 6;   // 8 bits, RGBA
        Trozo(png, "IHDR", ihdr);
        Trozo(png, "IDAT", datos.ToArray());
        Trozo(png, "IEND", []);
        return png.ToArray();
    }

    private static void Escribir32(byte[] b, int i, int v)
    {
        b[i] = (byte)(v >> 24); b[i + 1] = (byte)(v >> 16); b[i + 2] = (byte)(v >> 8); b[i + 3] = (byte)v;
    }

    private static void Trozo(Stream s, string tipo, byte[] datos)
    {
        var largo = new byte[4];
        Escribir32(largo, 0, datos.Length);
        s.Write(largo);
        var cuerpo = new byte[4 + datos.Length];
        Encoding.ASCII.GetBytes(tipo).CopyTo(cuerpo, 0);
        datos.CopyTo(cuerpo, 4);
        s.Write(cuerpo);
        var crc = new byte[4];
        Escribir32(crc, 0, (int)Crc32(cuerpo));
        s.Write(crc);
    }

    private static readonly uint[] TablaCrc = Enumerable.Range(0, 256).Select(n =>
    {
        uint c = (uint)n;
        for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
        return c;
    }).ToArray();

    private static uint Crc32(byte[] b)
    {
        uint c = 0xFFFFFFFF;
        foreach (var x in b) c = TablaCrc[(c ^ x) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFF;
    }
}
