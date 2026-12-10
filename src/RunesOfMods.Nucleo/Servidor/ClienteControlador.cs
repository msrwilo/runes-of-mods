using System.Net.Sockets;

namespace RunesOfMods.Nucleo.Servidor;

/// <summary>Lo que el arranque necesita del controlador. La implementación real es ClienteControlador; las pruebas usan un doble.</summary>
public interface IControlador : IAsyncDisposable
{
    bool Conectado { get; }
    /// <summary>Lista del 1100 con el último estado conocido de cada proceso, por índice.</summary>
    IReadOnlyDictionary<int, InfoProceso> Procesos { get; }
    /// <summary>Jugadores por índice (1110). Solo los procesos que ya reportaron.</summary>
    IReadOnlyDictionary<int, int> Jugadores { get; }
    /// <summary>Último suceso grave (1108) de cada índice desde que se conectó.</summary>
    IReadOnlyDictionary<int, SucesoDeProceso> Sucesos { get; }
    /// <summary>
    /// Ya llegó al menos un 1103 desde que se conectó. Si el controlador rechaza la clave de las órdenes
    /// («Key error packet id» en su Config.log) nunca contesta el 1208, y esto se queda en false.
    /// </summary>
    bool RecibioEstado { get; }
    Task EncenderAsync(int index, CancellationToken ct = default);
    Task ApagarAsync(int index, CancellationToken ct = default);
    Task PedirEstadoAsync(CancellationToken ct = default);
}

/// <summary>
/// Cliente de NetBridge para el puerto 36579 (WIKI/protocolo-del-controlador.md, «Secuencia de una sesión»).
/// Conecta, espera el saludo y la lista 1100, contesta las señales de vida y pide el estado cada 2 s.
/// No manda 1200 a un proceso que no esté apagado o en error: el controlador no se protege.
/// </summary>
public sealed class ClienteControlador : IControlador
{
    public const int Puerto = 36579;
    public static readonly TimeSpan CadaEstado = TimeSpan.FromSeconds(2);

    private readonly TcpClient _tcp;
    private readonly NetworkStream _red;
    private readonly SemaphoreSlim _envio = new(1, 1);
    private readonly Contadores _contadores = new();
    private readonly CancellationTokenSource _fin = new();
    private readonly Lock _cerrojo = new();
    private readonly Dictionary<int, InfoProceso> _procesos = [];
    private readonly Dictionary<int, int> _jugadores = [];
    private readonly Dictionary<int, SucesoDeProceso> _sucesos = [];
    private readonly TaskCompletionSource _saludo = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _lista = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Task? _lectura, _sondeo;
    private volatile bool _conectado;
    private volatile bool _recibioEstado;

    /// <summary>Por qué se cortó la conexión, si se cortó.</summary>
    public string? Motivo { get; private set; }
    public event Action<Mensaje>? AlRecibir;

    private ClienteControlador(TcpClient tcp)
    {
        _tcp = tcp;
        _red = tcp.GetStream();
    }

    /// <summary>Conecta y espera el saludo y la lista. Lanza ErrorControlador con frase llana si algo falla.</summary>
    public static async Task<ClienteControlador> ConectarAsync(string host = "127.0.0.1", int puerto = Puerto,
        TimeSpan? espera = null, bool sondear = true, CancellationToken ct = default)
    {
        var tcp = new TcpClient { NoDelay = true };
        try
        {
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limite.CancelAfter(TimeSpan.FromSeconds(5));
            await tcp.ConnectAsync(host, puerto, limite.Token);
        }
        catch (Exception e) when (e is SocketException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            tcp.Dispose();
            throw new ErrorControlador(Tx.T("srv.controladorNoContesta"), $"No se pudo conectar a {host}:{puerto}: {e.Message}", sinConexion: true);
        }

        var c = new ClienteControlador(tcp);
        c._lectura = Task.Run(c.LeerAsync);
        try
        {
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limite.CancelAfter(espera ?? TimeSpan.FromSeconds(15));
            await c._saludo.Task.WaitAsync(limite.Token);
            await c._lista.Task.WaitAsync(limite.Token);
        }
        catch (Exception e)
        {
            var motivo = c.Motivo;
            await c.DisposeAsync();
            if (e is OperationCanceledException && ct.IsCancellationRequested) throw;
            if (e is ErrorControlador) throw;
            throw new ErrorControlador(Tx.T("srv.sinListaProcesos"),
                $"Sin saludo o sin 1100 a tiempo. {motivo ?? e.Message}");
        }
        c._conectado = true;
        if (sondear) c._sondeo = Task.Run(c.SondearAsync);
        return c;
    }

    public bool Conectado => _conectado;
    public bool RecibioEstado => _recibioEstado;

    public IReadOnlyDictionary<int, InfoProceso> Procesos { get { lock (_cerrojo) return new Dictionary<int, InfoProceso>(_procesos); } }
    public IReadOnlyDictionary<int, int> Jugadores { get { lock (_cerrojo) return new Dictionary<int, int>(_jugadores); } }
    public IReadOnlyDictionary<int, SucesoDeProceso> Sucesos { get { lock (_cerrojo) return new Dictionary<int, SucesoDeProceso>(_sucesos); } }

    public async Task EncenderAsync(int index, CancellationToken ct = default)
    {
        int estado;
        lock (_cerrojo)
        {
            if (!_procesos.TryGetValue(index, out var p)) throw new ArgumentException($"El controlador no tiene el proceso #{index}.");
            estado = p.Estado;
            if (!EstadoProceso.SePuedeEncender(estado))
                throw new InvalidOperationException($"No se manda 1200 a #{index}: su estado es {estado} ({EstadoProceso.EnPalabras(estado)}).");
            _sucesos.Remove(index);
            // Se marca «arrancando» ya: si el siguiente 1103 tarda, nadie vuelve a mandar 1200.
            _procesos[index] = p with { Estado = EstadoProceso.Arrancando };
        }
        await EnviarAsync(Paquetes.Orden(Pgid.Encender, index), ct);
    }

    public Task ApagarAsync(int index, CancellationToken ct = default) => EnviarAsync(Paquetes.Orden(Pgid.Apagar, index), ct);
    public Task PedirEstadoAsync(CancellationToken ct = default) => EnviarAsync(Paquetes.Orden(Pgid.PedirEstado), ct);
    public Task PedirJugadoresAsync(CancellationToken ct = default) => EnviarAsync(Paquetes.Orden(Pgid.PedirJugadores), ct);

    private async Task EnviarAsync(byte[] orden, CancellationToken ct)
    {
        if (!_conectado && _lista.Task.IsCompleted) throw new ErrorControlador(Tx.T("srv.conexionPerdida"), Motivo ?? "desconectado", sinConexion: true);
        await _envio.WaitAsync(ct);
        try
        {
            var (indice, serie) = _contadores.Siguiente();
            await _red.WriteAsync(Sobre.Armar(orden, Sobre.Datos, indice, serie), ct);
        }
        catch (IOException e)
        {
            Cortar($"Al enviar: {e.Message}");
            throw new ErrorControlador(Tx.T("srv.conexionPerdida"), e.ToString(), sinConexion: true);
        }
        finally { _envio.Release(); }
    }

    private async Task EnviarSistemaAsync(byte[] paquete)
    {
        await _envio.WaitAsync();
        try { await _red.WriteAsync(paquete, _fin.Token); }
        finally { _envio.Release(); }
    }

    private async Task LeerAsync()
    {
        var cabecera = new byte[Sobre.Cabecera];
        try
        {
            while (!_fin.IsCancellationRequested)
            {
                await _red.ReadExactlyAsync(cabecera, _fin.Token);
                if (!Sobre.CabeceraValida(cabecera)) { Cortar("Suma de cabecera equivocada: se perdió el paso de los paquetes."); return; }
                int total = Sobre.Tamano(cabecera);
                if (total < Sobre.Cabecera || total > Sobre.TamanoMaximo) { Cortar($"Tamaño de paquete no válido: {total}."); return; }
                var datos = new byte[total - Sobre.Cabecera];
                await _red.ReadExactlyAsync(datos, _fin.Token);

                switch (cabecera[4])
                {
                    case Sobre.Saludo:
                        _saludo.TrySetResult();
                        break;
                    case Sobre.SiguesVivo:
                        await EnviarSistemaAsync(Sobre.SistemaSigoVivo(datos.AsSpan(0, Math.Min(4, datos.Length))));
                        break;
                    case Sobre.SigoVivo:
                        break;
                    case Sobre.Datos:
                        Procesar(Paquetes.Leer(Paquetes.Descomprimir(datos)));
                        break;
                    case Sobre.SaludoCifrado:
                    case Sobre.DatosCifrados:
                        Cortar("El controlador mandó datos cifrados: este puerto no debería estar cifrado.");
                        return;
                    default:
                        break;   // 0x10, 0x12: el código original nunca los usa
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) when (e is IOException or EndOfStreamException or ObjectDisposedException or SocketException)
        {
            Cortar($"La conexión se cerró: {e.Message}");
        }
        catch (InvalidDataException e)
        {
            Cortar($"Paquete que no se entiende: {e.Message}");
        }
    }

    private void Procesar(Mensaje m)
    {
        lock (_cerrojo)
        {
            switch (m)
            {
                case Mensaje.Lista l:
                    foreach (var p in l.Procesos) _procesos[p.Index] = p;
                    break;
                case Mensaje.BorrarLista:
                    _procesos.Clear();
                    break;
                case Mensaje.Estados e:
                    foreach (var f in e.Filas)
                        if (_procesos.TryGetValue(f.Index, out var p))
                            _procesos[f.Index] = p with { Estado = f.Estado, Pid = f.Pid, Mundo = f.Mundo, Tipo = f.Tipo };
                    break;
                case Mensaje.Jugadores j:
                    foreach (var (k, v) in j.PorIndex) _jugadores[k] = v;
                    break;
                case Mensaje.Suceso s:
                    _sucesos[s.Datos.Index] = s.Datos;
                    break;
            }
        }
        if (m is Mensaje.Lista) _lista.TrySetResult();
        if (m is Mensaje.Estados) _recibioEstado = true;
        if (m is Mensaje.SeDetiene) Cortar("El servidor del juego avisó que se detiene.");
        AlRecibir?.Invoke(m);
    }

    private async Task SondearAsync()
    {
        try
        {
            using var reloj = new PeriodicTimer(CadaEstado);
            int vuelta = 0;
            do
            {
                await PedirEstadoAsync(_fin.Token);
                if (vuelta++ % 3 == 0) await PedirJugadoresAsync(_fin.Token);
            }
            while (await reloj.WaitForNextTickAsync(_fin.Token));
        }
        catch (Exception e) when (e is OperationCanceledException or ErrorControlador) { }
    }

    private void Cortar(string motivo)
    {
        Motivo ??= motivo;
        _conectado = false;
        _saludo.TrySetException(new ErrorControlador(Tx.T("srv.conexionCortada"), motivo));
        _lista.TrySetException(new ErrorControlador(Tx.T("srv.conexionCortada"), motivo));
        _fin.Cancel();
        try { _tcp.Close(); } catch { }
    }

    public async ValueTask DisposeAsync()
    {
        Cortar("Se cerró desde Runes Of Mods.");
        foreach (var t in new[] { _lectura, _sondeo })
            if (t is not null) try { await t; } catch { }
        _tcp.Dispose();
        _fin.Dispose();
    }
}

/// <summary>Error al hablar con el controlador, ya en palabras llanas.</summary>
public sealed class ErrorControlador(string frase, string detalle, bool sinConexion = false) : Exception(frase)
{
    public string Frase { get; } = frase;
    public string Detalle { get; } = detalle;
    public bool SinConexion { get; } = sinConexion;
}
