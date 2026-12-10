using System.Text.Json;
using RunesOfMods.Nucleo;

namespace RunesOfMods.Pruebas;

/// <summary>Paso 9: pantalla Ajustes completa, bitácora y novedades (órdenes del núcleo, sin ventana).</summary>
public static class AjustesPantallaPruebas
{
    private static (Ordenes Ordenes, AlmacenAjustes Almacen, Bitacora Bitacora, string Carpeta) Crear(Ajustes? inicial = null)
    {
        var carpeta = Temporal.Carpeta();
        var almacen = new AlmacenAjustes(Path.Combine(carpeta, "datos", "ajustes.json"));
        if (inicial is not null) almacen.Guardar(inicial);
        var bitacora = new Bitacora(Path.Combine(carpeta, "datos", "bitacora"));
        var novedades = Path.Combine(carpeta, "NOVEDADES.md");
        File.WriteAllText(novedades, "# Novedades\n## 0.9.0\n- Algo nuevo\n");
        return (new Ordenes(almacen, bitacora, _ => new BaseFalsa(), archivoNovedades: novedades,
            textos: new Textos(TextosPruebas.CarpetaReal())), almacen, bitacora, carpeta);
    }

    private static JsonElement Pedir(Ordenes o, string orden, string? datosJson = null)
    {
        var json = datosJson is null ? $$"""{"orden":"{{orden}}"}""" : $$"""{"orden":"{{orden}}","datos":{{datosJson}}}""";
        var p = Puente.Leer(json) ?? throw new FalloDePrueba($"El puente rechazó {orden}");
        var r = o.AtenderAsync(p).GetAwaiter().GetResult() ?? throw new FalloDePrueba($"{orden} no contestó");
        return JsonSerializer.SerializeToElement(r);
    }

    [Prueba]
    public static void ElIdiomaRaroVuelveAEspanol()
    {
        Afirmar.Igual("es", new Ajustes().Idioma, "Por omisión");
        Afirmar.Igual("es", (new Ajustes { Idioma = "..\\x" }).Normalizar().Idioma, "Código con ruta");
        Afirmar.Igual("es", (new Ajustes { Idioma = "" }).Normalizar().Idioma, "Vacío");
        Afirmar.Igual("ru", (new Ajustes { Idioma = "ru" }).Normalizar().Idioma, "Código bien formado se conserva");
        Afirmar.Igual("en", (new Ajustes { Idioma = "en" }).Normalizar().Idioma, "Inglés");
    }

    [Prueba]
    public static void LeeLosAjustesConVersion()
    {
        var (o, _, _, _) = Crear(new Ajustes { PersonajeDBID = 3, MinutosZonaVacia = 30, AbrirXpadder = false, Idioma = "en" });
        var r = Pedir(o, "ajustes.leer");
        Afirmar.Igual(3, r.GetProperty("personajeDBID").GetInt32(), "Personaje");
        Afirmar.Igual(30, r.GetProperty("minutosZonaVacia").GetInt32(), "Minutos");
        Afirmar.Igual(false, r.GetProperty("abrirXpadder").GetBoolean(), "Xpadder");
        Afirmar.Igual("en", r.GetProperty("idioma").GetString(), "Idioma");
        Afirmar.Cierto(r.GetProperty("version").GetString()!.Length > 0, "Versión");
    }

    [Prueba]
    public static void GuardaSoloLoQueLlegaYLoAnota()
    {
        var (o, almacen, bitacora, _) = Crear(new Ajustes { Preparado = true, PersonajeDBID = 1, AbrirConWindows = true });
        var r = Pedir(o, "ajustes.guardar", """{"apagarAlCerrarJuego":false,"minutosZonaVacia":5,"idioma":"en","abrirXpadder":false,"personajeDBID":2}""");
        Afirmar.Igual(true, r.GetProperty("ok").GetBoolean(), "ok");
        Afirmar.Igual(5, r.GetProperty("cambios").GetInt32(), "Cambios");
        var a = almacen.Cargar()!;
        Afirmar.Igual(false, a.ApagarAlCerrarJuego, "Apagar");
        Afirmar.Igual(5, a.MinutosZonaVacia, "Minutos");
        Afirmar.Igual("en", a.Idioma, "Idioma");
        Afirmar.Igual(false, a.AbrirXpadder, "Xpadder");
        Afirmar.Igual(2, a.PersonajeDBID, "Personaje");
        Afirmar.Igual(true, a.Preparado, "Preparado no se toca");
        Afirmar.Igual(true, a.AbrirConWindows, "Abrir con Windows no se toca");
        var ev = bitacora.Leer()[0];
        Afirmar.Igual("ajustes.guardar", ev.Accion, "Bitácora");
        Afirmar.Cierto(ev.Detalle!.Contains("cerrar zonas vacías: 5 min"), "Detalle de lo que cambió");
    }

    [Prueba]
    public static void SinCambiosNoEscribe()
    {
        var (o, almacen, bitacora, _) = Crear(new Ajustes { MinutosZonaVacia = 10 });
        var antes = File.GetLastWriteTimeUtc(almacen.Archivo);
        var r = Pedir(o, "ajustes.guardar", """{"minutosZonaVacia":10}""");
        Afirmar.Igual(0, r.GetProperty("cambios").GetInt32(), "Cambios");
        Afirmar.Igual(0, bitacora.Leer().Count, "Sin renglón en la bitácora");
        Afirmar.Igual(antes, File.GetLastWriteTimeUtc(almacen.Archivo), "Archivo intacto");
    }

    [Prueba]
    public static void RechazaValoresQueNoExisten()
    {
        var (o, almacen, _, carpeta) = Crear(new Ajustes { MinutosZonaVacia = 10 });
        Afirmar.Igual(false, Pedir(o, "ajustes.guardar", """{"minutosZonaVacia":7}""").GetProperty("ok").GetBoolean(), "Minutos raros");
        Afirmar.Igual(false, Pedir(o, "ajustes.guardar", """{"idioma":"fr"}""").GetProperty("ok").GetBoolean(), "Idioma raro");
        var otra = JsonSerializer.Serialize(Path.Combine(carpeta, "no-es-el-juego"));
        Afirmar.Igual(false, Pedir(o, "ajustes.guardar", $$"""{"carpetaJuego":{{otra}}}""").GetProperty("ok").GetBoolean(), "Carpeta sin juego");
        Afirmar.Igual(10, almacen.Cargar()!.MinutosZonaVacia, "No cambió nada");
    }

    [Prueba]
    public static void LaBitacoraLlegaConNivelYDetalle()
    {
        var (o, _, bitacora, _) = Crear(new Ajustes());
        bitacora.Info("zona.abrir", "Se encendió la zona 17", zona: 17);
        bitacora.Error("base.probar", "La base de datos no respondió.", "detalle técnico");
        var eventos = Pedir(o, "bitacora.leer").GetProperty("eventos").EnumerateArray().ToList();
        Afirmar.Igual(2, eventos.Count, "Eventos");
        Afirmar.Igual("error", eventos[0].GetProperty("nivel").GetString(), "Lo más reciente primero, en minúsculas");
        Afirmar.Igual("detalle técnico", eventos[0].GetProperty("detalle").GetString(), "Detalle");
        Afirmar.Igual(17, eventos[1].GetProperty("zona").GetInt32(), "Zona");
    }

    [Prueba]
    public static void NovedadesLeeElArchivo()
    {
        var (o, _, _, _) = Crear(new Ajustes());
        var r = Pedir(o, "app.novedades");
        Afirmar.Igual(true, r.GetProperty("ok").GetBoolean(), "ok");
        Afirmar.Cierto(r.GetProperty("texto").GetString()!.Contains("Algo nuevo"), "Texto");
    }
}
