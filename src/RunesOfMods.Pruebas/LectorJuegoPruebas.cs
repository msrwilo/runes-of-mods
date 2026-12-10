using RunesOfMods.Nucleo.Datos;
using RunesOfMods.Nucleo.Juego;

namespace RunesOfMods.Pruebas;

public static class LectorJuegoPruebas
{
    [Prueba]
    public static void ZonaSinCanal()
    {
        Afirmar.Igual(17, LectorJuego.ZonaSinCanal(17), "Canal 0");
        Afirmar.Igual(2, LectorJuego.ZonaSinCanal(1002), "Canal 1");
        Afirmar.Igual(0, LectorJuego.ZonaSinCanal(-1), "Negativo");
    }

    [Prueba]
    public static async Task LeePersonajesConParametros()
    {
        var bd = new BaseFalsa
        {
            Responder = (_, _) =>
            [
                BaseFalsa.F(("DBID", 7), ("RoleName", "Heroe\0\0"), ("Account_ID", "cuenta"), ("ZoneID", 1017),
                    ("LV", 50), ("LV_Sub", 20), ("Voc", 2), ("Voc_Sub", 4), ("Race", 1),
                    ("IsGM", true), ("IsEnterWorld", false), ("LogoutTime", 1774741882)),
            ],
        };
        var lista = await new LectorJuego(bd).PersonajesAsync();

        Afirmar.Igual(1, lista.Count, "Personajes");
        var p = lista[0];
        Afirmar.Igual("Heroe", p.Nombre, "Nombre sin nulos");
        Afirmar.Igual(17, p.Zona, "Zona sin canal");
        Afirmar.Igual(1017, p.ZonaConCanal, "Zona con canal");
        Afirmar.Igual(2026, p.UltimaSalida!.Value.Year, "Fecha Unix");
        var (baseUsada, sql, parametros) = bd.Pedidas[0];
        Afirmar.Igual("ROM_World", baseUsada, "Base");
        Afirmar.Cierto(sql.Contains("@borrado"), "Usa parámetro");
        Afirmar.Igual(false, parametros[0].Valor, "Sin borrados");
    }

    [Prueba]
    public static async Task ConexionesJuntaCuentaYPersonaje()
    {
        var bd = new BaseFalsa
        {
            Responder = (_, sql) => sql.Contains("RoleData_Account")
                ? [BaseFalsa.F(("Account_ID", "ana")), BaseFalsa.F(("Account_ID", "beto"))]
                : [BaseFalsa.F(("Account_ID", "ANA"), ("RoleName", "Anita"), ("ZoneID", 2))],
        };
        var c = await new LectorJuego(bd).ConexionesAsync();
        Afirmar.Igual(2, c.Count, "Cuentas");
        Afirmar.Igual("Anita", c[0].Personaje, "Personaje de ana");
        Afirmar.Igual(2, c[0].Zona, "Zona de ana");
        Afirmar.Nulo(c[1].Personaje, "beto sin personaje dentro");
    }

    [Prueba]
    public static void ConsultaSeguraSoloDejaLeer()
    {
        ConsultaSegura.Validar("ROM_World", LectorJuego.SqlPersonajes);
        ConsultaSegura.Validar("ObjectData", CatalogoZonas.SqlIngles);
        string[] malas =
        [
            "DELETE FROM dbo.RoleData",
            "SELECT 1; DROP TABLE x",
            "SELECT * INTO copia FROM dbo.RoleData",
            "SELECT 1 -- comentario",
            "UPDATE dbo.RoleData SET LV = 1",
        ];
        foreach (var sql in malas)
        {
            bool rechazada = false;
            try { ConsultaSegura.Validar("ROM_World", sql); } catch (InvalidOperationException) { rechazada = true; }
            Afirmar.Cierto(rechazada, $"Debió rechazar: {sql}");
        }
        bool otraBase = false;
        try { ConsultaSegura.Validar("master", "SELECT 1 AS x"); } catch (InvalidOperationException) { otraBase = true; }
        Afirmar.Cierto(otraBase, "Base no permitida");
    }
}
