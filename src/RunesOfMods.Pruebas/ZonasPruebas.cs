using RunesOfMods.Nucleo.Datos;
using RunesOfMods.Nucleo.Juego;

namespace RunesOfMods.Pruebas;

public static class ZonasPruebas
{
    [Prueba]
    public static async Task NombreEnInglesYGenerico()
    {
        var bd = new BaseFalsa
        {
            Responder = (_, _) => [BaseFalsa.F(("guid", 750001), ("mapname1", "Wailing Mountains")), BaseFalsa.F(("guid", 750000), ("mapname1", "\0\0"))],
        };
        var z = new CatalogoZonas(bd);
        Afirmar.Igual("Wailing Mountains", await z.NombreAsync(1), "Zona 1");
        Afirmar.Igual("Zona 0", await z.NombreAsync(0), "Vacía");
        Afirmar.Igual("Zona 99", await z.NombreAsync(99), "Sin dato");
        Afirmar.Igual(1, bd.Pedidas.Count, "Se consulta una sola vez");
    }

    [Prueba]
    public static async Task EspanolGanaSiHayColumna()
    {
        var bd = new BaseFalsa
        {
            Responder = (_, sql) => sql.Contains("StringDB")
                ? [BaseFalsa.F(("KeyStr", "Sys750001_name"), ("texto", "Montañas Aulladoras"))]
                : [BaseFalsa.F(("guid", 750001), ("mapname1", "Wailing Mountains"))],
        };
        var z = new CatalogoZonas(bd, "Content_Language3");
        Afirmar.Igual("Montañas Aulladoras", await z.NombreAsync(1), "Zona 1");
        Afirmar.Igual("Sys75____[_]name", bd.Pedidas[1].Parametros[0].Valor, "Patrón como parámetro");
    }

    [Prueba]
    public static void LimpiaLosNombresDeTrabajo()
    {
        Afirmar.Igual("Pelico Coast", CatalogoZonas.Limpiar("Z13_Pelico_Coast"), "Prefijo");
        Afirmar.Igual("Northern Janost Forest", CatalogoZonas.Limpiar("Northern_Janost_Forest"), "Guiones");
        Afirmar.Igual("merdin tundra", CatalogoZonas.Limpiar("Z24_merdin_tundra"), "Minúsculas se respetan");
        Afirmar.Igual("Wailing Mountains", CatalogoZonas.Limpiar("Wailing Mountains"), "Sin cambios");
    }

    [Prueba]
    public static async Task ClaveSinTraduccionNoTapaElIngles()
    {
        var bd = new BaseFalsa
        {
            Responder = (_, sql) => sql.Contains("StringDB")
                ? [BaseFalsa.F(("KeyStr", "Sys750001_name"), ("texto", "Sys750001_name"))]
                : [BaseFalsa.F(("guid", 750001), ("mapname1", "Wailing Mountains"))],
        };
        Afirmar.Igual("Wailing Mountains", await new CatalogoZonas(bd, "Content").NombreAsync(1), "Zona 1");
    }

    [Prueba]
    public static void ColumnaDeIdiomaValidada()
    {
        bool rechazada = false;
        try { _ = new CatalogoZonas(new BaseFalsa(), "Content; DROP TABLE x"); } catch (ArgumentException) { rechazada = true; }
        Afirmar.Cierto(rechazada, "Columna inventada");
    }

    [Prueba]
    public static async Task SinBaseDaElNumero()
    {
        var bd = new BaseFalsa { Falla = new ErrorBaseDeDatos("no", "detalle", true) };
        Afirmar.Igual("Zona 5", await new CatalogoZonas(bd).NombreAsync(5), "Sin base");
    }
}
