using System.IO.Compression;
using System.Text;

namespace RunesOfMods.Nucleo.Juego;

/// <summary>
/// Lee solo el índice (los nombres) de un paquete .fdb del juego, sin abrir ni descomprimir nada. Formato según
/// cFilePackage.cpp: magia y cuántos (2 × 4 bytes), una cabecera de 16 bytes por archivo, el largo de cada nombre (4 bytes
/// cada uno), el tamaño del texto (4 bytes) y los nombres separados por un cero. Si algo no cuadra, devuelve la lista vacía.
/// </summary>
public static class Fdb
{
    private const int MaximoDeArchivos = 2_000_000;

    public static IReadOnlyList<string> Nombres(string ruta)
    {
        try
        {
            if (!File.Exists(ruta)) return [];
            using var f = File.OpenRead(ruta);
            using var r = new BinaryReader(f);
            r.ReadUInt32();
            var cuantos = r.ReadInt32();
            if (cuantos is <= 0 or > MaximoDeArchivos) return [];
            f.Seek(16L * cuantos, SeekOrigin.Current);
            var largos = new int[cuantos];
            for (int i = 0; i < cuantos; i++) largos[i] = r.ReadInt32();
            var total = r.ReadInt32();
            if (total <= 0 || total > f.Length - f.Position) return [];
            var texto = r.ReadBytes(total);
            var lista = new List<string>(cuantos);
            int pos = 0;
            var latin = Encoding.Latin1;
            for (int i = 0; i < cuantos; i++)
            {
                if (largos[i] < 0 || pos + largos[i] > texto.Length) return [];
                lista.Add(latin.GetString(texto, pos, largos[i]));
                pos += largos[i] + 1;
            }
            return lista;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or EndOfStreamException) { return []; }
    }

    /// <summary>
    /// El contenido de un archivo del paquete, o null si no está o no se entiende. Sirve para archivos chicos de texto: solo los
    /// guardados tal cual (formato 0) o con zlib (3). Cabecera según cFileObj.cpp: tamaño, tipo, formato, largo real, largo guardado, fecha y nombre.
    /// </summary>
    public static byte[]? Extraer(string ruta, string nombre)
    {
        try
        {
            var nombres = Nombres(ruta);
            int i = -1;
            for (int k = 0; k < nombres.Count && i < 0; k++) if (nombres[k].Equals(nombre, StringComparison.OrdinalIgnoreCase)) i = k;
            if (i < 0) return null;
            using var f = File.OpenRead(ruta);
            using var r = new BinaryReader(f);
            f.Seek(8 + 16L * i + 12, SeekOrigin.Begin);
            f.Seek(r.ReadUInt32(), SeekOrigin.Begin);
            r.ReadInt32();
            r.ReadUInt32();
            var formato = r.ReadUInt32();
            int real = r.ReadInt32(), guardado = r.ReadInt32();
            r.ReadUInt64();
            int largoNombre = r.ReadInt32();
            if (largoNombre is < 0 or > 1024 || real is < 0 or > MaximoExtraer || guardado is < 0 or > MaximoExtraer) return null;
            f.Seek(largoNombre, SeekOrigin.Current);
            if (formato == 0) { var d = r.ReadBytes(real); return d.Length == real ? d : null; }
            if (formato != 3) return null;
            using var z = new ZLibStream(new MemoryStream(r.ReadBytes(guardado)), CompressionMode.Decompress);
            using var salida = new MemoryStream();
            z.CopyTo(salida);
            return salida.Length == real ? salida.ToArray() : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { return null; }
    }

    private const int MaximoExtraer = 1_000_000;
}
