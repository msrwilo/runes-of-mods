using System.Text.RegularExpressions;
using RunesOfMods.Nucleo.Datos;

namespace RunesOfMods.Nucleo.Juego;

/// <summary>
/// Nombres de las zonas. Cada zona N es el objeto 750000 + N de ObjectData.
/// Fuente: ZoneObjectDB.mapname1, en inglés, limpiado («Z13_Pelico_Coast» → «Pelico Coast»).
/// Diagnóstico del 21 nov 2026: StringDB tiene las claves «Sys750001_name», pero sin traducción
/// (el texto es la propia clave), así que el español no sale de la base. Queda la puerta abierta
/// (columnaEspanol) por si aparece otra fuente. Si no hay nombre, «Zona N».
/// </summary>
public sealed partial class CatalogoZonas(IBaseDeDatos bd, string? columnaEspanol = null)
{
    public const int Base = 750000;
    public const int Maxima = 999;

    public const string SqlIngles =
        "SELECT guid, mapname1 FROM dbo.ZoneObjectDB WHERE guid BETWEEN @desde AND @hasta";

    private Dictionary<int, string>? _nombres;

    public static string Clave(int zona) => $"Sys{Base + zona}_name";
    public static string Generico(int zona) => Tx.T("zona.generica", ("n", zona));

    public string? ColumnaEspanol { get; } = columnaEspanol is null ? null
        : ColumnaValida().IsMatch(columnaEspanol) ? columnaEspanol
        : throw new ArgumentException($"Invalid language column: {columnaEspanol}");

    /// <summary>Consulta de StringDB. El nombre de columna no puede ir como parámetro: por eso se valida contra una lista fija.</summary>
    public string? SqlEspanol => ColumnaEspanol is null ? null
        : $"SELECT KeyStr, {ColumnaEspanol} AS texto FROM dbo.StringDB WHERE KeyStr LIKE @patron";

    public async Task<IReadOnlyDictionary<int, string>> NombresAsync(CancellationToken ct = default)
    {
        if (_nombres is not null) return _nombres;
        var nombres = new Dictionary<int, string>();

        ConsultaSegura.Validar("ObjectData", SqlIngles);
        foreach (var f in await bd.ConsultarAsync("ObjectData", SqlIngles, [new("@desde", Base), new("@hasta", Base + Maxima)], ct))
        {
            var n = Limpiar(f.Texto("mapname1"));
            if (n.Length > 0) nombres[f.Entero("guid") - Base] = n;
        }

        if (SqlEspanol is { } sql)
        {
            ConsultaSegura.Validar("ObjectData", sql);
            foreach (var f in await bd.ConsultarAsync("ObjectData", sql, [new("@patron", "Sys75____[_]name")], ct))
            {
                var m = ClaveZona().Match(f.Texto("KeyStr"));
                var texto = f.Texto("texto");
                if (m.Success && texto.Length > 0 && texto != f.Texto("KeyStr")) nombres[int.Parse(m.Groups[1].Value) - Base] = texto;
            }
        }
        _nombres = nombres;
        return nombres;
    }

    public async Task<string> NombreAsync(int zona, CancellationToken ct = default)
    {
        try
        {
            var n = await NombresAsync(ct);
            return n.TryGetValue(zona, out var nombre) ? nombre : Generico(zona);
        }
        catch (ErrorBaseDeDatos)
        {
            return Generico(zona);
        }
    }

    /// <summary>Quita el prefijo de trabajo («Z13_») y cambia guiones bajos por espacios.</summary>
    public static string Limpiar(string nombre) =>
        string.Join(' ', PrefijoZona().Replace(nombre.Trim(), "").Split('_', StringSplitOptions.RemoveEmptyEntries));

    [GeneratedRegex(@"^Z\d+_", RegexOptions.IgnoreCase)]
    private static partial Regex PrefijoZona();

    [GeneratedRegex(@"^(Content|Content_Language\d{1,2})$")]
    private static partial Regex ColumnaValida();

    [GeneratedRegex(@"^Sys(75\d{4})_name$")]
    private static partial Regex ClaveZona();
}
