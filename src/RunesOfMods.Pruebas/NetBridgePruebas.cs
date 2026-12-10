using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using RunesOfMods.Nucleo.Servidor;

namespace RunesOfMods.Pruebas;

/// <summary>El sobre y los paquetes, contra los ejemplos de WIKI/protocolo-del-controlador.md (calculados con nbref.py).</summary>
public static class NetBridgePruebas
{
    private static byte[] Hex(string s) => Convert.FromHexString(s.Replace(" ", "").Replace("\n", ""));

    [Prueba]
    public static void EjemploEncenderIndice5()
    {
        var c = new Contadores();
        var (i, n) = c.Siguiente();
        var p = Sobre.Armar(Paquetes.Orden(Pgid.Encender, 5), Sobre.Datos, i, n);
        Afirmar.Igual(Convert.ToHexString(Hex("1c 00 00 00 00 a2 bf 00 01 00 00 00 b0 04 00 00 63 06 4f 96 34 ca db a5 05 00 00 00")), Convert.ToHexString(p), "1200 índice 5");
    }

    [Prueba]
    public static void EjemploPedirEstadoSegundoPaquete()
    {
        var c = new Contadores();
        c.Siguiente();
        var (i, n) = c.Siguiente();
        var p = Sobre.Armar(Paquetes.Orden(Pgid.PedirEstado), Sobre.Datos, i, n);
        Afirmar.Igual(Convert.ToHexString(Hex("18 00 00 00 00 a3 be 01 02 00 00 00 b8 04 00 00 63 06 4f 96 34 ca db a5")), Convert.ToHexString(p), "1208");
    }

    [Prueba]
    public static void EjemploSigoVivo()
    {
        var p = Sobre.SistemaSigoVivo(new byte[4]);
        Afirmar.Igual(Convert.ToHexString(Hex("10 00 00 00 08 17 2e ff 00 00 00 00 00 00 00 00")), Convert.ToHexString(p), "0x08");
    }

    [Prueba]
    public static void CabeceraSeComprueba()
    {
        var p = Sobre.Armar(Paquetes.Orden(Pgid.Apagar, 3), Sobre.Datos, 0, 1);
        Afirmar.Cierto(Sobre.CabeceraValida(p), "Cabecera recién armada válida");
        p[8] ^= 1;
        Afirmar.Cierto(!Sobre.CabeceraValida(p), "Cabecera alterada inválida");
    }

    [Prueba]
    public static void ContadoresDanLaVuelta()
    {
        var c = new Contadores();
        var todos = Enumerable.Range(0, 12).Select(_ => c.Siguiente()).ToList();
        Afirmar.Igual((byte)0, todos[0].Indice, "Primer índice");
        Afirmar.Igual((ushort)1, todos[0].Serie, "Primera serie");
        Afirmar.Igual((byte)9, todos[9].Indice, "Décimo índice");
        Afirmar.Igual((byte)0, todos[10].Indice, "Vuelve a 0");
        Afirmar.Igual((ushort)12, todos[11].Serie, "Serie sigue subiendo");
    }

    [Prueba]
    public static void SoloOrdenesPermitidas()
    {
        foreach (var (pgid, idx) in new (int, int?)[] { (1202, 1), (1214, 1), (1205, null), (-1, null), (Pgid.Encender, null), (Pgid.PedirEstado, 3), (Pgid.Encender, -2) })
        {
            bool lanzo = false;
            try { Paquetes.Orden(pgid, idx); } catch (ArgumentException) { lanzo = true; }
            Afirmar.Cierto(lanzo, $"Se esperaba rechazo de {pgid} con índice {idx}");
        }
    }

    public static byte[] Lista(params InfoProceso[] procesos)
    {
        // Como el controlador: reserva un elemento de más y redondea a múltiplo de 4 (lo que sobra son ceros).
        var p = new byte[(16 + (procesos.Length + 1) * Paquetes.TamanoInfo + 3) / 4 * 4];
        BinaryPrimitives.WriteInt32LittleEndian(p, Pgid.Lista);
        BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(12), procesos.Length);
        for (int i = 0; i < procesos.Length; i++) Paquetes.EscribirInfo(p.AsSpan(16 + i * Paquetes.TamanoInfo, Paquetes.TamanoInfo), procesos[i]);
        return p;
    }

    public static byte[] Estados(params (int Index, int Estado)[] filas)
    {
        var p = new byte[16 + (filas.Length + 1) * Paquetes.TamanoEstado];
        BinaryPrimitives.WriteInt32LittleEndian(p, Pgid.Estados);
        BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(12), filas.Length);
        for (int i = 0; i < filas.Length; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(16 + i * Paquetes.TamanoEstado), filas[i].Index);
            BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(16 + i * Paquetes.TamanoEstado + 12), filas[i].Estado);
        }
        return p;
    }

    [Prueba]
    public static void ListaComprimidaSeLeeConCount()
    {
        var a = new InfoProceso(0, "Inicio", "Servicios", "Cuentas", 0, 1, 0, 100, 1);
        var b = new InfoProceso(11, "Inicio", "Home", "ZONE_1 [Montañas Aulladoras]", 8, 1, 4242, 101, 10);
        var m = Paquetes.Leer(Paquetes.Descomprimir(Paquetes.Comprimir(Lista(a, b))));
        var l = (Mensaje.Lista)m;
        Afirmar.Igual(2, l.Procesos.Count, "Count manda, no el tamaño");
        Afirmar.Igual(b, l.Procesos[1], "Segundo proceso (con acentos en UTF-16)");
    }

    [Prueba]
    public static void EstadosSeLeen()
    {
        var m = (Mensaje.Estados)Paquetes.Leer(Estados((3, 301), (11, 101)));
        Afirmar.Igual(2, m.Filas.Count, "Filas");
        Afirmar.Igual(301, m.Filas[0].Estado, "Estado de la primera");
        Afirmar.Cierto(EstadoProceso.Listo(203) && !EstadoProceso.Listo(301), "Listo = 101 o 200-203");
        Afirmar.Cierto(EstadoProceso.SePuedeEncender(100) && EstadoProceso.SePuedeEncender(502) && !EstadoProceso.SePuedeEncender(101) && !EstadoProceso.SePuedeEncender(0),
            "1200 solo con 100 o 502");
    }

    // ───────── Cliente contra un controlador simulado por TCP ─────────

    [Prueba]
    public static async Task ClienteSaludaLeeYContestaVida()
    {
        var oyente = new TcpListener(IPAddress.Loopback, 0);
        oyente.Start();
        int puerto = ((IPEndPoint)oyente.LocalEndpoint).Port;
        var recibidos = new List<(byte Bandera, byte[] Datos)>();

        var servidor = Task.Run(async () =>
        {
            using var tcp = await oyente.AcceptTcpClientAsync();
            var red = tcp.GetStream();
            await red.WriteAsync(Sobre.Armar(new byte[10], Sobre.Saludo, 255, 0));
            var lista = Lista(new InfoProceso(0, "Inicio", "Servicios", "Cuentas", 0, 1, 0, 101, 1), new InfoProceso(1, "Inicio", "Home", "ZONE_1 [X]", 8, 1, 0, 100, 10));
            await red.WriteAsync(Sobre.Armar(Paquetes.Comprimir(lista), Sobre.Datos, 0, 1));
            await red.WriteAsync(Sobre.Armar(BitConverter.GetBytes(77), Sobre.SiguesVivo, 255, 0));
            // Leer dos paquetes del cliente: la respuesta de vida y el primer 1208 (el orden puede variar)
            var cab = new byte[12];
            for (int k = 0; k < 2; k++)
            {
                await red.ReadExactlyAsync(cab);
                Afirmar.Cierto(Sobre.CabeceraValida(cab), "Cabecera del cliente válida");
                var datos = new byte[Sobre.Tamano(cab) - 12];
                await red.ReadExactlyAsync(datos);
                lock (recibidos) recibidos.Add((cab[4], datos));
            }
            await red.WriteAsync(Sobre.Armar(Paquetes.Comprimir(Estados((1, 301))), Sobre.Datos, 1, 2));
            await Task.Delay(300);
        });

        await using var c = await ClienteControlador.ConectarAsync("127.0.0.1", puerto, TimeSpan.FromSeconds(5));
        Afirmar.Cierto(c.Conectado, "Conectado");
        Afirmar.Igual(2, c.Procesos.Count, "Lista leída");
        await servidor.WaitAsync(TimeSpan.FromSeconds(5));
        oyente.Stop();

        var vida = recibidos.Single(r => r.Bandera == Sobre.SigoVivo);
        Afirmar.Igual(77, BitConverter.ToInt32(vida.Datos), "Devuelve los mismos 4 bytes");
        var orden = recibidos.Single(r => r.Bandera == Sobre.Datos);
        Afirmar.Igual(Pgid.PedirEstado, BinaryPrimitives.ReadInt32LittleEndian(orden.Datos), "Pide estado sin que se le diga");
        Afirmar.Igual(EstadoProceso.Arrancando, c.Procesos[1].Estado, "El 1103 actualiza el estado");

        bool rechazo = false;
        try { await c.EncenderAsync(0); } catch (InvalidOperationException) { rechazo = true; }
        Afirmar.Cierto(rechazo, "No manda 1200 a un proceso en línea");
    }

    [Prueba]
    public static async Task ClienteSinControladorDaFraseLlana()
    {
        var oyente = new TcpListener(IPAddress.Loopback, 0);
        oyente.Start();
        int puerto = ((IPEndPoint)oyente.LocalEndpoint).Port;
        oyente.Stop();
        try
        {
            await using var c = await ClienteControlador.ConectarAsync("127.0.0.1", puerto, TimeSpan.FromSeconds(2));
            throw new FalloDePrueba("Se esperaba error");
        }
        catch (ErrorControlador e)
        {
            Afirmar.Cierto(e.SinConexion, "Marca sin conexión");
            Afirmar.Igual("El servidor del juego no contesta.", e.Frase, "Frase");
        }
    }

    // ───────── Controlador simulado que comprueba la clave, como el real ─────────

    /// <summary>
    /// La clave que traen dentro RAServerController.exe y RAServerMonitor.exe (UNIQUE_MTOC_KEY de
    /// SourceCodeVS2005\Libraries\Tools\Tools\controllerclient\PG_Controller.h). Va escrita aquí a mano,
    /// sin leer Paquetes.ClaveOrden, para que la prueba falle si alguien la cambia en el núcleo.
    /// </summary>
    private static readonly byte[] ClaveDelControlador = [99, 6, 79, 150, 52, 202, 219, 165];

    /// <summary>
    /// Saluda, manda la lista y contesta cada 1208 con un 1103, pero solo si la clave de los bytes 4 a 11
    /// es la que espera. Si no, la descarta y la anota, como el «Key error packet id» del Config.log.
    /// </summary>
    private sealed class ControladorSimulado : IAsyncDisposable
    {
        private readonly TcpListener _oyente = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _fin = new();
        private readonly byte[] _clave;
        private readonly Task _tarea;
        public readonly List<int> Aceptadas = [], Rechazadas = [];
        public int Puerto { get; }

        public ControladorSimulado(byte[] clave)
        {
            _clave = clave;
            _oyente.Start();
            Puerto = ((IPEndPoint)_oyente.LocalEndpoint).Port;
            _tarea = Task.Run(AtenderAsync);
        }

        private async Task AtenderAsync()
        {
            try
            {
                using var tcp = await _oyente.AcceptTcpClientAsync(_fin.Token);
                var red = tcp.GetStream();
                byte serie = 1;
                await red.WriteAsync(Sobre.Armar(new byte[10], Sobre.Saludo, 255, 0), _fin.Token);
                var lista = Lista(new InfoProceso(0, "Inicio", "Servicios", "Cuentas", 0, 1, 0, 100, 1));
                await red.WriteAsync(Sobre.Armar(Paquetes.Comprimir(lista), Sobre.Datos, 0, serie++), _fin.Token);
                var cab = new byte[12];
                while (!_fin.IsCancellationRequested)
                {
                    await red.ReadExactlyAsync(cab, _fin.Token);
                    var datos = new byte[Sobre.Tamano(cab) - 12];
                    await red.ReadExactlyAsync(datos, _fin.Token);
                    if (cab[4] != Sobre.Datos || datos.Length < 12) continue;
                    int pgid = BinaryPrimitives.ReadInt32LittleEndian(datos);
                    if (!datos.AsSpan(4, 8).SequenceEqual(_clave))
                    {
                        lock (Rechazadas) Rechazadas.Add(pgid);
                        continue;
                    }
                    lock (Aceptadas) Aceptadas.Add(pgid);
                    if (pgid == Pgid.PedirEstado)
                        await red.WriteAsync(Sobre.Armar(Paquetes.Comprimir(Estados((0, 101))), Sobre.Datos, 1, serie++), _fin.Token);
                }
            }
            catch (Exception e) when (e is OperationCanceledException or IOException or EndOfStreamException or SocketException or ObjectDisposedException) { }
        }

        public async ValueTask DisposeAsync()
        {
            _fin.Cancel();
            _oyente.Stop();
            try { await _tarea.WaitAsync(TimeSpan.FromSeconds(3)); } catch { }
        }
    }

    private static async Task<bool> EsperarAsync(Func<bool> condicion, TimeSpan espera)
    {
        var limite = DateTime.UtcNow + espera;
        while (!condicion()) { if (DateTime.UtcNow > limite) return false; await Task.Delay(20); }
        return true;
    }

    [Prueba]
    public static async Task ControladorAceptaLaClaveDelNucleo()
    {
        await using var sim = new ControladorSimulado(ClaveDelControlador);
        await using var c = await ClienteControlador.ConectarAsync("127.0.0.1", sim.Puerto, TimeSpan.FromSeconds(5));
        Afirmar.Cierto(await EsperarAsync(() => c.RecibioEstado, TimeSpan.FromSeconds(5)), "Llega el 1103: el controlador aceptó el 1208");
        Afirmar.Igual(EstadoProceso.EnLinea, c.Procesos[0].Estado, "El estado se actualiza");
        lock (sim.Rechazadas) Afirmar.Igual(0, sim.Rechazadas.Count, "Ninguna orden rechazada por clave");
    }

    [Prueba]
    public static async Task ControladorConOtraClaveNoContesta()
    {
        // La clave de la copia equivocada de PG_Controller.h (SourceCodeVS2019), la que causó el error 14
        await using var sim = new ControladorSimulado([19, 230, 235, 162, 169, 201, 249, 145]);
        await using var c = await ClienteControlador.ConectarAsync("127.0.0.1", sim.Puerto, TimeSpan.FromSeconds(5));
        Afirmar.Cierto(await EsperarAsync(() => { lock (sim.Rechazadas) return sim.Rechazadas.Count > 0; }, TimeSpan.FromSeconds(5)),
            "El simulado descarta el 1208 por la clave");
        await Task.Delay(300);
        Afirmar.Cierto(c.Conectado, "La conexión sigue abierta, como con el real");
        Afirmar.Cierto(!c.RecibioEstado, "Nunca llega un 1103");
        lock (sim.Aceptadas) Afirmar.Igual(0, sim.Aceptadas.Count, "Nada aceptado");
    }
}
