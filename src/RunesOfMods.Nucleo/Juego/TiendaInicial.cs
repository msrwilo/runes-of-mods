using System.Globalization;
using System.Text;

namespace RunesOfMods.Nucleo.Juego;

/// <summary>Un renglón de la tienda con la que se llena una base vacía.</summary>
public sealed record ArticuloInicial(int Objeto, int Cantidad, int Tipo, int Sub, int Sub2, int Diamantes, int Bonificacion, int Gratis, int DaBonificacion, int Muestra);

/// <summary>
/// La base original trae la tienda sin artículos (23 dic 2026: lo notó la primera persona que la probó). La lista vive en
/// <c>interfaz\datos\tienda-inicial.csv</c>: solo números de objeto, categoría y precio de los que el servidor sí acepta.
/// </summary>
public static class TiendaInicial
{
    public static string Ruta() => Path.Combine(Path.GetDirectoryName(Textos.Actual.Carpeta.TrimEnd('\\', '/'))!, "datos", "tienda-inicial.csv");

    public static IReadOnlyList<ArticuloInicial> Leer(string? ruta = null)
    {
        var lista = new List<ArticuloInicial>();
        try
        {
            foreach (var linea in File.ReadLines(ruta ?? Ruta()).Skip(1))
            {
                var c = linea.Split(',');
                if (c.Length != 10) continue;
                var n = new int[10];
                bool bien = true;
                for (int i = 0; i < 10; i++) bien &= int.TryParse(c[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n[i]);
                if (bien) lista.Add(new(n[0], n[1], n[2], n[3], n[4], n[5], n[6], n[7], n[8], n[9]));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
        return lista;
    }

    /// <summary>Solo números: no hay nada que escapar.</summary>
    public static string Xml(IReadOnlyList<ArticuloInicial> articulos)
    {
        var s = new StringBuilder("<r>");
        for (int i = 0; i < articulos.Count; i++)
        {
            var a = articulos[i];
            s.Append(CultureInfo.InvariantCulture, $"<i n=\"{i}\" o=\"{a.Objeto}\" c=\"{a.Cantidad}\" t=\"{a.Tipo}\" t1=\"{a.Sub}\" t2=\"{a.Sub2}\" d=\"{a.Diamantes}\" b=\"{a.Bonificacion}\" g=\"{a.Gratis}\" r=\"{a.DaBonificacion}\" m=\"{a.Muestra}\"/>");
        }
        return s.Append("</r>").ToString();
    }
}
