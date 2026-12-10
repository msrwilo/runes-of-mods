using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Datos;
using RunesOfMods.Nucleo.Permisos;
using RunesOfMods.Nucleo.Servidor;

namespace RunesOfMods.Pruebas;

/// <summary>Un trozo del RAServerController.xml real (21 nov 2026), con sus rarezas: dos mundos, la 109 y la 162.</summary>
public static class XmlDePrueba
{
    private static string E(string region, string grupo, string nombre, string exe, string cmd) => $"""
        <Class Type="ServerXML" Version="1.0">
            <Member Name="RegionName">{region}</Member>
            <Member Name="GroupName">{grupo}</Member>
            <Member Name="ServerName">{nombre}</Member>
            <Member Name="ExePath">E:\Games\ROM\{exe}</Member>
            <Member Name="CmdLine">{cmd}</Member>
            <Member Name="Disabled">false</Member>
        </Class>
        """;

    public static readonly string Texto = "<SerializableClass Type=\"ControllerXML\" Version=\"1.0\"><Collection Name=\"Servers\">" + string.Concat(
        E("Inicio", "Servicios", "Cuentas", @"Server\Account.exe", "Account.ini"),              // 0
        E("Inicio", "Servicios", "Lista Servidores", @"Server\ServerList.exe", "Serverlist.ini"), // 1
        E("Inicio", "Servicios", "Switch", @"Server\Switch.exe", "Switch.ini"),                // 2
        E("Inicio", "Servicios", "Proxy", @"Server\Proxy.exe", "Proxy.ini"),                   // 3
        E("Inicio", "Servicios", "Master", @"Server\Master.exe", "Master.ini"),                // 4
        E("Inicio", "Servicios", "Centro de Jugadores", @"Server\PlayerCenter.exe", "PlayerCenter.ini"), // 5
        E("Inicio", "Servicios", "Centro de Datos", @"Server\DataCenter.exe", "DataCenter.ini"), // 6
        E("Inicio", "Servicios", "Particion", @"Server\Partition.exe", "Partition.ini"),       // 7
        E("Inicio", "Servicios", "Chat", @"Server\Chat.exe", "Chat.ini"),                      // 8
        E("Inicio", "Home", "ZONE_1 [Montañas Aulladoras]", @"Server\Zone.exe", "Zone_1.INI"),  // 9
        E("Candara", "Zona", "ZONE_17 [Zona diecisiete]", @"Server\Zone.exe", "Zone_17.INI"),   // 10
        E("Candara", "Instancia Mundial", "ZONE_109 [Habitación General (Ystra)]", @"Server\Zone.exe", "Zone_111.INI"), // 11
        E("Candara", "Instancia Mundial", "ZONE_111 [Habitación Del Lider (Ystra)]", @"Server\Zone.exe", "Zone_111.INI"), // 12
        E("Gerador", "Instancia", "ZONE_162 [Los Pilares De Morfán (Fácil)]", @"Server\Zone.exe", "Zone_162.INI"), // 13
        E("Gerador", "Instancia", "ZONE_162 [Los Pilares De Morfán (Fácil)]", @"Server\Zone.exe", "Zone_162.INI"), // 14
        E("AtlasBG", "Service", "Switch", @"ServerBG\Switch.exe", "Switch.ini"),               // 15
        E("AtlasBG", "Service", "Gateway", @"ServerBG\Gateway.exe", "Gateway.ini"),            // 16
        E("AtlasBG", "PvP", "ZONE_402 [Siege War (World)]", @"ServerBG\Zone.exe", "Zone_402.INI") // 17
    ) + "</Collection></SerializableClass>";

    public static ListaControlador Lista() => ListaControlador.DesdeTexto(Texto, @"E:\Games\ROM\Server");

    public static List<InfoProceso> ComoControlador(int estado = EstadoProceso.Apagado) =>
        Lista().Entradas.Select(e => new InfoProceso(e.Index, e.Region, e.Grupo, e.Nombre, e.OrdenArranque, 1, 0, estado, 0)).ToList();
}

public static class ListaControladorPruebas
{
    [Prueba]
    public static void SoloElMundoPrincipalYEnOrden()
    {
        var b = XmlDePrueba.Lista().Base();
        Afirmar.Igual(9, b.Count, "Nueve servidores base en Server\\ (sin los de ServerBG)");
        Afirmar.Igual("0,0,1,2,3,4,4,6,6", string.Join(",", b.Select(e => e.OrdenArranque)), "Grupos en orden");
        Afirmar.Cierto(b.All(e => e.Index <= 8), "Ninguno del segundo mundo");
    }

    [Prueba]
    public static void ZonasConSusRarezas()
    {
        var l = XmlDePrueba.Lista();
        Afirmar.Igual(9, l.Zona(1)?.Index, "Zona 1");
        Afirmar.Igual(10, l.Zona(17)?.Index, "Zona 17");
        Afirmar.Nulo(l.Zona(109), "La 109 apunta a Zone_111: no se puede encender");
        Afirmar.Igual(12, l.Zona(111)?.Index, "La 111 es la que se llama ZONE_111");
        Afirmar.Igual(13, l.Zona(162)?.Index, "La 162 repetida: la primera");
        Afirmar.Nulo(l.Zona(402), "La 402 es del segundo mundo");
        Afirmar.Igual("Montañas Aulladoras", ListaControlador.NombreLegible(l.Zona(1)!.Nombre), "Nombre entre corchetes");
    }

    [Prueba]
    public static void CompararDetectaDiferencias()
    {
        var l = XmlDePrueba.Lista();
        Afirmar.Igual(0, l.Comparar(XmlDePrueba.ComoControlador()).Count, "Iguales");
        var otra = XmlDePrueba.ComoControlador();
        otra[10] = otra[10] with { Nombre = "ZONE_18 [Otra]" };
        otra.RemoveAt(17);
        var d = l.Comparar(otra);
        Afirmar.Cierto(d.Any(x => x.Contains("ZONE_18")), "Nombre cambiado");
        Afirmar.Cierto(d.Any(x => x.Contains("17 procesos")), "Cuenta distinta");
    }
}

// ───────── Dobles ─────────

public sealed class ServiciosFalsos : IServiciosWindows
{
    public readonly Dictionary<string, EstadoServicioWin> Estados = new()
    {
        [ServiciosDelJuego.BaseDeDatos] = EstadoServicioWin.Detenido,
        [ServiciosDelJuego.Controlador] = EstadoServicioWin.Detenido,
    };
    public readonly List<string> Hechos = [];
    public bool SinPermiso { get; set; }

    public EstadoServicioWin Estado(string s) { lock (Estados) return Estados[s]; }
    public void Encender(string s)
    {
        if (SinPermiso) throw new UnauthorizedAccessException("Acceso denegado");
        lock (Estados) { Hechos.Add("encender " + s); Estados[s] = EstadoServicioWin.Corriendo; }
    }
    public void Apagar(string s) { lock (Estados) { Hechos.Add("apagar " + s); Estados[s] = EstadoServicioWin.Detenido; } }
}

public sealed class ControladorFalso : IControlador
{
    private readonly Dictionary<int, InfoProceso> _p;
    public readonly List<string> Ordenes = [];
    public int TardaListo { get; set; } = 30;
    /// <summary>Índices que se caen al encender (502).</summary>
    public HashSet<int> Fallan { get; } = [];

    public ControladorFalso(IEnumerable<InfoProceso> procesos) => _p = procesos.ToDictionary(p => p.Index);

    public bool Conectado { get; set; } = true;
    /// <summary>false = imita un controlador que descarta las órdenes por la clave: nunca contesta el 1208.</summary>
    public bool RecibioEstado { get; set; } = true;
    public IReadOnlyDictionary<int, InfoProceso> Procesos { get { lock (_p) return new Dictionary<int, InfoProceso>(_p); } }
    /// <summary>Jugadores por índice, como los contaría el controlador (1110). Vacío = ninguna zona ha dicho nada.</summary>
    public readonly Dictionary<int, int> PonerJugadores = [];
    public IReadOnlyDictionary<int, int> Jugadores { get { lock (PonerJugadores) return new Dictionary<int, int>(PonerJugadores); } }
    public IReadOnlyDictionary<int, SucesoDeProceso> Sucesos => new Dictionary<int, SucesoDeProceso>();

    public Task EncenderAsync(int index, CancellationToken ct = default)
    {
        lock (_p)
        {
            if (!EstadoProceso.SePuedeEncender(_p[index].Estado)) throw new InvalidOperationException($"1200 a #{index} en estado {_p[index].Estado}");
            Ordenes.Add($"1200 {index}");
            _p[index] = _p[index] with { Estado = EstadoProceso.Arrancando };
        }
        _ = Task.Delay(TardaListo).ContinueWith(_ => { lock (_p) _p[index] = _p[index] with { Estado = Fallan.Contains(index) ? EstadoProceso.Error : EstadoProceso.EnLinea }; });
        return Task.CompletedTask;
    }

    public Task ApagarAsync(int index, CancellationToken ct = default)
    {
        lock (_p) { Ordenes.Add($"1201 {index}"); _p[index] = _p[index] with { Estado = EstadoProceso.Deteniendose }; }
        _ = Task.Delay(TardaListo).ContinueWith(_ => { lock (_p) _p[index] = _p[index] with { Estado = EstadoProceso.Apagado }; });
        return Task.CompletedTask;
    }

    public void Poner(int index, int estado) { lock (_p) _p[index] = _p[index] with { Estado = estado }; }

    public Task PedirEstadoAsync(CancellationToken ct = default) => Task.CompletedTask;
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public static class ControlServidorPruebas
{
    private static readonly Tiempos Rapido = new()
    {
        Servicio = TimeSpan.FromSeconds(2), BaseDeDatos = TimeSpan.FromSeconds(2), Puerto = TimeSpan.FromSeconds(2),
        Grupo = TimeSpan.FromSeconds(2), Zona = TimeSpan.FromSeconds(2), Apagar = TimeSpan.FromSeconds(2),
        Sondeo = TimeSpan.FromMilliseconds(10), SinDato = TimeSpan.FromMilliseconds(200),
        PrimerEstado = TimeSpan.FromMilliseconds(300),
    };

    private static (ControlServidor C, ServiciosFalsos S, ControladorFalso F, List<Progreso> Vistos) Armar(
        List<InfoProceso>? procesos = null, int zona = 17, string? xml = null)
    {
        var s = new ServiciosFalsos();
        var f = new ControladorFalso(procesos ?? XmlDePrueba.ComoControlador());
        var bit = new Bitacora(Temporal.Carpeta());
        var lista = xml is null ? XmlDePrueba.Lista() : ListaControlador.DesdeTexto(xml, @"E:\Games\ROM\Server");
        var c = new ControlServidor(s,
            _ => s.Estado(ServiciosDelJuego.Controlador) == EstadoServicioWin.Corriendo
                ? Task.FromResult<IControlador>(f)
                : throw new ErrorControlador("El servidor del juego no contesta.", "puerto cerrado", sinConexion: true),
            () => lista,
            _ => s.Estado(ServiciosDelJuego.BaseDeDatos) == EstadoServicioWin.Corriendo
                ? Task.FromResult(new ZonaDeInicio(zona, $"Zona {zona}", "Heroe"))
                : throw new ErrorBaseDeDatos("La base de datos no está encendida.", "sin conexión", true),
            bit, Rapido);
        var vistos = new List<Progreso>();
        c.AlCambiar += p => { lock (vistos) vistos.Add(p); };
        return (c, s, f, vistos);
    }

    [Prueba]
    public static async Task EnciendeEnOrdenDesdeApagado()
    {
        var (c, s, f, vistos) = Armar();
        Afirmar.Igual("apagado", (await c.ConsultarAsync()).Estado, "Al principio");
        Afirmar.Cierto(c.Encender(), "Arranca");
        Afirmar.Cierto(!c.Encender(), "Una sola operación a la vez");
        await c.Esperar().WaitAsync(TimeSpan.FromSeconds(10));

        Afirmar.Igual("listo", c.Progreso.Estado, $"Estado final ({c.Progreso.Frase})");
        Afirmar.Igual($"encender {ServiciosDelJuego.BaseDeDatos},encender {ServiciosDelJuego.Controlador}", string.Join(",", s.Hechos), "Base de datos antes que el controlador");
        // Base del mundo principal por grupos, luego la zona 17 (índice 10). Nada del segundo mundo.
        var orden = f.Ordenes.Select(o => int.Parse(o.Split(' ')[1])).ToList();
        Afirmar.Igual("0,1,2,3,4,5,6,7,8,10", string.Join(",", orden.Take(2).Order().Concat(orden.Skip(2).Take(3)).Concat(orden.Skip(5).Take(2).Order()).Concat(orden.Skip(7))), "Órdenes 1200");
        Afirmar.Cierto(c.Progreso.Pasos.All(p => p.Estado == EstadoPaso.Listo), "Los tres pasos listos");
        Afirmar.Cierto(vistos.Any(v => v.Estado == "encendiendo"), "Avisó «encendiendo»");
        Afirmar.Igual("listo", (await c.ConsultarAsync()).Estado, "Consultar después dice listo");
    }

    [Prueba]
    public static async Task NoMandaOrdenesSiLaListaNoCoincide()
    {
        var procesos = XmlDePrueba.ComoControlador();
        procesos[10] = procesos[10] with { Nombre = "ZONE_18 [Otra]" };
        var (c, _, f, _) = Armar(procesos);
        c.Encender();
        await c.Esperar().WaitAsync(TimeSpan.FromSeconds(10));
        Afirmar.Igual("aviso", c.Progreso.Estado, "Queda en aviso");
        Afirmar.Igual(0, f.Ordenes.Count, "Ninguna orden");
        Afirmar.Cierto(c.Progreso.Frase!.Contains("no coincide"), "Lo dice");
    }

    [Prueba]
    public static async Task NoRepiteLoQueYaCorre()
    {
        var procesos = XmlDePrueba.ComoControlador();
        for (int i = 0; i < 9; i++) procesos[i] = procesos[i] with { Estado = EstadoProceso.EnLinea };
        procesos[10] = procesos[10] with { Estado = EstadoProceso.Arrancando };
        var (c, s, f, _) = Armar(procesos);
        s.Estados[ServiciosDelJuego.BaseDeDatos] = EstadoServicioWin.Corriendo;
        s.Estados[ServiciosDelJuego.Controlador] = EstadoServicioWin.Corriendo;
        c.Encender();
        await Task.Delay(100);
        f.Poner(10, EstadoProceso.EnLinea);   // la zona que ya arrancaba termina sola
        await c.Esperar().WaitAsync(TimeSpan.FromSeconds(10));
        Afirmar.Igual(0, s.Hechos.Count, "No toca servicios que ya corrían");
        Afirmar.Igual(0, f.Ordenes.Count, $"Ninguna orden: {string.Join(", ", f.Ordenes)}");
        Afirmar.Igual("listo", c.Progreso.Estado, $"Termina listo ({c.Progreso.Frase})");
    }

    [Prueba]
    public static async Task ZonaQueNoEstaEnLaLista()
    {
        var (c, _, f, _) = Armar(zona: 109);
        c.Encender();
        await c.Esperar().WaitAsync(TimeSpan.FromSeconds(10));
        Afirmar.Igual("aviso", c.Progreso.Estado, "Aviso");
        Afirmar.Cierto(c.Progreso.Frase!.Contains("109"), "Nombra la zona");
        Afirmar.Igual(EstadoPaso.Fallo, c.Progreso.Pasos.Single(p => p.Clave == "zona").Estado, "Falla el paso de la zona");
        Afirmar.Cierto(!f.Ordenes.Contains("1200 11") && !f.Ordenes.Contains("1200 12"), "No enciende la 111 por error");
    }

    [Prueba]
    public static async Task ZonaQueSeCae()
    {
        var (c, _, f, _) = Armar();
        f.Fallan.Add(10);
        c.Encender();
        await c.Esperar().WaitAsync(TimeSpan.FromSeconds(10));
        Afirmar.Igual("aviso", c.Progreso.Estado, "Aviso");
        Afirmar.Cierto(c.Progreso.Frase!.Contains("no encendió"), c.Progreso.Frase);
    }

    [Prueba]
    public static async Task CancelarApagaLoQueEncendio()
    {
        var procesos = XmlDePrueba.ComoControlador();
        procesos[0] = procesos[0] with { Estado = EstadoProceso.EnLinea };   // ya corría: no se toca
        var (c, s, f, _) = Armar(procesos);
        f.TardaListo = 200;
        c.Encender();
        await Task.Delay(300);
        Afirmar.Cierto(c.Cancelar(), "Se puede cancelar");
        await c.Esperar().WaitAsync(TimeSpan.FromSeconds(10));
        Afirmar.Igual("apagado", c.Progreso.Estado, $"Queda apagado ({c.Progreso.Frase})");
        Afirmar.Cierto(!f.Ordenes.Contains("1201 0"), "No apaga lo que ya corría antes");
        Afirmar.Cierto(f.Ordenes.Contains("1201 1"), "Apaga lo que encendió");
        Afirmar.Igual(EstadoServicioWin.Detenido, s.Estado(ServiciosDelJuego.Controlador), "Controlador apagado");
        Afirmar.Igual(EstadoServicioWin.Detenido, s.Estado(ServiciosDelJuego.BaseDeDatos), "Base de datos apagada");
    }

    [Prueba]
    public static async Task ApagarTodoDeArribaAbajo()
    {
        var procesos = XmlDePrueba.ComoControlador(EstadoProceso.EnLinea);
        procesos[13] = procesos[13] with { Estado = EstadoProceso.Apagado };
        var (c, s, f, _) = Armar(procesos);
        s.Estados[ServiciosDelJuego.BaseDeDatos] = EstadoServicioWin.Corriendo;
        s.Estados[ServiciosDelJuego.Controlador] = EstadoServicioWin.Corriendo;
        Afirmar.Cierto(c.ApagarTodo(), "Arranca");
        await c.Esperar().WaitAsync(TimeSpan.FromSeconds(10));
        Afirmar.Igual("apagado", c.Progreso.Estado, $"Apagado ({c.Progreso.Frase})");
        var orden = f.Ordenes.Select(o => int.Parse(o.Split(' ')[1])).ToList();
        Afirmar.Cierto(!orden.Contains(13), "No manda 1201 a lo apagado");
        Afirmar.Cierto(orden.IndexOf(10) < orden.IndexOf(16) && orden.IndexOf(16) < orden.IndexOf(4) && orden.IndexOf(4) < orden.IndexOf(0),
            "Zonas, luego Gateway (7), Master (3) y Cuentas (0)");
        Afirmar.Igual($"apagar {ServiciosDelJuego.Controlador},apagar {ServiciosDelJuego.BaseDeDatos}", string.Join(",", s.Hechos), "Servicios al final");
    }

    [Prueba]
    public static async Task SinPermisoLoDiceLlano()
    {
        var (c, s, _, _) = Armar();
        s.SinPermiso = true;
        c.Encender();
        await c.Esperar().WaitAsync(TimeSpan.FromSeconds(10));
        Afirmar.Igual("aviso", c.Progreso.Estado, "Aviso");
        Afirmar.Cierto(c.Progreso.Frase!.Contains("permiso"), c.Progreso.Frase);
    }

    [Prueba]
    public static async Task ProbarNoMandaOrdenes()
    {
        var (c, s, f, _) = Armar();
        var r = await c.ProbarAsync();
        Afirmar.Cierto(r.Ok, r.Frase);
        Afirmar.Igual(0, f.Ordenes.Count, "Ninguna orden al controlador");
        Afirmar.Igual(10, r.IndexZona, "Índice de la zona del personaje");
        Afirmar.Igual(2, r.Encendieron.Count, "Dice qué servicios encendió");
    }
}

public static class ClaveRechazadaPruebas
{
    private static readonly Tiempos Rapido = new()
    {
        Servicio = TimeSpan.FromSeconds(2), BaseDeDatos = TimeSpan.FromSeconds(2), Puerto = TimeSpan.FromSeconds(2),
        Grupo = TimeSpan.FromSeconds(30), Zona = TimeSpan.FromSeconds(30), Apagar = TimeSpan.FromSeconds(30),
        Sondeo = TimeSpan.FromMilliseconds(10), SinDato = TimeSpan.FromMilliseconds(200),
        PrimerEstado = TimeSpan.FromMilliseconds(300),
    };

    private static (ControlServidor C, ControladorFalso F) Armar(bool serviciosEncendidos = false)
    {
        var s = new ServiciosFalsos();
        if (serviciosEncendidos)
        {
            s.Estados[ServiciosDelJuego.BaseDeDatos] = EstadoServicioWin.Corriendo;
            s.Estados[ServiciosDelJuego.Controlador] = EstadoServicioWin.Corriendo;
        }
        var f = new ControladorFalso(XmlDePrueba.ComoControlador()) { RecibioEstado = false };
        var c = new ControlServidor(s,
            _ => Task.FromResult<IControlador>(f),
            XmlDePrueba.Lista,
            _ => Task.FromResult(new ZonaDeInicio(17, "Zona 17", "Heroe")),
            new Bitacora(Temporal.Carpeta()), Rapido);
        return (c, f);
    }

    [Prueba]
    public static async Task EncenderFallaEnseguidaSiNoLlegaEstado()
    {
        var (c, f) = Armar();
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        Afirmar.Cierto(c.Encender(), "Empieza");
        await c.Esperar().WaitAsync(TimeSpan.FromSeconds(10));
        reloj.Stop();
        Afirmar.Igual("aviso", c.Progreso.Estado, "Termina en aviso");
        Afirmar.Igual("El servidor no acepta las órdenes de Runes Of Mods.", c.Progreso.Frase, "Frase llana");
        Afirmar.Igual(EstadoPaso.Fallo, c.Progreso.Pasos.Single(p => p.Clave == "servidor").Estado, "Falla el paso del servidor");
        Afirmar.Igual(0, f.Ordenes.Count, "No manda ningún 1200 a ciegas");
        Afirmar.Cierto(reloj.Elapsed < TimeSpan.FromSeconds(5), $"No espera al límite del grupo ({reloj.Elapsed.TotalSeconds:0.0} s)");
    }

    [Prueba]
    public static async Task ProbarLoDiceSinEsperar()
    {
        var (c, f) = Armar();
        var r = await c.ProbarAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Afirmar.Cierto(!r.Ok, "No sale bien");
        Afirmar.Igual("El servidor no acepta las órdenes de Runes Of Mods.", r.Frase, "Frase llana");
        Afirmar.Igual(0, f.Ordenes.Count, "Ninguna orden");
    }

    [Prueba]
    public static async Task ApagarTodoNoEsperaLos210Segundos()
    {
        var (c, f) = Armar(serviciosEncendidos: true);
        f.Poner(0, EstadoProceso.EnLinea);
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        Afirmar.Cierto(c.ApagarTodo(), "Empieza");
        await c.Esperar().WaitAsync(TimeSpan.FromSeconds(10));
        Afirmar.Cierto(reloj.Elapsed < TimeSpan.FromSeconds(5), $"Sale pronto ({reloj.Elapsed.TotalSeconds:0.0} s)");
        Afirmar.Cierto(c.Progreso.Frase!.Contains("no acepta las órdenes"), c.Progreso.Frase);
        Afirmar.Igual(0, f.Ordenes.Count, "No manda 1201 que se iban a rechazar");
    }
}

public static class OrdenesServidorPruebas
{
    [Prueba]
    public static async Task SinPreparacionNoEnciende()
    {
        var dir = Temporal.Carpeta();
        var s = new ServiciosFalsos();
        var o = new Ordenes(new AlmacenAjustes(Path.Combine(dir, "ajustes.json")), new Bitacora(dir), _ => new BaseFalsa(),
            servicios: s, conectar: _ => throw new ErrorControlador("x", "x", true));
        var r = await o.AtenderAsync(Puente.Leer("""{"orden":"servidor.encender"}""")!);
        Afirmar.Cierto(r!.ToString()!.Contains("ok = False"), "Rechaza sin preparación");
        Afirmar.Igual(0, s.Hechos.Count, "No toca servicios");
    }

    [Prueba]
    public static void PuenteAceptaLasOrdenesDelServidor()
    {
        foreach (var x in new[] { "servidor.estado", "servidor.probar", "servidor.encender", "servidor.cancelar", "servidor.apagar" })
            Afirmar.Igual(x, Puente.Leer($$"""{"orden":"{{x}}"}""")?.Orden, x);
    }
}
