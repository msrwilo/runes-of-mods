using RunesOfMods.Nucleo.Datos;

namespace RunesOfMods.Nucleo.Juego;

/// <summary>Un personaje de ROM_World.dbo.RoleData, ya con la zona sin canal (V5: ZoneID % 1000).</summary>
public sealed record Personaje(
    int DBID,
    string Nombre,
    string Cuenta,
    int Zona,
    int ZonaConCanal,
    int Nivel,
    int NivelSub,
    int Clase,
    int ClaseSub,
    int Raza,
    bool EsGM,
    bool Dentro,
    DateTimeOffset? UltimaSalida);

/// <summary>Una cuenta conectada y, si ya entró al mundo, su personaje.</summary>
public sealed record Conexion(string Cuenta, string? Personaje, int? Zona);

/// <summary>Lecturas del juego que pide el lanzador (esquema de datos §1). Solo lectura.</summary>
public sealed class LectorJuego(IBaseDeDatos bd)
{
    public const string SqlPersonajes =
        "SELECT DBID, RoleName, Account_ID, ZoneID, LV, LV_Sub, Voc, Voc_Sub, Race, IsGM, IsEnterWorld, LogoutTime " +
        "FROM dbo.RoleData WHERE IsDelete = @borrado ORDER BY LogoutTime DESC";

    public const string SqlCuentasConectadas =
        "SELECT Account_ID FROM dbo.RoleData_Account WHERE IsLogin = @conectada";

    public const string SqlPersonajesDentro =
        "SELECT Account_ID, RoleName, ZoneID FROM dbo.RoleData WHERE IsEnterWorld = @dentro AND IsDelete = @borrado";

    /// <summary>Última entrada de cada cuenta (para «desde cuándo» en Conexiones). Sin la columna Password.</summary>
    public const string SqlUltimasEntradas =
        "SELECT Account_ID, LastLoginTime FROM dbo.PlayerAccount";

    public static int ZonaSinCanal(int zoneId) => zoneId < 0 ? 0 : zoneId % 1000;

    /// <summary>LogoutTime es un entero en segundos Unix (comprobado con las filas del 21 nov 2026).</summary>
    public static DateTimeOffset? Fecha(int segundos) =>
        segundos <= 0 ? null : DateTimeOffset.FromUnixTimeSeconds(segundos);

    /// <param name="borrados">true: los que el juego (o la pestaña Personajes) marcó como borrados; siguen en la base.</param>
    public async Task<IReadOnlyList<Personaje>> PersonajesAsync(CancellationToken ct = default, bool borrados = false)
    {
        var filas = await Consultar("ROM_World", SqlPersonajes, [new("@borrado", borrados)], ct);
        return filas.Select(f =>
        {
            int zona = f.Entero("ZoneID");
            return new Personaje(
                f.Entero("DBID"), f.Texto("RoleName"), f.Texto("Account_ID"),
                ZonaSinCanal(zona), zona,
                f.Entero("LV"), f.Entero("LV_Sub"), f.Entero("Voc"), f.Entero("Voc_Sub"), f.Entero("Race"),
                f.SiNo("IsGM"), f.SiNo("IsEnterWorld"), Fecha(f.Entero("LogoutTime")));
        }).ToList();
    }

    /// <summary>
    /// Quién está conectado. IsLogin puede quedarse en 1 si el servidor se cayó (sin verificar):
    /// por eso esto solo se consulta con el servidor encendido.
    /// </summary>
    public async Task<IReadOnlyList<Conexion>> ConexionesAsync(CancellationToken ct = default)
    {
        var cuentas = await Consultar("ROM_World", SqlCuentasConectadas, [new("@conectada", true)], ct);
        var dentro = await Consultar("ROM_World", SqlPersonajesDentro, [new("@dentro", true), new("@borrado", false)], ct);
        var porCuenta = dentro.GroupBy(f => f.Texto("Account_ID"), StringComparer.OrdinalIgnoreCase)
                              .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        return cuentas.Select(c =>
        {
            var cuenta = c.Texto("Account_ID");
            return porCuenta.TryGetValue(cuenta, out var p)
                ? new Conexion(cuenta, p.Texto("RoleName"), ZonaSinCanal(p.Entero("ZoneID")))
                : new Conexion(cuenta, null, null);
        }).ToList();
    }

    /// <summary>
    /// Cuenta → última entrada (ROM_Account.PlayerAccount.LastLoginTime, smalldatetime: precisión de minutos).
    /// Sin verificar: que el servidor la escriba en hora local de la PC y no en UTC.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, DateTime>> UltimasEntradasAsync(CancellationToken ct = default)
    {
        var filas = await Consultar("ROM_Account", SqlUltimasEntradas, [], ct);
        var r = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in filas)
            if (f.Fecha("LastLoginTime") is DateTime d) r[f.Texto("Account_ID")] = d;
        return r;
    }

    private Task<IReadOnlyList<Fila>> Consultar(string baseDeDatos, string sql, IReadOnlyList<Parametro> p, CancellationToken ct)
    {
        ConsultaSegura.Validar(baseDeDatos, sql);
        return bd.ConsultarAsync(baseDeDatos, sql, p, ct);
    }
}
