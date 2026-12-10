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
}
