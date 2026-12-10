using RunesOfMods.Nucleo.Datos;

namespace RunesOfMods.Pruebas;

/// <summary>Base de datos de mentira: devuelve filas preparadas según la consulta y anota lo que se pidió.</summary>
public sealed class BaseFalsa : IBaseDeDatos
{
    public List<(string Base, string Sql, IReadOnlyList<Parametro> Parametros)> Pedidas { get; } = [];
    public Func<string, string, IReadOnlyList<Fila>> Responder { get; set; } = (_, _) => [];
    public ErrorBaseDeDatos? Falla { get; set; }

    public Task<IReadOnlyList<Fila>> ConsultarAsync(string baseDeDatos, string sql, IReadOnlyList<Parametro> parametros, CancellationToken ct = default)
    {
        Pedidas.Add((baseDeDatos, sql, parametros));
        if (Falla is not null) throw Falla;
        return Task.FromResult(Responder(baseDeDatos, sql));
    }

    public static Fila F(params (string, object?)[] v) => new(v.ToDictionary(x => x.Item1, x => x.Item2));
}

public static class Temporal
{
    public static string Carpeta() => Directory.CreateTempSubdirectory("rom-").FullName;
}
