using System.Text;
using System.Text.Json;
using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Juego;

namespace RunesOfMods.Pruebas;

/// <summary>Festividades (M7): el .ini se edita sin tocar nada más y «Por fecha» sigue al reloj. Todo en carpetas temporales: el .ini real no se toca.</summary>
public static class FestividadesPruebas
{
    // Como el del juego: ISO-8859, CRLF, una línea «; Nombre» y debajo la etiqueta; y renglones de ayuda con números adentro.
    private static string Ini(string salto = "\r\n") => string.Join(salto, new[]
    {
        ";This file is for disabling or enabling specific in-game features.",
        ";==           ; E:Snowflake         ==",
        ";==           2                     ==",
        ";==           ;2                    ==",
        "",
        "; UI+Sys - Do Not Disable", ";0", "",
        ";=====================================",
        ";--         Event / Festival        --",
        "; E:Snowflake", "2", "",
        "; E:NewYear", "3", "",
        "; E:Flower", "4", "",
        "; E:Pumpkin", "12", "",
        "; E:Thanksgiving", ";13", "",
        "; Último renglón con ñ y acentos: é", "60",
    });

    private static readonly DateTime Navidad = new(2026, 12, 25, 10, 0, 0);

    private static (Festividades F, string Ini, string Prefs, string Dir, Bitacora B) Armar(bool servidor = false, string? contenido = null)
    {
        var dir = Temporal.Carpeta();
        var ini = Path.Combine(dir, "Resource", "Data", "disabletag_es.ini");
        Directory.CreateDirectory(Path.GetDirectoryName(ini)!);
        File.WriteAllBytes(ini, Encoding.Latin1.GetBytes(contenido ?? Ini()));
        var bitacora = new Bitacora(Path.Combine(dir, "bitacora"));
        var prefs = Path.Combine(dir, "datos", "festividades.json");
        return (new Festividades(() => ini, prefs, Path.Combine(dir, "respaldos", "ini"), bitacora, () => servidor), ini, prefs, dir, bitacora);
    }

    private static string Leer(string ruta) => Encoding.Latin1.GetString(File.ReadAllBytes(ruta));

    // ── El archivo ──

    [Prueba]
    public static void LeeElEstadoDeCadaEtiquetaSinConfundirseConLosRenglonesDeAyuda()
    {
        var e = ArchivoDeEtiquetas.Leer(Ini());
        Afirmar.Igual(false, e[2], "2 sin ; = apagada");
        Afirmar.Igual(true, e[13], ";13 = encendida");
        Afirmar.Igual(true, e[0], ";0 = encendida");
        Afirmar.Igual(false, e[60], "La última, sin salto de línea");
        Afirmar.Cierto(e.Count == 7, $"Solo las 7 etiquetas reales (llegaron {e.Count})");
    }

    [Prueba]
    public static void EncenderYApagarSoloCambiaElPuntoYComaConCRLFYConLF()
    {
        foreach (var salto in new[] { "\r\n", "\n" })
        {
            var original = Ini(salto);
            var (enc, cambio, existe) = ArchivoDeEtiquetas.Poner(original, 2, true);
            Afirmar.Igual(true, cambio && existe, "Cambió");
            Afirmar.Igual(original.Length + 1, enc.Length, "Un solo carácter más");
            Afirmar.Igual(original.Replace(salto + "2" + salto, salto + ";2" + salto), enc, "Solo esa línea");
            var (apa, _, _) = ArchivoDeEtiquetas.Poner(enc, 2, false);
            Afirmar.Igual(original, apa, "Ida y vuelta idéntica byte por byte");
        }
    }

    [Prueba]
    public static void LoQueYaEstaComoSePideNoSeToca_YLoQueNoExisteSeDice()
    {
        var o = Ini();
        Afirmar.Igual(false, ArchivoDeEtiquetas.Poner(o, 2, false).Cambio, "Ya apagada");
        Afirmar.Igual(false, ArchivoDeEtiquetas.Poner(o, 13, true).Cambio, "Ya encendida");
        var (t, cambio, existe) = ArchivoDeEtiquetas.Poner(o, 999, true);
        Afirmar.Igual(false, existe, "999 no está"); Afirmar.Igual(o, t, "El texto queda igual"); Afirmar.Igual(false, cambio, "Sin cambio");
        var ultima = ArchivoDeEtiquetas.Poner(o, 60, true);
        Afirmar.Cierto(ultima.Texto.EndsWith("\r\n;60"), "La última línea, sin salto, también cambia");
    }

    // ── Ventanas de fecha ──

    [Prueba]
    public static void LaVentanaDeNavidadCruzaElFinDeAno()
    {
        var v = CatalogoFestividades.Buscar(2)!.PorOmision!;
        foreach (var (f, dentro) in new[] { (new DateTime(2026, 11, 30), false), (new DateTime(2026, 12, 1), true), (new DateTime(2026, 12, 31), true),
                                            (new DateTime(2027, 1, 1), true), (new DateTime(2027, 1, 6), true), (new DateTime(2027, 1, 7), false), (new DateTime(2026, 6, 15), false) })
            Afirmar.Igual(dentro, v.Contiene(f), f.ToString("d MMM"));
    }

    [Prueba]
    public static void LasVentanasDeAnoNuevoYDiaDeBrujasTienenBuenosBordes()
    {
        var nuevo = CatalogoFestividades.Buscar(3)!.PorOmision!;
        Afirmar.Igual(false, nuevo.Contiene(new DateTime(2026, 12, 25)), "25 dic");
        Afirmar.Igual(true, nuevo.Contiene(new DateTime(2026, 12, 26)), "26 dic");
        Afirmar.Igual(true, nuevo.Contiene(new DateTime(2027, 1, 7)), "7 ene");
        Afirmar.Igual(false, nuevo.Contiene(new DateTime(2027, 1, 8)), "8 ene");
        var brujas = CatalogoFestividades.Buscar(12)!.PorOmision!;
        Afirmar.Igual(false, brujas.Contiene(new DateTime(2026, 10, 19)), "19 oct");
        Afirmar.Igual(true, brujas.Contiene(new DateTime(2026, 10, 31)), "31 oct");
        Afirmar.Igual(true, brujas.Contiene(new DateTime(2026, 11, 2)), "2 nov");
        Afirmar.Igual(false, brujas.Contiene(new DateTime(2026, 11, 3)), "3 nov");
    }

    [Prueba]
    public static void SoloLasTresDeCajonAdmitenPorFecha()
    {
        Afirmar.Igual(12, CatalogoFestividades.Todas.Count, "Doce");
        Afirmar.Igual("2,3,12", string.Join(",", CatalogoFestividades.Todas.Where(f => f.PorOmision is not null).Select(f => f.Etiqueta)), "Con fecha");
        Afirmar.Cierto(CatalogoFestividades.Todas.All(f => f.PorOmision?.EsValida ?? true), "Todas las ventanas son fechas válidas");
        Afirmar.Igual(false, new Ventana(2, 30, 3, 1).EsValida, "30 de febrero no existe");
    }

    // ── A mano ──

    [Prueba]
    public static void EncenderAManoEditaElArchivoDejaCopiaYAnotaEnLaBitacora()
    {
        var (f, ini, prefs, dir, bitacora) = Armar();
        var r = f.Elegir(2, ModoFestividad.Encendida, Navidad);
        Afirmar.Igual(true, r.Ok && r.Cambio, "Ok y cambió: " + r.Frase);
        Afirmar.Igual(Ini().Replace("\r\n2\r\n", "\r\n;2\r\n"), Leer(ini), "Solo cambió esa línea");
        var copias = Directory.GetFiles(Path.Combine(dir, "respaldos", "ini"));
        Afirmar.Igual(1, copias.Length, "Una copia");
        Afirmar.Igual(Ini(), Leer(copias[0]), "La copia es el archivo de antes");
        Afirmar.Cierto(bitacora.Leer().Any(e => e.Accion == "festividades.cambiar"), "Bitácora");
        Afirmar.Igual(ModoFestividad.Encendida, PreferenciasFestividades.Cargar(prefs).Modo(2), "Se guarda la elección");
        Afirmar.Cierto(!File.Exists(ini + ".rom.tmp"), "No queda el temporal");
    }

    [Prueba]
    public static void ApagarYDejarComoEstabaNoHaceCopiaNiCambio()
    {
        var (f, ini, _, dir, _) = Armar();
        var r = f.Elegir(2, ModoFestividad.Apagada, Navidad);
        Afirmar.Igual(true, r.Ok, "Ok"); Afirmar.Igual(false, r.Cambio, "Sin cambio");
        Afirmar.Igual(Ini(), Leer(ini), "Igual");
        Afirmar.Cierto(!Directory.Exists(Path.Combine(dir, "respaldos", "ini")), "Sin copia");
    }

    [Prueba]
    public static void ConElServidorEncendidoPideReiniciarYAlApagarseSeOlvida()
    {
        bool encendido = true;
        var dir = Temporal.Carpeta();
        var ini = Path.Combine(dir, "d.ini"); File.WriteAllBytes(ini, Encoding.Latin1.GetBytes(Ini()));
        var f = new Festividades(() => ini, Path.Combine(dir, "f.json"), Path.Combine(dir, "r"), new Bitacora(dir), () => encendido);
        f.Elegir(3, ModoFestividad.Encendida, Navidad);
        Afirmar.Igual(true, f.Leer(Navidad).PendienteReinicio, "Pide reiniciar");
        encendido = false;
        Afirmar.Igual(false, f.Leer(Navidad).PendienteReinicio, "Con el servidor apagado ya no hace falta");
    }

    [Prueba]
    public static void SinReinicioPendienteSiElServidorEstabaApagado()
    {
        var (f, _, _, _, _) = Armar(servidor: false);
        f.Elegir(3, ModoFestividad.Encendida, Navidad);
        Afirmar.Igual(false, f.Leer(Navidad).PendienteReinicio, "No hace falta");
    }

    [Prueba]
    public static void LeerDiceQueFestividadCoincideConLoQueSeEligio()
    {
        var (f, ini, _, _, _) = Armar();
        f.Elegir(2, ModoFestividad.Encendida, Navidad);
        var v = f.Leer(Navidad);
        Afirmar.Igual(true, v.HayArchivo, "Hay archivo");
        var nav = v.Festividades.Single(x => x.Etiqueta == 2);
        Afirmar.Igual(true, nav.Encendida, "Encendida"); Afirmar.Igual(true, nav.Coincide, "Coincide");
        File.WriteAllBytes(ini, Encoding.Latin1.GetBytes(Ini()));   // alguien lo edita a mano y la apaga
        Afirmar.Igual(false, f.Leer(Navidad).Festividades.Single(x => x.Etiqueta == 2).Coincide, "Ya no coincide");
        Afirmar.Igual(12, v.Festividades.Count, "Doce tarjetas");
    }

    [Prueba]
    public static void LasQueNoTienenFechaNoAceptanPorFechaYLasQueNoSonDeCajonNoExisten()
    {
        var (f, ini, _, _, _) = Armar();
        Afirmar.Igual(false, f.Elegir(4, ModoFestividad.PorFecha, Navidad).Ok, "Flores sin fecha");
        Afirmar.Igual(false, f.Elegir(605, ModoFestividad.Encendida, Navidad).Ok, "605 no es de cajón");
        Afirmar.Igual(Ini(), Leer(ini), "El archivo no se tocó");
    }

    [Prueba]
    public static void SiFaltaElArchivoOLaEtiquetaSeDiceYNoSeInventaNada()
    {
        var dir = Temporal.Carpeta();
        var f = new Festividades(() => Path.Combine(dir, "no-existe.ini"), Path.Combine(dir, "f.json"), Path.Combine(dir, "r"), new Bitacora(dir), () => false);
        Afirmar.Igual(false, f.Leer(Navidad).HayArchivo, "No hay archivo");
        Afirmar.Igual(false, f.Elegir(2, ModoFestividad.Encendida, Navidad).Ok, "No se puede");
        Afirmar.Cierto(!File.Exists(Path.Combine(dir, "no-existe.ini")), "No lo crea");

        var (g, ini, _, _, _) = Armar(contenido: ";solo ayuda\r\n; E:Flower\r\n4\r\n");
        Afirmar.Igual(false, g.Elegir(2, ModoFestividad.Encendida, Navidad).Ok, "La etiqueta 2 no está en este archivo");
        Afirmar.Igual(";solo ayuda\r\n; E:Flower\r\n4\r\n", Leer(ini), "Sin cambios");
    }

    // ── Por fecha, con el reloj ──

    [Prueba]
    public static void PorFechaEnciendeDentroDeLaVentanaYApagaFueraConElRelojQueSePase()
    {
        var (f, ini, _, _, bitacora) = Armar();
        f.Elegir(3, ModoFestividad.Apagada, new DateTime(2026, 6, 1)); f.Elegir(12, ModoFestividad.Apagada, new DateTime(2026, 6, 1));   // solo Navidad en esta prueba
        Afirmar.Igual(true, f.Elegir(2, ModoFestividad.PorFecha, new DateTime(2026, 6, 1)).Ok, "Se elige Por fecha en junio");
        Afirmar.Igual(Ini(), Leer(ini), "En junio sigue apagada");

        var enNavidad = f.RevisarFechas(Navidad);
        Afirmar.Igual(1, enNavidad.Count, "Navidad cambió"); Afirmar.Igual(true, enNavidad[0].Encendida, "Encendida");
        Afirmar.Cierto(Leer(ini).Contains("\r\n;2\r\n"), "El archivo quedó con ;2");
        Afirmar.Cierto(bitacora.Leer().Any(e => e.Accion == "festividades.fecha"), "Anotado");

        Afirmar.Igual(0, f.RevisarFechas(Navidad.AddHours(1)).Count, "La hora siguiente no cambia nada");
        Afirmar.Igual(0, f.RevisarFechas(new DateTime(2027, 1, 6, 23, 0, 0)).Count, "6 ene todavía");
        var fin = f.RevisarFechas(new DateTime(2027, 1, 7, 0, 5, 0));
        Afirmar.Igual(1, fin.Count, "7 ene se apaga"); Afirmar.Igual(false, fin[0].Encendida, "Apagada");
        Afirmar.Igual(Ini(), Leer(ini), "Vuelve a quedar como al principio, byte por byte");
    }

    [Prueba]
    public static void ElElegirPorFechaDentroDeLaVentanaLaEnciendeEnElActo()
    {
        var (f, ini, _, _, _) = Armar();
        var r = f.Elegir(12, ModoFestividad.PorFecha, new DateTime(2026, 10, 31));
        Afirmar.Igual(true, r.Ok && r.Cambio, "Cambió");
        Afirmar.Cierto(Leer(ini).Contains("\r\n;12\r\n"), "Día de Brujas encendido");
    }

    [Prueba]
    public static void LasFijasNoSeTocanAunqueElRelojDigaOtraCosa()
    {
        var (f, ini, _, _, _) = Armar();
        f.Elegir(3, ModoFestividad.Encendida, Navidad);
        f.Elegir(12, ModoFestividad.Apagada, Navidad);
        var antes = Leer(ini);
        Afirmar.Igual(0, f.RevisarFechas(new DateTime(2026, 7, 15)).Count, "En julio nada se mueve");
        Afirmar.Igual(antes, Leer(ini), "Igual");
    }

    [Prueba]
    public static void SinEleccionGuardadaLasQueTienenFechasVanPorFechaYLasDemasApagadas()
    {
        var (f, ini, prefs, _, _) = Armar();
        var p = PreferenciasFestividades.Cargar(prefs);
        Afirmar.Igual(ModoFestividad.PorFecha, p.Modo(2), "Navidad por fecha");
        Afirmar.Igual(ModoFestividad.PorFecha, p.Modo(12), "Brujas por fecha");
        Afirmar.Igual(ModoFestividad.Apagada, p.Modo(4), "Flores apagada");
        Afirmar.Igual(1, f.RevisarFechas(Navidad).Count(c => c.Festividad.Etiqueta == 2 && c.Encendida), "En Navidad se enciende sola sin que nadie la elija");
        Afirmar.Cierto(Leer(ini).Contains("\r\n;2\r\n"), "Encendida en el archivo");
    }

    [Prueba]
    public static void CambiarFechasGuardaLasPropiasReajustaYSePuedeVolverALasDeCajon()
    {
        var (f, ini, prefs, _, bitacora) = Armar();
        var r = f.CambiarFechas(2, new Ventana(7, 1, 7, 31), Navidad);
        Afirmar.Igual(true, r.Ok, "Ok: " + r.Frase);
        Afirmar.Cierto(!Leer(ini).Contains("\r\n;2\r\n"), "En Navidad queda apagada con las fechas nuevas");
        Afirmar.Igual(new Ventana(7, 1, 7, 31), PreferenciasFestividades.Cargar(prefs).VentanaDe(2), "Se guardan");
        Afirmar.Igual(1, f.RevisarFechas(new DateTime(2026, 7, 15)).Count, "En julio se enciende");
        Afirmar.Cierto(bitacora.Leer().Any(e => e.Accion == "festividades.fechas"), "Bitácora");
        Afirmar.Igual(true, f.CambiarFechas(2, null, Navidad).Ok, "Restablecer");
        Afirmar.Igual(CatalogoFestividades.Buscar(2)!.PorOmision, PreferenciasFestividades.Cargar(prefs).VentanaDe(2), "Vuelven las de cajón");
        Afirmar.Cierto(Leer(ini).Contains("\r\n;2\r\n"), "En Navidad otra vez encendida");
        Afirmar.Igual(false, f.CambiarFechas(2, new Ventana(2, 30, 3, 1), Navidad).Ok, "30 de febrero");
        Afirmar.Igual(false, f.CambiarFechas(605, new Ventana(1, 1, 1, 2), Navidad).Ok, "No es de cajón");
    }

    [Prueba]
    public static void UnaFestividadSinFechasDeCajonPuedeTenerLasPropiasYPerderlas()
    {
        var (f, _, prefs, _, _) = Armar();
        Afirmar.Igual(false, f.Elegir(4, ModoFestividad.PorFecha, Navidad).Ok, "Sin fechas no va por fecha");
        Afirmar.Igual(true, f.CambiarFechas(4, new Ventana(12, 20, 12, 31), Navidad).Ok, "Se le ponen fechas");
        Afirmar.Igual(true, f.Elegir(4, ModoFestividad.PorFecha, Navidad).Ok, "Ahora sí va por fecha");
        Afirmar.Igual(true, f.CambiarFechas(4, null, Navidad).Ok, "Se le quitan");
        Afirmar.Igual(ModoFestividad.Apagada, PreferenciasFestividades.Cargar(prefs).Modo(4), "Sin fechas vuelve a apagada");
    }

    [Prueba]
    public static void UnaVentanaPropiaEnElJsonManda()
    {
        var (f, ini, prefs, _, _) = Armar();
        new PreferenciasFestividades
        {
            Modos = { ["2"] = "PorFecha" },
            Ventanas = { ["2"] = new Ventana(7, 1, 7, 31) },
        }.Guardar(prefs);
        Afirmar.Igual(1, f.RevisarFechas(new DateTime(2026, 7, 15)).Count, "Julio enciende Navidad con la ventana propia");
        Afirmar.Cierto(Leer(ini).Contains("\r\n;2\r\n"), "Encendida");
        // Una ventana inválida se ignora y vale la de omisión
        new PreferenciasFestividades { Modos = { ["2"] = "PorFecha" }, Ventanas = { ["2"] = new Ventana(2, 30, 3, 1) } }.Guardar(prefs);
        Afirmar.Igual(CatalogoFestividades.Buscar(2)!.PorOmision, PreferenciasFestividades.Cargar(prefs).VentanaDe(2), "Ventana inválida: vale la de omisión");
    }

    [Prueba]
    public static void UnArchivoDeAjustesDanadoNoRompeNada()
    {
        var (f, _, prefs, _, _) = Armar();
        Directory.CreateDirectory(Path.GetDirectoryName(prefs)!);
        File.WriteAllText(prefs, "{ esto no es json");
        Afirmar.Igual(12, f.Leer(Navidad).Festividades.Count, "Lee con los valores por omisión");
        Afirmar.Igual(1, f.RevisarFechas(Navidad).Count, "Con los valores por omisión, Navidad se enciende sola; las demás no cambian");
    }

    [Prueba]
    public static void ElArchivoNoPierdeAcentosNiBytesAlEscribirseEnLatin1()
    {
        var (f, ini, _, _, _) = Armar();
        var antes = File.ReadAllBytes(ini);
        f.Elegir(2, ModoFestividad.Encendida, Navidad);
        f.Elegir(2, ModoFestividad.Apagada, Navidad);
        Afirmar.Cierto(antes.SequenceEqual(File.ReadAllBytes(ini)), "Mismos bytes después de encender y apagar");
    }

    // ── Por el puente ──

    private static (Ordenes O, string Ini, string Dir) ArmarOrdenes(DateTime ahora)
    {
        var dir = Temporal.Carpeta();
        var juego = Path.Combine(dir, "Juego");
        var ini = Festividades.RutaIni(juego);
        Directory.CreateDirectory(Path.GetDirectoryName(ini)!);
        File.WriteAllBytes(ini, Encoding.Latin1.GetBytes(Ini()));
        var almacen = new AlmacenAjustes(Path.Combine(dir, "ajustes.json"));
        almacen.Guardar(new Ajustes { CarpetaJuego = juego });
        var rutas = new Rutas(Path.Combine(dir, "App"));
        return (new Ordenes(almacen, new Bitacora(Path.Combine(dir, "bitacora")), _ => new BaseFalsa(), rutas: rutas, reloj: () => ahora), ini, dir);
    }

    private static JsonElement Pedir(Ordenes o, string json) =>
        JsonSerializer.SerializeToElement(o.AtenderAsync(Puente.Leer(json)!).GetAwaiter().GetResult());

    [Prueba]
    public static void LeerYGuardarPorElPuente()
    {
        var (o, ini, _) = ArmarOrdenes(Navidad);
        var v = Pedir(o, """{"orden":"festividades.leer"}""");
        Afirmar.Igual(true, v.GetProperty("ok").GetBoolean(), "Ok");
        Afirmar.Igual(12, v.GetProperty("festividades").GetArrayLength(), "Doce");
        var nav = v.GetProperty("festividades").EnumerateArray().First(x => x.GetProperty("etiqueta").GetInt32() == 2);
        Afirmar.Igual("fecha", nav.GetProperty("modo").GetString(), "Modo: sin elección guardada, las que tienen fechas van por fecha");
        Afirmar.Igual(true, nav.GetProperty("dentroDeLaVentana").GetBoolean(), "El 25 de dic está dentro");
        Afirmar.Igual(12, nav.GetProperty("ventana").GetProperty("desde")[0].GetInt32(), "Desde diciembre");

        var g = Pedir(o, """{"orden":"festividades.guardar","datos":{"etiqueta":2,"modo":"fecha"}}""");
        Afirmar.Igual(true, g.GetProperty("ok").GetBoolean(), "Guardó: " + g);
        Afirmar.Cierto(Leer(ini).Contains("\r\n;2\r\n"), "Como es 25 de diciembre, quedó encendida");

        foreach (var malo in new[] { """{"orden":"festividades.guardar","datos":{"etiqueta":2,"modo":"loquesea"}}""", """{"orden":"festividades.guardar","datos":{"modo":"apagada"}}""", """{"orden":"festividades.guardar"}""" })
            Afirmar.Igual(false, Pedir(o, malo).GetProperty("ok").GetBoolean(), malo);
    }

    [Prueba]
    public static void LaRevisionDeFechasDeLaAppDevuelveLoQueCambio()
    {
        var (o, _, _) = ArmarOrdenes(new DateTime(2026, 6, 1));
        Pedir(o, """{"orden":"festividades.guardar","datos":{"etiqueta":12,"modo":"fecha"}}""");
        var (cambios, encendido) = o.RevisarFestividades();
        Afirmar.Igual(0, cambios.Count, "En junio no cambia nada"); Afirmar.Igual(false, encendido, "Sin servidor");
    }
}
