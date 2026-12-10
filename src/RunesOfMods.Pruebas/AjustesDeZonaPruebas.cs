using System.Text;
using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Juego;

namespace RunesOfMods.Pruebas;

/// <summary>Ajustes de zona (pestaña Zonas): los .ini del servidor se leen con el mismo orden que Zone.exe y se editan sin tocar nada más. Todo en carpetas temporales.</summary>
public static class AjustesDeZonaPruebas
{
    private const string CR = "\r\n";

    private static string Base() => string.Join(CR, new[]
    {
        "[BOOT]", ";Death Experience Penalty", "DeadExpDownRate \t\t\t= 0", "", ";(in percentage points of experience at level)", "DeadDebtExpRate \t\t\t= 0", "",
        ";ZoneValue_EXPBouns", ";ZoneValue_TPBouns", "ZoneValue_TreasureBouns\t\t= 5", "",
    });

    private static string Zona(int n, string baseIni, params string[] extra) =>
        string.Join(CR, new[] { "[BOOT]", $"ZoneID\t\t= {n}", $"BaseIni \t= .\\{baseIni}" }.Concat(extra)) + CR;

    private static (AjustesDeZona A, string Carpeta, string Respaldos, Bitacora B) Armar(bool servidor = false, string? global = null)
    {
        var dir = Temporal.Carpeta();
        var srv = Path.Combine(dir, "Server");
        Directory.CreateDirectory(srv);
        void Poner(string nombre, string texto) => File.WriteAllBytes(Path.Combine(srv, nombre), Encoding.Latin1.GetBytes(texto));
        Poner("ZoneBase.ini", Base());
        Poner("ZoneDungeon.ini", Base().Replace("= 5", "= 0"));
        Poner("Zone_1.ini", Zona(1, "ZoneBase.ini"));
        Poner("Zone_2.ini", Zona(2, "ZoneBase.ini", "ZoneValue_EXPBouns = 50", "; comentario con ñ y é"));
        Poner("Zone_3.ini", Zona(3, "ZoneDungeon.ini"));
        Poner("Zone_4.ini", Zona(4, "ZoneBase.ini"));
        Poner("Zone_5.ini", Zona(5, @"..\..\malo.ini"));
        if (global is not null) Poner("Global.ini", global);
        var resp = Path.Combine(dir, "respaldos", "ini");
        var b = new Bitacora(Path.Combine(dir, "bitacora"));
        return (new AjustesDeZona(() => srv, resp, b, () => servidor), srv, resp, b);
    }

    private static string Leer(string ruta) => Encoding.Latin1.GetString(File.ReadAllBytes(ruta));
    private static ValorDeZona De(FichaDeZona f, string id) => f.Valores.First(v => v.Clave.Id == id);

    // ── El texto del .ini ──

    [Prueba]
    public static void ElValorIgnoraLosComentariosYLeeComoAtoi()
    {
        var t = Base();
        Afirmar.Igual(null, AjustesDeZona.Entero(t, "ZoneValue_EXPBouns"), "Solo está comentada");
        Afirmar.Igual(5, AjustesDeZona.Entero(t, "ZoneValue_TreasureBouns"), "Con tabuladores alrededor del =");
        Afirmar.Igual(12, AjustesDeZona.Entero("[BOOT]\r\nDeadExpDownRate = 12abc\r\n", "DeadExpDownRate"), "atoi: toma los dígitos del principio");
        Afirmar.Igual(0, AjustesDeZona.Entero("[BOOT]\r\nDeadExpDownRate = abc\r\n", "DeadExpDownRate"), "atoi: sin dígitos es 0");
        Afirmar.Igual(null, AjustesDeZona.Entero("[BOOT]\r\nDeadExpDownRate =\r\n", "DeadExpDownRate"), "Vacío: el servidor sigue buscando en el siguiente archivo");
        Afirmar.Igual(null, AjustesDeZona.Entero("[OTRA]\r\nDeadExpDownRate = 9\r\n", "DeadExpDownRate"), "Fuera de [BOOT] no cuenta");
    }

    [Prueba]
    public static void PonerCambiaSoloEsaLineaYQuitarSoloLeAgregaPuntoYComa()
    {
        foreach (var salto in new[] { "\r\n", "\n" })
        {
            var o = Base().Replace(CR, salto);
            var p = AjustesDeZona.Poner(o, "DeadExpDownRate", 7)!;
            Afirmar.Igual(o.Replace("DeadExpDownRate \t\t\t= 0", "DeadExpDownRate \t\t\t= 7"), p, "Solo cambia el número");
            var q = AjustesDeZona.Quitar(p, "DeadExpDownRate")!;
            Afirmar.Igual(p.Replace("DeadExpDownRate \t\t\t= 7", ";DeadExpDownRate \t\t\t= 7"), q, "Solo se comenta; nada se borra");
            Afirmar.Igual(null, AjustesDeZona.Entero(q, "DeadExpDownRate"), "Comentada ya no cuenta");
            Afirmar.Igual(q, AjustesDeZona.Quitar(q, "DeadExpDownRate"), "Quitar lo ya quitado no cambia nada");
        }
    }

    [Prueba]
    public static void SiLaClaveNoEstaSeAgregaAlFinalDelBloqueBootConElSaltoDelArchivo()
    {
        var o = "[BOOT]\r\nZoneID = 9\r\nBaseIni = .\\ZoneBase.ini\r\n\r\n[OTRA]\r\nX = 1\r\n";
        var p = AjustesDeZona.Poner(o, "ZoneValue_EXPBouns", 25)!;
        Afirmar.Igual("[BOOT]\r\nZoneID = 9\r\nBaseIni = .\\ZoneBase.ini\r\nZoneValue_EXPBouns = 25\r\n\r\n[OTRA]\r\nX = 1\r\n", p, "Dentro de [BOOT], antes de [OTRA]");
        var sinBoot = AjustesDeZona.Poner("[OTRA]\r\nX = 1\r\n", "ZoneValue_EXPBouns", 1);
        Afirmar.Nulo(sinBoot, "Sin [BOOT] no se toca");
        var sinFinal = AjustesDeZona.Poner("[BOOT]\r\nZoneID = 9", "ZoneValue_EXPBouns", 3)!;
        Afirmar.Igual("[BOOT]\r\nZoneID = 9\r\nZoneValue_EXPBouns = 3", sinFinal, "Archivo sin salto al final");
    }

    [Prueba]
    public static void ElArchivoBaseSoloPuedeSerUnZoneAlgo()
    {
        Afirmar.Igual("ZoneBase.ini", AjustesDeZona.NombreSeguro(@".\ZoneBase.ini"), "Con .\\");
        Afirmar.Igual("ZoneDungeon.ini", AjustesDeZona.NombreSeguro("ZoneDungeon.ini"), "Sin ruta");
        Afirmar.Nulo(AjustesDeZona.NombreSeguro(@"..\..\malo.ini"), "Sube de carpeta");
        Afirmar.Nulo(AjustesDeZona.NombreSeguro(@"C:\Windows\win.ini"), "Ruta absoluta");
        Afirmar.Nulo(AjustesDeZona.NombreSeguro("Global.ini"), "Global.ini no es un tipo de zona");
        Afirmar.Nulo(AjustesDeZona.NombreSeguro("Zone_1.ini"), "Una zona no es un tipo");
        Afirmar.Nulo(AjustesDeZona.NombreSeguro(""), "Vacío");
        Afirmar.Igual("base", AjustesDeZona.TipoDe("zonebase.ini"), "Mundo");
        Afirmar.Igual("mazmorra", AjustesDeZona.TipoDe("ZoneDungeon.ini"), "Mazmorra");
        Afirmar.Igual("otro", AjustesDeZona.TipoDe("ZoneRara.ini"), "Otro");
    }

    // ── Leer: zona, tipo, Global.ini ──

    [Prueba]
    public static void GanaElPrimeroQueTengaLaClave_ZonaLuegoTipoLuegoGlobal()
    {
        var (a, _, _, _) = Armar(global: "[BOOT]\r\nDeadDebtExpRate = 3\r\nDeadDebtTpRate = 4\r\n");
        var z1 = a.Leer(1)!;
        Afirmar.Igual("base", z1.Tipo, "Tipo de la zona 1");
        Afirmar.Igual(OrigenDeValor.Tipo, De(z1, "botin").Origen, "El 5 viene de ZoneBase.ini");
        Afirmar.Igual(5, De(z1, "botin").Efectivo, "Botín 5");
        Afirmar.Igual(OrigenDeValor.Tipo, De(z1, "deudaExp").Origen, "ZoneBase.ini (0) gana a Global.ini (3)");
        Afirmar.Igual(0, De(z1, "deudaExp").Efectivo, "Deuda 0");
        Afirmar.Igual(OrigenDeValor.Global, De(z1, "deudaTp").Origen, "Solo Global.ini la trae");
        Afirmar.Igual(4, De(z1, "deudaTp").Efectivo, "Deuda de talento 4");
        Afirmar.Igual(OrigenDeValor.Defecto, De(z1, "exp").Origen, "Ninguno la trae: 0");
        var z2 = a.Leer(2)!;
        Afirmar.Igual(OrigenDeValor.Zona, De(z2, "exp").Origen, "La zona 2 tiene el suyo");
        Afirmar.Igual(50, De(z2, "exp").Efectivo, "Experiencia 50");
        Afirmar.Igual(50, De(z2, "exp").Propio, "Propio");
    }

    [Prueba]
    public static void LasZonasDeCuatroDigitosTambienCuentan()
    {
        var (a, dir, _, _) = Armar();
        File.WriteAllBytes(Path.Combine(dir, "Zone_1001.ini"), Encoding.Latin1.GetBytes(Zona(1001, "ZoneBase.ini")));
        Afirmar.Igual(4, a.Leer(1)!.ZonasDelTipo, "1, 2, 4 y 1001 usan ZoneBase.ini");
        Afirmar.Cierto(a.Leer(1001) is not null, "La 1001 se puede abrir en Ajustes");
    }

    [Prueba]
    public static void CuentaLasZonasDelTipoYLasQueTienenSuPropioValor()
    {
        var (a, _, _, _) = Armar();
        var z1 = a.Leer(1)!;
        Afirmar.Igual(3, z1.ZonasDelTipo, "1, 2 y 4 usan ZoneBase.ini (la 5 apunta fuera y no cuenta)");
        Afirmar.Igual(1, De(z1, "exp").PropiasEnElTipo, "La zona 2 tiene su propia experiencia");
        Afirmar.Igual(0, De(z1, "botin").PropiasEnElTipo, "Nadie más tiene botín propio");
        Afirmar.Igual(1, a.Leer(3)!.ZonasDelTipo, "Solo la 3 es mazmorra");
    }

    [Prueba]
    public static void ZonasQueNoExistenOQueApuntanFueraNoSeLeenBien()
    {
        var (a, _, _, _) = Armar();
        Afirmar.Nulo(a.Leer(999), "No hay Zone_999.ini");
        Afirmar.Nulo(a.Leer(0), "Fuera de rango");
        var z5 = a.Leer(5)!;
        Afirmar.Igual("otro", z5.Tipo, "Su BaseIni no es válido");
        Afirmar.Igual(0, z5.ZonasDelTipo, "Sin tipo");
    }

    // ── Guardar ──

    [Prueba]
    public static void GuardarParaUnaZonaCambiaSoloEseArchivoYDejaCopiaYBitacora()
    {
        var (a, srv, resp, b) = Armar();
        var antes = Leer(Path.Combine(srv, "Zone_1.ini"));
        var baseAntes = Leer(Path.Combine(srv, "ZoneBase.ini"));
        var r = a.Guardar(1, "zona", new Dictionary<string, int?> { ["exp"] = 100, ["muerteExp"] = 10 });
        Afirmar.Cierto(r.Ok && r.Cambio, "Guardó: " + r.Frase);
        var despues = Leer(Path.Combine(srv, "Zone_1.ini"));
        Afirmar.Igual(antes + "ZoneValue_EXPBouns = 100" + CR + "DeadExpDownRate = 10" + CR, despues, "Las dos claves al final del bloque, con el salto del archivo");
        Afirmar.Igual(baseAntes, Leer(Path.Combine(srv, "ZoneBase.ini")), "El archivo del tipo no se tocó");
        var copias = Directory.GetFiles(resp, "Zone_1-*.ini");
        Afirmar.Igual(1, copias.Length, "Una copia");
        Afirmar.Igual(antes, Leer(copias[0]), "La copia es el original, byte por byte");
        Afirmar.Igual(100, a.Leer(1)!.Valores.First(v => v.Clave.Id == "exp").Efectivo, "Y se lee de vuelta");
        Afirmar.Cierto(!File.Exists(Path.Combine(srv, "Zone_1.ini.rom.tmp")), "Sin temporales");
    }

    [Prueba]
    public static void GuardarParaElTipoCambiaElArchivoBaseYNoLasZonasConValorPropio()
    {
        var (a, srv, resp, _) = Armar();
        var r = a.Guardar(1, "tipo", new Dictionary<string, int?> { ["exp"] = 30, ["botin"] = 8, ["tp"] = null });
        Afirmar.Cierto(r.Ok && r.Cambio, r.Frase);
        var b = Leer(Path.Combine(srv, "ZoneBase.ini"));
        Afirmar.Igual(8, AjustesDeZona.Entero(b, "ZoneValue_TreasureBouns"), "El 5 pasó a 8, en su misma línea");
        Afirmar.Igual(30, AjustesDeZona.Entero(b, "ZoneValue_EXPBouns"), "Experiencia agregada");
        Afirmar.Igual(null, AjustesDeZona.Entero(b, "ZoneValue_TPBouns"), "null en «tipo» no toca nada");
        Afirmar.Igual(30, a.Leer(4)!.Valores.First(v => v.Clave.Id == "exp").Efectivo, "Otra zona del tipo lo recibe");
        Afirmar.Igual(50, a.Leer(2)!.Valores.First(v => v.Clave.Id == "exp").Efectivo, "La zona con su propio valor sigue en 50");
        Afirmar.Igual(0, a.Leer(3)!.Valores.First(v => v.Clave.Id == "exp").Efectivo, "La mazmorra no cambió");
        Afirmar.Igual(1, Directory.GetFiles(resp, "ZoneBase-*.ini").Length, "Copia de ZoneBase.ini");
    }

    [Prueba]
    public static void QuitarElAjustePropioLeDejaElPuntoYComaYLaZonaVuelveAlTipo()
    {
        var (a, srv, _, _) = Armar();
        var r = a.Guardar(2, "zona", new Dictionary<string, int?> { ["exp"] = null });
        Afirmar.Cierto(r.Ok && r.Cambio, r.Frase);
        var t = Leer(Path.Combine(srv, "Zone_2.ini"));
        Afirmar.Cierto(t.Contains(";ZoneValue_EXPBouns = 50"), "La línea sigue ahí, comentada");
        Afirmar.Cierto(t.Contains("; comentario con ñ y é"), "Lo demás, intacto (con ñ y acentos)");
        var z = a.Leer(2)!;
        Afirmar.Igual(OrigenDeValor.Defecto, De(z, "exp").Origen, "Vuelve a lo que no define nadie");
        Afirmar.Igual(null, De(z, "exp").Propio, "Sin valor propio");
    }

    [Prueba]
    public static void SiNoCambiaNadaNoSeEscribeNiSeCopia()
    {
        var (a, srv, resp, _) = Armar();
        var antes = File.ReadAllBytes(Path.Combine(srv, "Zone_2.ini"));
        var r = a.Guardar(2, "zona", new Dictionary<string, int?> { ["exp"] = 50 });
        Afirmar.Cierto(r.Ok && !r.Cambio, "Ya estaba así");
        Afirmar.Cierto(antes.SequenceEqual(File.ReadAllBytes(Path.Combine(srv, "Zone_2.ini"))), "Mismos bytes");
        Afirmar.Cierto(!Directory.Exists(resp) || Directory.GetFiles(resp).Length == 0, "Ninguna copia");
        var vacio = a.Guardar(2, "zona", new Dictionary<string, int?>());
        Afirmar.Cierto(vacio.Ok && !vacio.Cambio, "Sin cambios pedidos");
    }

    [Prueba]
    public static void LoQueNoEsValidoSeRechazaSinTocarNada()
    {
        var (a, srv, resp, _) = Armar();
        var zonaAntes = File.ReadAllBytes(Path.Combine(srv, "Zone_1.ini"));
        Afirmar.Cierto(!a.Guardar(1, "zona", new Dictionary<string, int?> { ["exp"] = -1 }).Ok, "Negativo");
        Afirmar.Cierto(!a.Guardar(1, "zona", new Dictionary<string, int?> { ["exp"] = 10001 }).Ok, "Pasa el tope");
        Afirmar.Cierto(!a.Guardar(1, "zona", new Dictionary<string, int?> { ["muerteExp"] = 101 }).Ok, "Más de 100 %");
        Afirmar.Cierto(!a.Guardar(1, "zona", new Dictionary<string, int?> { ["IsDisableTrade"] = 1 }).Ok, "Clave fuera de la lista");
        Afirmar.Cierto(!a.Guardar(1, "zona", new Dictionary<string, int?> { ["../x"] = 1 }).Ok, "Clave con ruta");
        Afirmar.Cierto(!a.Guardar(1, "global", new Dictionary<string, int?> { ["exp"] = 1 }).Ok, "Alcance desconocido");
        Afirmar.Cierto(!a.Guardar(999, "zona", new Dictionary<string, int?> { ["exp"] = 1 }).Ok, "Zona que no existe");
        Afirmar.Cierto(!a.Guardar(5, "tipo", new Dictionary<string, int?> { ["exp"] = 1 }).Ok, "BaseIni que apunta fuera de la carpeta");
        Afirmar.Cierto(zonaAntes.SequenceEqual(File.ReadAllBytes(Path.Combine(srv, "Zone_1.ini"))), "Zone_1.ini intacto");
        Afirmar.Cierto(!Directory.Exists(resp) || Directory.GetFiles(resp).Length == 0, "Ninguna copia");
        Afirmar.Cierto(!File.Exists(Path.Combine(srv, "..", "malo.ini")) && !File.Exists(Path.Combine(srv, "..", "..", "malo.ini")), "Nada creado fuera de la carpeta");
    }

    [Prueba]
    public static void ConElServidorEncendidoLaFraseAvisaQueHayQueCerrarYAbrirLaZona()
    {
        var (apagado, _, _, _) = Armar(servidor: false);
        var (encendido, _, _, _) = Armar(servidor: true);
        var a = apagado.Guardar(1, "zona", new Dictionary<string, int?> { ["exp"] = 10 });
        var e = encendido.Guardar(1, "zona", new Dictionary<string, int?> { ["exp"] = 10 });
        Afirmar.Cierto(a.Ok && e.Ok, "Las dos guardan");
        Afirmar.Cierto(a.Frase != e.Frase, "La frase cambia si el servidor está encendido");
        Afirmar.Igual(true, encendido.Leer(1)!.ServidorEncendido, "La ficha lo dice");
    }
}
