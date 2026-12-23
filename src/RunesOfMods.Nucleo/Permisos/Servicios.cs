using System.Text.Json;

namespace RunesOfMods.Nucleo.Permisos;

/// <summary>Tipo de inicio de un servicio, como lo guarda Windows (Start y DelayedAutostart).</summary>
public enum TipoInicio { Automatico, AutomaticoRetrasado, Manual, Deshabilitado, Otro }

/// <summary>Cómo estaba un servicio antes de la preparación.</summary>
public sealed record EstadoServicio(string Nombre, TipoInicio Inicio, string Sddl);

/// <summary>Respaldo de la preparación (esquema de datos §2: respaldos\servicios-AAAA-MM-DD.json).</summary>
public sealed record RespaldoServicios(int Version, DateTime Fecha, string Sid, IReadOnlyList<EstadoServicio> Servicios);

/// <summary>Los dos servicios que maneja el lanzador (decisión del 21 nov 2026: los dos a inicio manual).</summary>
public static class ServiciosDelJuego
{
    /// <summary>El servicio de la base depende de cómo se llame la instancia de SQL (ver InstanciasSql).</summary>
    public static string BaseDeDatos { get; private set; } = "MSSQL$SQLEXPRESS";
    public const string Controlador = "RAServerController";
    public static string[] Todos => [BaseDeDatos, Controlador];

    public static void Usar(string instanciaSql) => BaseDeDatos = InstanciasSql.Servicio(instanciaSql);

    public static string Nombre(string servicio) =>
        servicio == BaseDeDatos ? Tx.T("srv.nombreBase") : servicio == Controlador ? Tx.T("srv.nombreServidor") : servicio;

    /// <summary>Lo que significa el número de Windows (registro: Start 2 = automático, 3 = manual, 4 = deshabilitado).</summary>
    public static TipoInicio DesdeRegistro(int start, int retrasado) => start switch
    {
        2 when retrasado == 1 => TipoInicio.AutomaticoRetrasado,
        2 => TipoInicio.Automatico,
        3 => TipoInicio.Manual,
        4 => TipoInicio.Deshabilitado,
        _ => TipoInicio.Otro,
    };

    /// <summary>Valor para «sc config NOMBRE start= …».</summary>
    public static string ParaSc(TipoInicio t) => t switch
    {
        TipoInicio.Automatico => "auto",
        TipoInicio.AutomaticoRetrasado => "delayed-auto",
        TipoInicio.Manual => "demand",
        TipoInicio.Deshabilitado => "disabled",
        _ => throw new ArgumentException("Unknown start type: cannot restore."),
    };

    public static string EnPalabras(TipoInicio t) => t switch
    {
        TipoInicio.Automatico => Tx.T("inicio.tipo.automatico"),
        TipoInicio.AutomaticoRetrasado => Tx.T("inicio.tipo.automaticoRetrasado"),
        TipoInicio.Manual => Tx.T("inicio.tipo.manual"),
        TipoInicio.Deshabilitado => Tx.T("inicio.tipo.deshabilitado"),
        _ => Tx.T("inicio.tipo.desconocido"),
    };
}

/// <summary>Guarda y lee los respaldos. Nunca sobrescribe uno anterior.</summary>
public sealed class AlmacenRespaldos(string carpeta)
{
    private static readonly JsonSerializerOptions Formato = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public string Carpeta { get; } = carpeta;

    /// <summary>servicios-AAAA-MM-DD.json; si ya existe, servicios-AAAA-MM-DD-2.json, -3…</summary>
    public string NuevoNombre(DateTime fecha)
    {
        var baseNombre = $"servicios-{fecha:yyyy-MM-dd}";
        var ruta = Path.Combine(Carpeta, baseNombre + ".json");
        for (int i = 2; File.Exists(ruta); i++) ruta = Path.Combine(Carpeta, $"{baseNombre}-{i}.json");
        return ruta;
    }

    /// <summary>Escribe el respaldo y lo vuelve a leer para comprobarlo (plan, paso 4). Devuelve la ruta.</summary>
    public string Guardar(RespaldoServicios r)
    {
        Directory.CreateDirectory(Carpeta);
        var ruta = NuevoNombre(r.Fecha);
        File.WriteAllText(ruta, JsonSerializer.Serialize(r, Formato));
        var leido = Leer(ruta) ?? throw new IOException("The backup could not be read back.");
        if (leido.Servicios.Count != r.Servicios.Count || leido.Servicios.Any(s => string.IsNullOrWhiteSpace(s.Sddl)))
            throw new IOException("The backup is incomplete.");
        return ruta;
    }

    public static RespaldoServicios? Leer(string ruta)
    {
        try { return JsonSerializer.Deserialize<RespaldoServicios>(File.ReadAllText(ruta), Formato); }
        catch (Exception e) when (e is IOException or JsonException) { return null; }
    }

    /// <summary>El respaldo más antiguo: es el que tiene cómo estaba el equipo antes de la primera preparación.</summary>
    public string? MasAntiguo() =>
        Directory.Exists(Carpeta)
            ? Directory.GetFiles(Carpeta, "servicios-*.json").OrderBy(File.GetCreationTimeUtc).ThenBy(x => x).FirstOrDefault()
            : null;

    public static string Texto(RespaldoServicios r) => JsonSerializer.Serialize(r, Formato);
}

/// <summary>Lo que el núcleo necesita de Windows para el permiso. La implementación vive en la aplicación.</summary>
public interface IPermisoServicios
{
    /// <summary>¿La cuenta actual puede encender y apagar los dos servicios sin ser administrador?</summary>
    bool TienePermiso();
    /// <summary>Tipo de inicio actual de cada servicio.</summary>
    IReadOnlyList<(string Nombre, TipoInicio Inicio)> Estado();
    /// <summary>Pide a Windows ser administrador una vez y hace la preparación. Devuelve el resultado.</summary>
    Task<ResultadoPermiso> DarAsync(CancellationToken ct = default);
    /// <summary>Igual, pero restaura el respaldo indicado.</summary>
    Task<ResultadoPermiso> DeshacerAsync(string respaldo, CancellationToken ct = default);
}

public sealed record ResultadoPermiso(bool Ok, bool Cancelado, string Frase, string? Detalle = null, string? Respaldo = null);
