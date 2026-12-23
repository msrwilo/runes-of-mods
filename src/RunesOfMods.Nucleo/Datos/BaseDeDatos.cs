using System.Text.RegularExpressions;

namespace RunesOfMods.Nucleo.Datos;

/// <summary>Un parámetro de consulta. El SQL nunca se arma pegando texto (TRD, Datos).</summary>
public sealed record Parametro(string Nombre, object Valor);

/// <summary>Una fila: columna → valor (null si la base trae NULL).</summary>
public sealed class Fila(IReadOnlyDictionary<string, object?> valores)
{
    public object? this[string columna] => valores.TryGetValue(columna, out var v) ? v : null;

    public int Entero(string c) => this[c] switch { null => 0, int i => i, short s => s, long l => (int)l, byte b => b, bool x => x ? 1 : 0, var o => Convert.ToInt32(o) };
    public bool SiNo(string c) => this[c] switch { null => false, bool b => b, var o => Convert.ToInt32(o) != 0 };
    /// <summary>Texto sin espacios ni caracteres nulos al final (algunas columnas del juego los traen).</summary>
    public string Texto(string c) => (this[c]?.ToString() ?? "").TrimEnd('\0', ' ').Replace("\0", "");
    /// <summary>Fecha de una columna datetime o smalldatetime; null si viene NULL o no es fecha.</summary>
    public DateTime? Fecha(string c) => this[c] as DateTime?;
}

/// <summary>Error al hablar con la base de datos, ya en palabras llanas.</summary>
public sealed class ErrorBaseDeDatos(string frase, string detalle, bool apagada, bool pasajero = false) : Exception(frase)
{
    public string Frase { get; } = frase;
    public string Detalle { get; } = detalle;
    /// <summary>Sí cuando no se pudo conectar (servicio apagado o instancia equivocada).</summary>
    public bool Apagada { get; } = apagada;
    /// <summary>
    /// Sí cuando el error suele pasar solo si se repite la consulta: el 596 («session is in the kill state»)
    /// que sale justo después de encender la base (21 y 22 nov 2026), o una conexión cortada.
    /// </summary>
    public bool Pasajero { get; } = pasajero;
}

/// <summary>
/// Repite una consulta que falló por un error pasajero: hasta 3 intentos, 1 s entre uno y otro.
/// Los demás errores (base apagada, consulta mal hecha) pasan sin reintentar.
/// </summary>
public sealed class BaseConReintento(IBaseDeDatos interior, Bitacora? bitacora = null, int intentos = 3, TimeSpan? espera = null) : IBaseDeDatos
{
    private readonly TimeSpan _espera = espera ?? TimeSpan.FromSeconds(1);

    public async Task<IReadOnlyList<Fila>> ConsultarAsync(string baseDeDatos, string sql, IReadOnlyList<Parametro> parametros, CancellationToken ct = default)
    {
        for (int i = 1; ; i++)
        {
            try
            {
                var filas = await interior.ConsultarAsync(baseDeDatos, sql, parametros, ct);
                if (i > 1) bitacora?.Info("base.reintento", Tx.T("base.log.intento", ("i", i)));
                return filas;
            }
            catch (ErrorBaseDeDatos e) when (e.Pasajero && i < Math.Max(1, intentos))
            {
                bitacora?.Aviso("base.reintento", Tx.T("base.log.pasajero"), e.Detalle);
                await Task.Delay(_espera, ct);
            }
        }
    }
}

/// <summary>
/// Acceso de solo lectura a SQL Server. La implementación real vive en la aplicación
/// (Microsoft.Data.SqlClient); las pruebas usan un doble.
/// </summary>
public interface IBaseDeDatos
{
    Task<IReadOnlyList<Fila>> ConsultarAsync(string baseDeDatos, string sql, IReadOnlyList<Parametro> parametros, CancellationToken ct = default);
}

/// <summary>Reglas que toda consulta del lanzador cumple antes de mandarse.</summary>
public static partial class ConsultaSegura
{
    public static readonly IReadOnlySet<string> BasesPermitidas = new HashSet<string>(StringComparer.Ordinal)
    {
        "ROM_World", "ROM_Account", "ROM_WorldLog", "ObjectData", "ROM_ImportDB",
    };

    /// <summary>Solo SELECT, una sola instrucción y bases conocidas. Lanza si no cumple.</summary>
    public static void Validar(string baseDeDatos, string sql)
    {
        if (!BasesPermitidas.Contains(baseDeDatos))
            throw new InvalidOperationException($"Database not allowed: {baseDeDatos}");
        var limpio = sql.Trim();
        if (!limpio.StartsWith("SELECT ", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("El lanzador solo lee: la consulta debe empezar con SELECT.");
        if (limpio.Contains(';') || limpio.Contains("--") || limpio.Contains("/*"))
            throw new InvalidOperationException("Query with separators or comments: not allowed.");
        if (PalabrasDeEscritura().IsMatch(limpio))
            throw new InvalidOperationException("Query with a write command: not allowed.");
    }

    [GeneratedRegex(@"\b(INSERT|UPDATE|DELETE|MERGE|DROP|ALTER|CREATE|TRUNCATE|EXEC|EXECUTE|GRANT|REVOKE|INTO)\b", RegexOptions.IgnoreCase)]
    private static partial Regex PalabrasDeEscritura();
}
