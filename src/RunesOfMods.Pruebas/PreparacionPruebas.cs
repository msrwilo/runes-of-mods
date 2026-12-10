using System.Text.Json;
using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Datos;
using RunesOfMods.Nucleo.Preparacion;

namespace RunesOfMods.Pruebas;

public static class PreparacionPruebas
{
    private static string JuegoFalso()
    {
        var raiz = Temporal.Carpeta();
        foreach (var (_, _, ruta) in RevisionCarpeta.Piezas)
        {
            var f = Path.Combine(raiz, ruta.Replace('\\', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(f)!);
            File.WriteAllText(f, "");
        }
        return raiz;
    }

    [Prueba]
    public static void RevisaLasPiezas()
    {
        var raiz = JuegoFalso();
        Afirmar.Cierto(RevisionCarpeta.Completa(RevisionCarpeta.Revisar(raiz)), "Completa");
        File.Delete(Path.Combine(raiz, "Resource", "Client.exe"));
        var piezas = RevisionCarpeta.Revisar(raiz);
        Afirmar.Igual(false, piezas.First(p => p.Clave == "juego").Encontrada, "Falta el juego");
        Afirmar.Cierto(!RevisionCarpeta.Completa(RevisionCarpeta.Revisar("")), "Carpeta vacía");
    }

    private static (Ordenes, BaseFalsa, AlmacenAjustes, Bitacora) Armar()
    {
        var carpeta = Temporal.Carpeta();
        var almacen = new AlmacenAjustes(Path.Combine(carpeta, "ajustes.json"));
        var bitacora = new Bitacora(Path.Combine(carpeta, "bitacora"));
        var bd = new BaseFalsa();
        return (new Ordenes(almacen, bitacora, _ => bd), bd, almacen, bitacora);
    }

    private static Puente.Peticion P(string json) => Puente.Leer(json)!;
    private static JsonElement J(object? o) => JsonSerializer.SerializeToElement(o);

    [Prueba]
    public static async Task BaseApagadaDiceLoQuePasaYLoAnota()
    {
        var (o, bd, _, bitacora) = Armar();
        bd.Falla = new ErrorBaseDeDatos("La base de datos no está encendida.", "SqlException 2", apagada: true);
        var r = J(await o.AtenderAsync(P("""{"orden":"preparacion.baseDeDatos"}""")));
        Afirmar.Igual(false, r.GetProperty("ok").GetBoolean(), "ok");
        Afirmar.Igual(true, r.GetProperty("apagada").GetBoolean(), "apagada");
        Afirmar.Igual("error", bitacora.Leer()[0].Nivel.ToString().ToLowerInvariant(), "Bitácora");
        Afirmar.Igual("SqlException 2", bitacora.Leer()[0].Detalle, "Detalle en la bitácora, no en pantalla");
    }

    [Prueba]
    public static async Task PersonajesNoMandanLaCuenta()
    {
        var (o, bd, almacen, _) = Armar();
        // Carpeta del juego propia de la prueba: sin ella, en la PC de Wilo se leería el XML real de E:\Games\ROM
        var juego = Temporal.Carpeta();
        almacen.Guardar(new Ajustes { CarpetaJuego = juego });
        bd.Responder = (_, sql) => sql.Contains("RoleData")
            ? [BaseFalsa.F(("DBID", 7), ("RoleName", "Heroe"), ("Account_ID", "secreta"), ("ZoneID", 1), ("Voc", 2), ("LogoutTime", 0))]
            : [BaseFalsa.F(("guid", 750001), ("mapname1", "Wailing Mountains"))];
        var r = J(await o.AtenderAsync(P("""{"orden":"personajes.leer"}""")));
        var texto = r.GetRawText();
        Afirmar.Cierto(!texto.Contains("secreta"), "La cuenta no viaja a la interfaz");
        var p = r.GetProperty("personajes")[0];
        Afirmar.Igual("Wailing Mountains", p.GetProperty("zonaNombre").GetString(), "Zona sin lista del servidor: en inglés");
        Afirmar.Igual("Explorador", p.GetProperty("clase").GetString(), "Clase");

        // Con la lista del servidor, el nombre en español gana
        var controlador = Directory.CreateDirectory(Path.Combine(juego, "Server", "Controller")).FullName;
        File.WriteAllText(Path.Combine(controlador, "RAServerController.xml"), XmlDePrueba.Texto.Replace(@"E:\Games\ROM\", juego + Path.DirectorySeparatorChar));
        r = J(await o.AtenderAsync(P("""{"orden":"personajes.leer"}""")));
        Afirmar.Igual("Montañas Aulladoras", r.GetProperty("personajes")[0].GetProperty("zonaNombre").GetString(), "Zona con lista del servidor: en español");
    }

    [Prueba]
    public static async Task GuardarNoMarcaPreparadoYRechazaCarpetaMala()
    {
        var (o, _, almacen, _) = Armar();
        var mala = J(await o.AtenderAsync(P("""{"orden":"preparacion.guardar","datos":{"carpeta":"Z:\\no\\existe","personajeDBID":7}}""")));
        Afirmar.Igual(false, mala.GetProperty("ok").GetBoolean(), "Carpeta mala");
        Afirmar.Cierto(!almacen.Existe, "No guardó nada");

        var raiz = JuegoFalso();
        var json = JsonSerializer.Serialize(new { orden = "preparacion.guardar", datos = new { carpeta = raiz, personajeDBID = 7 } });
        var buena = J(await o.AtenderAsync(P(json)));
        Afirmar.Igual(true, buena.GetProperty("ok").GetBoolean(), "Carpeta buena");
        var a = almacen.Cargar()!;
        Afirmar.Igual(7, a.PersonajeDBID, "Personaje");
        Afirmar.Igual(raiz, a.CarpetaJuego, "Carpeta");
        Afirmar.Igual(false, a.Preparado, "Falta el permiso");
    }

    [Prueba]
    public static async Task EstadoSinAjustes()
    {
        var (o, _, _, _) = Armar();
        var r = J(await o.AtenderAsync(P("""{"orden":"app.estado"}""")));
        Afirmar.Igual(false, r.GetProperty("hayAjustes").GetBoolean(), "Sin ajustes");
        Afirmar.Igual(false, r.GetProperty("preparado").GetBoolean(), "No preparado");
    }
}
