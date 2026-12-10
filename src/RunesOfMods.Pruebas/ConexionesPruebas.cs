using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Datos;
using RunesOfMods.Nucleo.Juego;
using RunesOfMods.Nucleo.Servidor;

namespace RunesOfMods.Pruebas;

/// <summary>Paso 9, tanda B: pantalla Conexiones (quién está, en qué zona y desde cuándo).</summary>
public static class ConexionesPruebas
{
    private static readonly DateTime Ahora = new(2026, 11, 23, 22, 0, 0);

    [Prueba]
    public static void UsaLaHoraDeLaBaseYMarcaLaPropia()
    {
        var vistas = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        var lista = Conectados.Armar(
            [new("ana", "Anita", 2), new("WILO", "Heroe", 17), new("beto", null, null)],
            new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase) { ["ana"] = Ahora.AddMinutes(-40), ["wilo"] = Ahora.AddHours(-2) },
            "wilo", vistas, Ahora);
        Afirmar.Igual("WILO", lista[0].Cuenta, "Tú primero");
        Afirmar.Igual(true, lista[0].Tuya, "Marcada");
        Afirmar.Igual("Anita", lista[1].Personaje, "Luego quien está en el mundo");
        Afirmar.Nulo(lista[2].Personaje, "Al final quien elige personaje");
        Afirmar.Igual(Ahora.AddMinutes(-40), lista[1].Desde, "Hora de la base");
        Afirmar.Igual(false, lista[1].Aproximado, "No aproximada");
        Afirmar.Igual(Ahora, lista[2].Desde, "Sin dato en la base: cuando se vio");
        Afirmar.Igual(true, lista[2].Aproximado, "Marcada como aproximada");
    }

    [Prueba]
    public static void UnaHoraDelFuturoNoSeCree()
    {
        var lista = Conectados.Armar([new("ana", "Anita", 2)],
            new Dictionary<string, DateTime> { ["ana"] = Ahora.AddHours(5) }, null, [], Ahora);
        Afirmar.Igual(true, lista[0].Aproximado, "Se usa la hora en que se vio");
    }

    [Prueba]
    public static void RecuerdaCuandoLaVioHastaQueSeVa()
    {
        var vistas = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        var sinBase = new Dictionary<string, DateTime>();
        Conectados.Armar([new("ana", "Anita", 2)], sinBase, null, vistas, Ahora);
        var luego = Conectados.Armar([new("ana", "Anita", 2)], sinBase, null, vistas, Ahora.AddMinutes(15));
        Afirmar.Igual(Ahora, luego[0].Desde, "Sigue la primera hora");
        Conectados.Armar([], sinBase, null, vistas, Ahora.AddMinutes(20));
        var vuelve = Conectados.Armar([new("ana", "Anita", 2)], sinBase, null, vistas, Ahora.AddMinutes(30));
        Afirmar.Igual(Ahora.AddMinutes(30), vuelve[0].Desde, "Al volver cuenta de nuevo");
    }

    [Prueba]
    public static async Task LeeLaUltimaEntradaSinLaContrasena()
    {
        var bd = new BaseFalsa
        {
            Responder = (b, sql) => sql == LectorJuego.SqlUltimasEntradas
                ? [BaseFalsa.F(("Account_ID", "ana"), ("LastLoginTime", Ahora)), BaseFalsa.F(("Account_ID", "beto"), ("LastLoginTime", null))]
                : [],
        };
        var r = await new LectorJuego(bd).UltimasEntradasAsync();
        Afirmar.Igual("ROM_Account", bd.Pedidas[0].Base, "Base");
        Afirmar.Cierto(!bd.Pedidas[0].Sql.Contains("Password", StringComparison.OrdinalIgnoreCase), "No pide la contraseña");
        Afirmar.Igual(Ahora, r["ANA"], "Sin importar mayúsculas");
        Afirmar.Cierto(!r.ContainsKey("beto"), "NULL se ignora");
    }

    [Prueba]
    public static async Task ConElServidorApagadoNoConsultaLaBase()
    {
        var dir = Temporal.Carpeta();
        var bd = new BaseFalsa();
        var o = new Ordenes(new AlmacenAjustes(Path.Combine(dir, "ajustes.json")), new Bitacora(dir), _ => bd,
            servicios: new ServiciosFalsos(), conectar: _ => throw new ErrorControlador("x", "x", true));
        var r = System.Text.Json.JsonSerializer.SerializeToElement(await o.AtenderAsync(Puente.Leer("""{"orden":"conexiones.leer"}""")!));
        Afirmar.Igual(true, r.GetProperty("ok").GetBoolean(), "ok");
        Afirmar.Igual(false, r.GetProperty("encendido").GetBoolean(), "Apagado");
        Afirmar.Igual(0, bd.Pedidas.Count, "Sin consultas");
    }

    [Prueba]
    public static void ElPuenteAceptaConexiones() =>
        Afirmar.Igual("conexiones.leer", Puente.Leer("""{"orden":"conexiones.leer"}""")?.Orden, "Orden");
}
