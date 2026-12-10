using RunesOfMods.Nucleo.Datos;

namespace RunesOfMods.Nucleo.Juego;

/// <summary>Una zona que la base define con NPC colocados pero sin mapa que cargar (ZoneObjectDB.mapcount = 0).</summary>
public sealed record ZonaSinMapa(int Numero, int Npcs);

/// <summary>
/// «Falta el mapa» (pestaña Zonas, pedido de Wilo del 6 dic 2026). Catálogo del chat 6: de las 963 zonas de ZoneObjectDB, 745 no
/// tienen mapa; 17 de ellas tienen NPC colocados en ROM_GlobalDB.NPCData (35 a 38, 181 a 189 y 254 a 257). Esas son las que se
/// muestran: existen en la base y el juego no las puede dibujar porque falta su .wdb. Las demás sin mapa ni NPC son ranuras vacías
/// y solo se cuentan. Solo lectura.
/// </summary>
public static class ZonasSinMapa
{
    public const string Sql =
        "SELECT z.guid - 750000 AS zona, COUNT(n.ZoneID) AS npcs FROM dbo.ZoneObjectDB z " +
        "LEFT JOIN ROM_GlobalDB.dbo.NPCData n ON n.ZoneID = z.guid - 750000 " +
        "WHERE z.guid BETWEEN 750000 AND 759999 AND ISNULL(z.mapcount, 0) = 0 " +
        "GROUP BY z.guid ORDER BY z.guid";

    /// <summary>(con NPC, cuántas vacías).</summary>
    public static async Task<(IReadOnlyList<ZonaSinMapa> ConNpc, int Vacias)> LeerAsync(IBaseDeDatos bd, CancellationToken ct = default)
    {
        ConsultaSegura.Validar("ObjectData", Sql);
        var filas = await bd.ConsultarAsync("ObjectData", Sql, [], ct);
        var todas = filas.Select(f => new ZonaSinMapa(f.Entero("zona"), f.Entero("npcs"))).ToList();
        return (todas.Where(z => z.Npcs > 0).ToList(), todas.Count(z => z.Npcs == 0));
    }
}
