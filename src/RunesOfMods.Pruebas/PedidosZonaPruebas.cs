using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Permisos;
using RunesOfMods.Nucleo.Servidor;

namespace RunesOfMods.Pruebas;

/// <summary>Paso 8: Zone.exe pide una zona apagada con Server\ZoneRequest\&lt;ZoneID&gt;.txt y Runes Of Mods la abre.</summary>
public static class PedidosZonaPruebas
{
    private static readonly Tiempos Rapido = new()
    {
        Servicio = TimeSpan.FromSeconds(2), BaseDeDatos = TimeSpan.FromSeconds(2), Puerto = TimeSpan.FromSeconds(2),
        Grupo = TimeSpan.FromSeconds(2), Zona = TimeSpan.FromSeconds(2), Apagar = TimeSpan.FromSeconds(2),
        Sondeo = TimeSpan.FromMilliseconds(10), SinDato = TimeSpan.FromMilliseconds(200),
        PrimerEstado = TimeSpan.FromMilliseconds(300),
        VigilarZonas = TimeSpan.FromHours(1), VigilarPedidos = TimeSpan.FromHours(1),   // las pruebas revisan a mano
        Minuto = TimeSpan.FromMilliseconds(100), MedirZona = TimeSpan.Zero,
    };

    private sealed record Armado(ControlServidor C, ControladorFalso F, MemoriaFalsa M, string Carpeta,
        List<(string Tipo, string Frase)> Pantalla, List<(string Tipo, string Frase)> Bandeja);

    /// <summary>Servidor encendido con la zona 17 (índice 10) abierta; la 1 (índice 9) apagada. Carpeta de pedidos vacía.</summary>
    private static Armado Armar()
    {
        var s = new ServiciosFalsos();
        s.Estados[ServiciosDelJuego.BaseDeDatos] = EstadoServicioWin.Corriendo;
        s.Estados[ServiciosDelJuego.Controlador] = EstadoServicioWin.Corriendo;
        var procesos = XmlDePrueba.ComoControlador();
        for (int i = 0; i < 9; i++) procesos[i] = procesos[i] with { Estado = EstadoProceso.EnLinea, Pid = 100 + i };
        procesos[10] = procesos[10] with { Estado = EstadoProceso.EnLinea, Pid = 1010 };
        var f = new ControladorFalso(procesos);
        var m = new MemoriaFalsa();
        var carpeta = Path.Combine(Temporal.Carpeta(), ControlServidor.CarpetaPedidos);
        Directory.CreateDirectory(carpeta);
        var c = new ControlServidor(s, _ => Task.FromResult<IControlador>(f), XmlDePrueba.Lista,
            _ => Task.FromResult(new ZonaDeInicio(17, "Zona diecisiete", "Heroe")), new Bitacora(Temporal.Carpeta()), Rapido,
            memoria: m, minutosZonaVacia: () => 10, carpetaPedidos: () => carpeta);
        var pantalla = new List<(string, string)>();
        var bandeja = new List<(string, string)>();
        c.AlAvisarZona += (t, fr) => { lock (pantalla) pantalla.Add((t, fr)); };
        c.AlAvisarPedido += (t, fr) => { lock (bandeja) bandeja.Add((t, fr)); };
        return new(c, f, m, carpeta, pantalla, bandeja);
    }

    private static string Pedir(string carpeta, string nombre, string? texto = null, TimeSpan? hace = null)
    {
        var ruta = Path.Combine(carpeta, nombre);
        File.WriteAllText(ruta, texto ?? Path.GetFileNameWithoutExtension(nombre));
        if (hace is { } h) File.SetLastWriteTimeUtc(ruta, DateTime.UtcNow - h);
        return ruta;
    }

    private static string[] Atendidas(string carpeta)
    {
        var d = Path.Combine(carpeta, ControlServidor.CarpetaAtendidas);
        return Directory.Exists(d) ? Directory.GetFiles(d).Select(x => Path.GetFileName(x)).ToArray() : [];
    }

    private static async Task Hasta(Func<bool> condicion, string que)
    {
        var limite = DateTime.UtcNow.AddSeconds(5);
        while (!condicion())
        {
            if (DateTime.UtcNow > limite) throw new FalloDePrueba($"No pasó a tiempo: {que}");
            await Task.Delay(10);
        }
    }

    [Prueba]
    public static async Task PedidoNuevoAbreLaZonaAvisaYSeMueve()
    {
        var a = Armar();
        a.F.TardaListo = 100;
        var ruta = Pedir(a.Carpeta, "1.txt");
        await a.C.RevisarPedidosAsync();
        Afirmar.Cierto(a.F.Ordenes.Contains("1200 9"), "1200 a la zona 1 (índice 9)");
        Afirmar.Cierto(!File.Exists(ruta), "El pedido ya no está en ZoneRequest");
        var movidos = Atendidas(a.Carpeta);
        Afirmar.Igual(1, movidos.Length, "Un archivo en atendidas");
        Afirmar.Cierto(movidos[0].StartsWith("1-"), movidos[0]);
        Afirmar.Cierto(a.Bandeja.Any(x => x.Tipo == "info" && x.Frase.Contains("para que cruces")), "Aviso «Abriendo … para que cruces» en la bandeja");
        Afirmar.Cierto(a.Pantalla.Any(x => x.Frase.Contains("para que cruces")), "El mismo aviso en la pantalla Zonas");
        await Hasta(() => a.Bandeja.Any(x => x.Tipo == "exito"), "aviso en la bandeja de zona ya abierta");
        var z = (await a.C.ZonasAsync()).Abiertas.Single(x => x.Numero == 1);
        Afirmar.Igual(EstadoZona.Abierta, z.Estado, "La zona 1 quedó abierta");
    }

    [Prueba]
    public static async Task PedidoConCanalAbreLaZonaSinElCanal()
    {
        var a = Armar();
        Pedir(a.Carpeta, "1001.txt");
        await a.C.RevisarPedidosAsync();
        Afirmar.Cierto(a.F.Ordenes.Contains("1200 9"), "1001 % 1000 = zona 1");
    }

    [Prueba]
    public static async Task PedidoDeZonaYaAbiertaSoloSeMueve()
    {
        var a = Armar();
        Pedir(a.Carpeta, "17.txt");
        await a.C.RevisarPedidosAsync();
        Afirmar.Igual(0, a.F.Ordenes.Count, "Ninguna orden");
        Afirmar.Igual(0, a.Bandeja.Count, "Sin aviso");
        Afirmar.Igual(1, Atendidas(a.Carpeta).Length, "Movido a atendidas");
        Afirmar.Igual(0, Directory.GetFiles(a.Carpeta).Length, "ZoneRequest quedó vacía");
    }

    [Prueba]
    public static async Task DosPedidosDeLaMismaZonaAbrenUnaVez()
    {
        var a = Armar();
        a.F.TardaListo = 500;
        Pedir(a.Carpeta, "1.txt");
        Pedir(a.Carpeta, "1001.txt");
        await a.C.RevisarPedidosAsync();
        Afirmar.Igual(1, a.F.Ordenes.Count(o => o == "1200 9"), "Un solo 1200");
        Afirmar.Igual(1, a.Bandeja.Count(x => x.Tipo == "info"), "Un solo aviso de «Abriendo»");
        Afirmar.Igual(2, Atendidas(a.Carpeta).Length, "Los dos movidos");
    }

    [Prueba]
    public static async Task PedidoViejoNoAbreYSeAparta()
    {
        var a = Armar();
        Pedir(a.Carpeta, "1.txt", hace: TimeSpan.FromMinutes(10));
        await a.C.RevisarPedidosAsync();
        Afirmar.Igual(0, a.F.Ordenes.Count, "No abre la zona");
        Afirmar.Igual(0, a.Bandeja.Count, "Sin aviso");
        var movidos = Atendidas(a.Carpeta);
        Afirmar.Cierto(movidos.Length == 1 && movidos[0].StartsWith("1-viejo-"), string.Join(",", movidos));
    }

    [Prueba]
    public static async Task SinMemoriaAvisaYSeMueve()
    {
        var a = Armar();
        a.M.Libres = 500;
        Pedir(a.Carpeta, "1.txt");
        await a.C.RevisarPedidosAsync();
        Afirmar.Igual(0, a.F.Ordenes.Count, "No abre la zona");
        Afirmar.Cierto(a.Bandeja.Any(x => x.Tipo == "aviso" && x.Frase.Contains("memoria") && x.Frase.Contains("para que cruces")),
            string.Join(" | ", a.Bandeja.Select(x => x.Frase)));
        Afirmar.Igual(1, Atendidas(a.Carpeta).Length, "Movido a atendidas");
    }

    [Prueba]
    public static async Task ArchivoQueNoEsPedidoSeApartaSinAbrir()
    {
        var a = Armar();
        Pedir(a.Carpeta, "hola.txt", "x");
        await a.C.RevisarPedidosAsync();
        Afirmar.Igual(0, a.F.Ordenes.Count, "No abre nada");
        var movidos = Atendidas(a.Carpeta);
        Afirmar.Cierto(movidos.Length == 1 && movidos[0].StartsWith("hola-no-entendido-"), string.Join(",", movidos));
    }

    [Prueba]
    public static async Task ZonaQueNoEnciendeAvisaEnLaBandeja()
    {
        var a = Armar();
        a.F.Fallan.Add(9);
        Pedir(a.Carpeta, "1.txt");
        await a.C.RevisarPedidosAsync();
        await Hasta(() => a.Bandeja.Any(x => x.Tipo == "peligro"), "aviso de fallo en la bandeja");
        Afirmar.Cierto(a.Bandeja.Single(x => x.Tipo == "peligro").Frase.Contains("no vas a poder cruzar"), "Dice que no se puede cruzar");
    }

    [Prueba]
    public static async Task AbrirAManoNoAvisaEnLaBandeja()
    {
        var a = Armar();
        await a.C.AbrirZonaAsync(1);
        await Hasta(() => a.Pantalla.Any(x => x.Tipo == "exito"), "aviso de zona abierta en la pantalla");
        Afirmar.Igual(0, a.Bandeja.Count, "Lo abierto a mano no sale en la bandeja");
    }

    [Prueba]
    public static async Task SinCarpetaNoPasaNada()
    {
        var a = Armar();
        Directory.Delete(a.Carpeta);
        await a.C.RevisarPedidosAsync();
        Afirmar.Igual(0, a.F.Ordenes.Count, "Ninguna orden");
    }
}
