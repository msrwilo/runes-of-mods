using RunesOfMods.Nucleo.Datos;
using RunesOfMods.Nucleo.Permisos;

namespace RunesOfMods.Nucleo.Servidor;

public enum EstadoServicioWin { NoExiste, Detenido, Arrancando, Corriendo, Deteniendose, Otro }

/// <summary>Encender y apagar los dos servicios de Windows (con el permiso del paso 4). La implementación vive en la aplicación.</summary>
public interface IServiciosWindows
{
    EstadoServicioWin Estado(string servicio);
    /// <summary>Lanza UnauthorizedAccessException si falta el permiso.</summary>
    void Encender(string servicio);
    void Apagar(string servicio);
}

public enum EstadoPaso { Espera, Curso, Listo, Fallo }

public sealed record Paso(string Clave, string Titulo, EstadoPaso Estado, string? Detalle = null);

/// <summary>Lo que ve Inicio: uno de los seis estados del flujo, la lista de pasos y una frase.</summary>
/// <param name="Cuenta">Segundos que faltan para apagar tras cerrar el juego, o null si no hay cuenta atrás.</param>
public sealed record Progreso(string Estado, IReadOnlyList<Paso> Pasos, string? Frase = null, bool Operando = false, int? Cuenta = null);

/// <summary>Lo que Ajustes dice sobre el juego. Se lee cada vez, por si Wilo lo cambia con el servidor encendido.</summary>
public sealed record OpcionesJuego(bool ApagarAlCerrar, bool AbrirXpadder);

/// <summary>Lo que dice la hoja «Apagar todo» antes de confirmar.</summary>
/// <param name="SeSabe">false si no se pudo preguntar quién está conectado (base de datos apagada o sin contestar).</param>
public sealed record AntesDeApagar(bool JuegoAbierto, IReadOnlyList<string> Invitados, bool SeSabe);

/// <summary>Zona en la que se abre el juego (la del personaje elegido) y su nombre.</summary>
public sealed record ZonaDeInicio(int Numero, string Nombre, string? Personaje);

/// <summary>Tiempos de espera. Las pruebas los acortan.</summary>
public sealed record Tiempos
{
    public TimeSpan Servicio { get; init; } = TimeSpan.FromSeconds(90);
    public TimeSpan BaseDeDatos { get; init; } = TimeSpan.FromSeconds(90);
    public TimeSpan Puerto { get; init; } = TimeSpan.FromSeconds(45);
    public TimeSpan Grupo { get; init; } = TimeSpan.FromMinutes(3);
    public TimeSpan Zona { get; init; } = TimeSpan.FromMinutes(6);
    /// <summary>El controlador mata a los 180 s lo que no se cerró solo; se espera un poco más.</summary>
    public TimeSpan Apagar { get; init; } = TimeSpan.FromSeconds(210);
    public TimeSpan Sondeo { get; init; } = TimeSpan.FromMilliseconds(700);
    public TimeSpan SinDato { get; init; } = TimeSpan.FromSeconds(8);
    /// <summary>
    /// Cuánto se espera el primer 1103 tras conectar. El 1208 sale cada 2 s, así que 10 s son cinco intentos.
    /// Si no llega, el controlador está rechazando las órdenes y no tiene caso esperar los 3 min de un grupo.
    /// </summary>
    public TimeSpan PrimerEstado { get; init; } = TimeSpan.FromSeconds(10);
    /// <summary>Cuánto se espera a que aparezca el proceso del juego después de abrirlo.</summary>
    public TimeSpan AbrirJuego { get; init; } = TimeSpan.FromSeconds(45);
    /// <summary>Cada cuánto se mira si el juego sigue abierto.</summary>
    public TimeSpan VigilarJuego { get; init; } = TimeSpan.FromSeconds(1);
    /// <summary>
    /// Tiempo seguido sin ningún proceso del juego para darlo por cerrado. Cubre que Client.exe
    /// abra otro proceso y se cierre (V6, sin verificar) sin que se crea que el juego terminó.
    /// </summary>
    public TimeSpan JuegoCerrado { get; init; } = TimeSpan.FromSeconds(5);
    /// <summary>Espera antes de apagar al cerrar el juego (flujo: «Apagando en 30 s»), por si se vuelve a entrar.</summary>
    public TimeSpan Gracia { get; init; } = TimeSpan.FromSeconds(30);
    /// <summary>Cuánto se espera a que el juego se cierre al «Apagar todo» antes de seguir con el servidor.</summary>
    public TimeSpan CerrarJuego { get; init; } = TimeSpan.FromSeconds(15);
    /// <summary>Cada cuánto se revisan las zonas vacías (paso 7). El controlador cuenta jugadores cada 3 s.</summary>
    public TimeSpan VigilarZonas { get; init; } = TimeSpan.FromSeconds(15);
    /// <summary>Lo que vale «un minuto» de Ajustes (minutosZonaVacia). Las pruebas lo acortan.</summary>
    public TimeSpan Minuto { get; init; } = TimeSpan.FromMinutes(1);
    /// <summary>Cuánto después de abrir una zona se anota su memoria en la bitácora (V4): ya cargó su mapa.</summary>
    public TimeSpan MedirZona { get; init; } = TimeSpan.FromSeconds(60);
    /// <summary>Paso 8: cada cuánto se mira Server\ZoneRequest por pedidos de zona.</summary>
    public TimeSpan VigilarPedidos { get; init; } = TimeSpan.FromSeconds(1);
    /// <summary>Paso 8: Zone.exe espera la zona pedida hasta 180 s. Un pedido más viejo ya no lo espera nadie y no se abre.</summary>
    public TimeSpan Pedido { get; init; } = TimeSpan.FromSeconds(180);
}

/// <summary>
/// Encender, apagar y saber el estado del servidor por la ruta A (Arranque del servidor):
/// base de datos → controlador → servidores base del mundo principal por grupos → zona del personaje → juego.
/// Una sola operación a la vez. Todo lo que pasa queda en la bitácora.
/// Paso 6: «Jugar» abre el juego al final; al cerrarlo, cuenta 30 s y apaga todo si nadie más está
/// conectado. «Encender sin jugar» (modo anfitrión) no apaga al cerrar el juego.
/// </summary>
public sealed partial class ControlServidor(
    IServiciosWindows servicios,
    Func<CancellationToken, Task<IControlador>> conectar,
    Func<ListaControlador> leerLista,
    Func<CancellationToken, Task<ZonaDeInicio>> zonaDeInicio,
    Bitacora bitacora,
    Tiempos? tiempos = null,
    IJuego? juego = null,
    Func<CancellationToken, Task<IReadOnlyList<string>>>? invitados = null,
    Func<OpcionesJuego>? opciones = null,
    IMemoria? memoria = null,
    Func<int>? minutosZonaVacia = null,
    Func<CancellationToken, Task<IReadOnlyDictionary<int, string>>>? nombresZonas = null,
    Func<string?>? carpetaPedidos = null,
    Action? antesDeEncender = null)
{
    private readonly Tiempos _t = tiempos ?? new Tiempos();
    private readonly Lock _cerrojo = new();
    private readonly SemaphoreSlim _conexion = new(1, 1);
    private IControlador? _controlador;
    private CancellationTokenSource? _cancelar;
    private Task? _operacion;
    private Progreso _progreso = new("apagado", []);

    // Paso 6: juego abierto, cuenta atrás y vigilancia
    /// <summary>true tras «Jugar»: al cerrar el juego se apaga (si Ajustes lo dice). «Encender sin jugar» lo pone en false.</summary>
    private bool _armado;
    /// <summary>Hora (UTC) en que se apaga si nadie lo deja encendido. null = sin cuenta atrás.</summary>
    private DateTime? _apagarA;
    private DateTime? _sinJuegoDesde;
    private string _firmaJuego = "";
    private bool _abrioXpadder;
    private Task? _vigilancia;
    private readonly CancellationTokenSource _finVigilancia = new();

    public event Action<Progreso>? AlCambiar;
    public Progreso Progreso { get { lock (_cerrojo) return _progreso; } }
    public bool Operando { get { lock (_cerrojo) return _operacion is { IsCompleted: false }; } }

    // ───────────── Estado ─────────────

    /// <summary>Mira qué está encendido sin cambiar nada. Si hay una operación en curso, devuelve su progreso.</summary>
    public async Task<Progreso> ConsultarAsync(CancellationToken ct = default)
    {
        if (Operando || EnCuentaAtras) return Progreso;
        try
        {
            if (servicios.Estado(ServiciosDelJuego.Controlador) != EstadoServicioWin.Corriendo)
                return Poner(new("apagado", []));
            var c = await ControladorAsync(intentos: 1, ct);
            var lista = leerLista();
            var procesos = c.Procesos;
            var baseMundo = lista.Base();
            bool baseLista = baseMundo.All(e => procesos.TryGetValue(e.Index, out var p) && EstadoProceso.Listo(p.Estado));
            bool algoCorre = procesos.Values.Any(p => EstadoProceso.Corre(p.Estado));
            if (!algoCorre) return Poner(new("apagado", []));

            ZonaDeInicio? zona = null;
            if (servicios.Estado(ServiciosDelJuego.BaseDeDatos) == EstadoServicioWin.Corriendo)
                try { zona = await zonaDeInicio(ct); } catch (ErrorBaseDeDatos) { }
            var entradaZona = zona is null ? null : lista.Zona(zona.Numero);
            bool zonaLista = entradaZona is not null && procesos.TryGetValue(entradaZona.Index, out var pz) && EstadoProceso.Listo(pz.Estado);
            // Paso 7: con zonas abiertas a mano, basta con que haya alguna zona del mundo lista.
            int zonasListas = lista.Entradas.Count(e => e.EsZona && lista.EsDelMundo(e) && procesos.TryGetValue(e.Index, out var p) && EstadoProceso.Listo(p.Estado));
            string? fraseZona = zonaLista ? Tx.T("srv.zona", ("nombre", zona!.Nombre)) : zonasListas > 0 ? (zonasListas == 1 ? Tx.T("srv.unaZonaAbierta") : Tx.T("srv.zonasAbiertas", ("n", zonasListas))) : null;

            if (baseLista && zonasListas > 0)
                return JuegoAbierto()
                    ? Poner(new("jugando", [], Tx.T("srv.jugando", ("zona", fraseZona))))
                    : Poner(new("listo", [], Tx.T("srv.encendido", ("zona", fraseZona))));
            return Poner(new("aviso", [], Tx.T("srv.aMedias")));
        }
        catch (ErrorControlador e)
        {
            bitacora.Aviso("servidor.estado", e.Frase, e.Detalle);
            return Poner(new("aviso", [], Tx.T("srv.noContestaEncendido")));
        }
    }

    // ───────────── Prueba de solo lectura (plan, paso 5: primera prueba en vivo) ─────────────

    public sealed record ResultadoPrueba(bool Ok, string Frase, int EnXml, int EnControlador, IReadOnlyList<string> Diferencias,
        int Corriendo, ZonaDeInicio? Zona, int? IndexZona, string? NombreZonaControlador, IReadOnlyList<string> Encendieron);

    /// <summary>
    /// Enciende los dos servicios si hace falta, se conecta, lee el saludo y la lista 1100 y la compara con el XML.
    /// No le manda ninguna orden al controlador más que «pedir estado».
    /// </summary>
    public async Task<ResultadoPrueba> ProbarAsync(CancellationToken ct = default)
    {
        if (Operando) return new(false, Tx.T("srv.esperaTermine"), 0, 0, [], 0, null, null, null, []);
        var encendieron = new List<string>();
        try
        {
            foreach (var s in ServiciosDelJuego.Todos)
                if (await AsegurarServicioAsync(s, ct)) encendieron.Add(ServiciosDelJuego.Nombre(s));
            var lista = leerLista();
            var c = await ControladorAsync(intentos: (int)(_t.Puerto / TimeSpan.FromSeconds(1)), ct);
            await ComprobarQueAceptaAsync(c, ct);
            var procesos = c.Procesos;
            var dif = lista.Comparar(procesos.Values.ToList());
            ZonaDeInicio? zona = null;
            try { zona = await EsperarBaseDeDatosAsync(ct); } catch (ErrorBaseDeDatos) { }
            var entrada = zona is null ? null : lista.Zona(zona.Numero);
            string? nombreCtrl = entrada is not null && procesos.TryGetValue(entrada.Index, out var pz) ? pz.Nombre : null;
            int corriendo = procesos.Values.Count(p => EstadoProceso.Corre(p.Estado));

            var detalle = $"XML: {lista.Entradas.Count} · controlador: {procesos.Count} · corriendo: {corriendo}\n" +
                          $"Zona del personaje: {zona?.Numero} → índice {entrada?.Index} «{entrada?.Nombre}» / controlador «{nombreCtrl}»\n" +
                          $"Base del mundo: {string.Join(", ", lista.Base().Select(e => $"#{e.Index} {e.NombreEjecutable} g{e.OrdenArranque} {Palabra(procesos, e.Index)}"))}\n" +
                          (dif.Count == 0 ? "Sin diferencias." : "Diferencias:\n" + string.Join("\n", dif));
            bool ok = dif.Count == 0 && entrada is not null && nombreCtrl == entrada.Nombre;
            var frase = ok
                ? Tx.T("srv.prueba.bien")
                : dif.Count > 0 ? Tx.T("srv.prueba.noCoincide")
                : entrada is null ? Tx.T("srv.prueba.zonaFalta", ("zona", zona is null ? "" : $" ({zona.Numero})"))
                : Tx.T("srv.prueba.algoNoCuadra");
            bitacora.Escribir(ok ? Nivel.Info : Nivel.Aviso, "servidor.probar", frase, detalle);
            return new(ok, frase, lista.Entradas.Count, procesos.Count, dif, corriendo, zona, entrada?.Index, nombreCtrl, encendieron);
        }
        catch (Exception e) when (e is ErrorControlador or UnauthorizedAccessException or ErrorServicio or IOException or System.Xml.XmlException)
        {
            var (frase, det) = Explicar(e);
            bitacora.Error("servidor.probar", frase, det);
            return new(false, frase, 0, 0, [], 0, null, null, null, encendieron);
        }
    }

    // ───────────── Encender ─────────────

    /// <summary>«Encender sin jugar» (modo anfitrión): enciende y no apaga al cerrar el juego. False si ya hay una operación.</summary>
    public bool Encender() => Iniciar(jugar: false);

    /// <summary>«Jugar»: enciende lo que falte, abre el juego y apaga al cerrarlo. False si ya hay una operación.</summary>
    public bool Jugar() => Iniciar(jugar: true);

    private bool Iniciar(bool jugar)
    {
        lock (_cerrojo)
        {
            if (_operacion is { IsCompleted: false }) return false;
            _apagarA = null;
            _armado = jugar;
            _cancelar = new CancellationTokenSource();
            var ct = _cancelar.Token;
            _operacion = Task.Run(() => EncenderAsync(ct, jugar));
        }
        Vigilar();
        return true;
    }

    /// <summary>Cancelar: detiene el arranque y apaga lo que esta vez se encendió (flujo, Inicio).</summary>
    public bool Cancelar()
    {
        lock (_cerrojo)
        {
            if (_operacion is not { IsCompleted: false } || _cancelar is null || _progreso.Estado != "encendiendo") return false;
            _cancelar.Cancel();
            return true;
        }
    }

    public Task Esperar() { lock (_cerrojo) return _operacion ?? Task.CompletedTask; }

    private sealed class Registro
    {
        public bool BaseDeDatos, Controlador;
        public readonly List<EntradaControlador> Procesos = [];
    }

    private List<Paso> _pasos = [];

    private void Marcar(string clave, EstadoPaso estado, string? detalle = null, string? titulo = null)
    {
        lock (_cerrojo)
        {
            _pasos = _pasos.Select(p => p.Clave == clave ? p with { Estado = estado, Detalle = detalle, Titulo = titulo ?? p.Titulo } : p).ToList();
            _progreso = _progreso with { Pasos = _pasos };
        }
        Avisar();
    }

    private async Task EncenderAsync(CancellationToken ct, bool jugar)
    {
        var hecho = new Registro();
        lock (_cerrojo)
        {
            _pasos =
            [
                new("base", Tx.T("srv.paso.base"), EstadoPaso.Espera),
                new("servidor", Tx.T("srv.paso.servidor"), EstadoPaso.Espera),
                new("zona", Tx.T("srv.paso.zona"), EstadoPaso.Espera),
            ];
            if (jugar) _pasos.Add(new("juego", Tx.T("srv.paso.juego"), EstadoPaso.Espera));
            _progreso = new("encendiendo", _pasos, null, true);
        }
        Avisar();
        bitacora.Info("servidor.encender", jugar ? Tx.T("srv.log.encenderJugar") : Tx.T("srv.log.encenderSolo"));
        // Lo que tiene que estar listo antes de que el servidor lea sus archivos (los scripts de Resource\luascript).
        // Si falla, se anota y se sigue: no es motivo para no encender.
        try { antesDeEncender?.Invoke(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            bitacora.Aviso("servidor.antesDeEncender", e.Message, e.ToString());
        }
        string paso = "base";
        try
        {
            // 1. Base de datos: el servicio y que conteste (de paso se lee la zona del personaje)
            Marcar("base", EstadoPaso.Curso, Tx.T("srv.encendiendo"));
            hecho.BaseDeDatos = await AsegurarServicioAsync(ServiciosDelJuego.BaseDeDatos, ct);
            var zona = await EsperarBaseDeDatosAsync(ct);
            Marcar("base", EstadoPaso.Listo);
            Marcar("zona", EstadoPaso.Espera, null, zona.Personaje is { } pj ? Tx.T("srv.zonaDePersonaje", ("personaje", pj), ("nombre", zona.Nombre)) : Tx.T("srv.zonaDeTuPersonaje", ("nombre", zona.Nombre)));

            // 2. Controlador y servidores base, por grupos
            paso = "servidor";
            Marcar("servidor", EstadoPaso.Curso, Tx.T("srv.encendiendo"));
            hecho.Controlador = await AsegurarServicioAsync(ServiciosDelJuego.Controlador, ct);
            var lista = leerLista();
            var c = await ControladorAsync(intentos: (int)(_t.Puerto / TimeSpan.FromSeconds(1)), ct);
            await ComprobarQueAceptaAsync(c, ct);
            var dif = lista.Comparar(c.Procesos.Values.ToList());
            if (dif.Count > 0)
                throw new FalloArranque(Tx.T("srv.listaNoCoincide"),
                    string.Join("\n", dif));

            var baseMundo = lista.Base();
            int listos = 0;
            foreach (var grupo in baseMundo.GroupBy(e => e.OrdenArranque).OrderBy(g => g.Key))
            {
                var entradas = grupo.ToList();
                Marcar("servidor", EstadoPaso.Curso, Tx.T("srv.arrancando", ("nombres", Tx.Unir(entradas.Select(e => e.Nombre))), ("n", listos + 1), ("total", baseMundo.Count)));
                // Dentro de un grupo, como máximo 4 a la vez (StartupOrder del Monitor)
                foreach (var tanda in entradas.Chunk(4))
                {
                    foreach (var e in tanda) if (await EncenderProcesoAsync(c, e, ct)) hecho.Procesos.Add(e);
                    foreach (var e in tanda) await EsperarListoAsync(c, e, _t.Grupo, ct);
                }
                listos += entradas.Count;
            }
            Marcar("servidor", EstadoPaso.Listo);

            // 3. Zona del personaje (ZoneID % 1000, ya resuelto en LectorJuego)
            paso = "zona";
            var entrada = lista.Zona(zona.Numero)
                ?? throw new FalloArranque(Tx.T("srv.zonaNoEnLista", ("nombre", zona.Nombre), ("numero", zona.Numero)),
                    $"No hay una entrada con Zone_{zona.Numero}.ini en el mundo principal.");
            Marcar("zona", EstadoPaso.Curso, Tx.T("srv.cargandoZona"));
            if (await EncenderProcesoAsync(c, entrada, ct)) hecho.Procesos.Add(entrada);
            await EsperarListoAsync(c, entrada, _t.Zona, ct);
            Marcar("zona", EstadoPaso.Listo);
            bitacora.Info("servidor.encender", Tx.T("srv.log.encendidoZona", ("nombre", zona.Nombre)), zona: zona.Numero);

            // 4. El juego (solo con «Jugar»)
            if (jugar)
            {
                paso = "juego";
                await AbrirJuegoAsync(ct);
            }

            lock (_cerrojo) _progreso = jugar
                ? new("jugando", _pasos, Tx.T("srv.jugandoEn", ("nombre", zona.Nombre)))
                : new("listo", _pasos, Tx.T("srv.encendidoYa", ("nombre", zona.Nombre)));
            Avisar();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            bitacora.Aviso("servidor.cancelar", Tx.T("srv.log.cancelado"));
            await DeshacerAsync(hecho);
        }
        catch (Exception e)
        {
            var (frase, detalle) = Explicar(e);
            Marcar(paso, EstadoPaso.Fallo, frase);
            lock (_cerrojo) _progreso = new("aviso", _pasos, frase);
            Avisar();
            bitacora.Error("servidor.encender", frase, detalle);
        }
    }

    /// <summary>Abre Client.exe (si no está abierto ya) y Xpadder (si Ajustes lo pide), y espera a ver el proceso del juego.</summary>
    private async Task AbrirJuegoAsync(CancellationToken ct)
    {
        if (juego is null) throw new FalloArranque(Tx.T("srv.sinJuego"), "Sin IJuego.");
        Marcar("juego", EstadoPaso.Curso, Tx.T("srv.abriendoJuego"));
        if (juego.Procesos().Count == 0)
        {
            try { juego.Abrir(); }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or System.ComponentModel.Win32Exception)
            {
                throw new FalloArranque(Tx.T("srv.juegoNoEncontrado"), e.ToString());
            }
            bitacora.Info("juego.abrir", Tx.T("srv.log.juegoAbierto"));
        }
        else bitacora.Info("juego.abrir", Tx.T("srv.log.juegoYaAbierto"), string.Join(", ", juego.Procesos()));

        if (opciones?.Invoke().AbrirXpadder == true)
        {
            try
            {
                if (juego.AbrirXpadder())
                {
                    lock (_cerrojo) _abrioXpadder = true;
                    bitacora.Info("xpadder.abrir", Tx.T("srv.log.xpadderAbierto"));
                }
            }
            catch (Exception e) { bitacora.Aviso("xpadder.abrir", Tx.T("srv.log.xpadderNoAbrio"), e.ToString()); }
        }

        var limite = DateTime.UtcNow + _t.AbrirJuego;
        while (juego.Procesos().Count == 0)
        {
            if (DateTime.UtcNow > limite)
                throw new FalloArranque(Tx.T("srv.juegoNoAbrio"),
                    $"Ningún proceso del juego a los {_t.AbrirJuego.TotalSeconds:0} s de abrir Client.exe.");
            await Task.Delay(_t.Sondeo, ct);
        }
        Marcar("juego", EstadoPaso.Listo);
    }

    /// <summary>Manda 1200 solo si el estado lo permite. Devuelve true si lo encendió esta vez.</summary>
    private async Task<bool> EncenderProcesoAsync(IControlador c, EntradaControlador e, CancellationToken ct)
    {
        var limite = DateTime.UtcNow + _t.SinDato;
        while (true)
        {
            int s = EstadoDe(c, e);
            if (EstadoProceso.Listo(s) || s == EstadoProceso.Arrancando) return false;
            if (EstadoProceso.SePuedeEncender(s))
            {
                await c.EncenderAsync(e.Index, ct);
                bitacora.Info("servidor.proceso", Tx.T("srv.log.encendio", ("nombre", e.Nombre)), $"1200 al índice {e.Index}", e.Zona);
                return true;
            }
            if (s == EstadoProceso.Deshabilitado)
                throw new FalloArranque(Tx.T("srv.procesoDeshabilitado", ("nombre", e.Nombre)), $"Índice {e.Index}, estado 300.");
            if (s is EstadoProceso.Lento or EstadoProceso.Desconectado or EstadoProceso.SinRespuesta)
                throw new FalloArranque(Tx.T("srv.procesoNoResponde", ("nombre", e.Nombre)),
                    $"Índice {e.Index}, estado {s} ({EstadoProceso.EnPalabras(s)}).");
            // Sin dato todavía o deteniéndose: esperar
            if (s == EstadoProceso.SinDato && DateTime.UtcNow > limite)
                throw new FalloArranque(Tx.T("srv.sinEstado"), $"Índice {e.Index} sigue sin dato.");
            if (!c.Conectado) throw new ErrorControlador(Tx.T("srv.conexionPerdida"), "desconectado al encender", sinConexion: true);
            await Task.Delay(_t.Sondeo, ct);
        }
    }

    private async Task EsperarListoAsync(IControlador c, EntradaControlador e, TimeSpan espera, CancellationToken ct)
    {
        var limite = DateTime.UtcNow + espera;
        while (true)
        {
            int s = EstadoDe(c, e);
            if (EstadoProceso.Listo(s)) return;
            if (c.Sucesos.TryGetValue(e.Index, out var suceso))
                throw new FalloArranque(Tx.T(e.EsZona ? "srv.zonaNoEncendio" : "srv.procesoNoEncendio", ("nombre", e.EsZona ? Legible(e) : e.Nombre)),
                    $"Suceso {suceso.Tipo} a las {suceso.Hora}: {suceso.Mensaje}");
            if (s == EstadoProceso.Error)
                throw new FalloArranque(Tx.T(e.EsZona ? "srv.zonaNoEncendio" : "srv.procesoNoEncendio", ("nombre", e.EsZona ? Legible(e) : e.Nombre)),
                    $"Índice {e.Index} quedó en error (502).");
            if (!c.Conectado) throw new ErrorControlador(Tx.T("srv.conexionPerdida"), "desconectado esperando «listo»", sinConexion: true);
            if (DateTime.UtcNow > limite)
                throw new FalloArranque(Tx.T(e.EsZona ? "srv.zonaTardo" : "srv.procesoTardo", ("nombre", e.EsZona ? Legible(e) : e.Nombre)),
                    $"Índice {e.Index}, estado {s} ({EstadoProceso.EnPalabras(s)}) tras {espera.TotalSeconds:0} s.");
            await Task.Delay(_t.Sondeo, ct);
        }
    }

    /// <summary>
    /// Espera el primer 1103. Sin él, el controlador está descartando las órdenes (clave equivocada):
    /// se falla enseguida en vez de esperar 180 s a que un proceso diga «listo».
    /// </summary>
    private async Task ComprobarQueAceptaAsync(IControlador c, CancellationToken ct)
    {
        var limite = DateTime.UtcNow + _t.PrimerEstado;
        while (!c.RecibioEstado)
        {
            if (!c.Conectado) throw new ErrorControlador(Tx.T("srv.conexionPerdida"), "desconectado esperando el primer estado (1103)", sinConexion: true);
            if (DateTime.UtcNow > limite)
                throw new ErrorControlador(Tx.T("srv.noAcepta"),
                    $"Se conectó y mandó su lista, pero no contestó ningún «pedir estado» (1208) en {_t.PrimerEstado.TotalSeconds:0} s. " +
                    @"Lo más probable es que rechace la clave de las órdenes: busca «Key error packet id» en Server\Controller\Log\<fecha>\Config.log.");
            await Task.Delay(_t.Sondeo, ct);
        }
    }

    private static int EstadoDe(IControlador c, EntradaControlador e) =>
        c.Procesos.TryGetValue(e.Index, out var p) ? p.Estado : EstadoProceso.SinDato;

    private static string Palabra(IReadOnlyDictionary<int, InfoProceso> procesos, int index) =>
        procesos.TryGetValue(index, out var p) ? EstadoProceso.EnPalabras(p.Estado) : "no está";

    private static string Legible(EntradaControlador e) => ListaControlador.NombreLegible(e.Nombre) ?? e.Nombre;

    // ───────────── Apagar ─────────────

    /// <summary>Apagar todo: zonas y servidores (de los dos mundos) del grupo 8 al 0, luego controlador y base de datos.</summary>
    public bool ApagarTodo() => IniciarApagado(Tx.T("srv.log.apagarEmpezo"));

    private bool IniciarApagado(string motivo)
    {
        lock (_cerrojo)
        {
            if (_operacion is { IsCompleted: false }) return false;
            _apagarA = null;
            _armado = false;
            _cancelar = new CancellationTokenSource();
            CancelarAperturas();
            _operacion = Task.Run(() => ApagarAsync(null, motivo));
            return true;
        }
    }

    /// <summary>Al cancelar: solo lo que se encendió esta vez.</summary>
    private Task DeshacerAsync(Registro hecho) => ApagarAsync(hecho);

    private async Task ApagarAsync(Registro? solo, string? motivo = null)
    {
        lock (_cerrojo) _progreso = new("apagando", [], solo is null ? Tx.T("srv.apagandoTodo") : Tx.T("srv.cancelando"), true);
        Avisar();
        bitacora.Info("servidor.apagar", solo is null ? motivo ?? Tx.T("srv.log.apagarEmpezo") : Tx.T("srv.log.apagaLoEncendido"));
        try
        {
            // El juego primero: si sigue abierto, se le pide que se cierre (la hoja ya lo avisó).
            if (solo is null && JuegoAbierto()) await CerrarJuegoAsync();

            if (servicios.Estado(ServiciosDelJuego.Controlador) == EstadoServicioWin.Corriendo)
            {
                IControlador? c = null;
                try { c = await ControladorAsync(intentos: 5, CancellationToken.None); }
                catch (ErrorControlador e) when (solo is not null) { bitacora.Aviso("servidor.apagar", e.Frase, e.Detalle); }

                if (c is not null)
                {
                    await ComprobarQueAceptaAsync(c, CancellationToken.None);
                    var lista = leerLista();
                    var porIndex = lista.Entradas.ToDictionary(e => e.Index);
                    var objetivo = solo is not null
                        ? solo.Procesos.Select(e => e.Index).ToHashSet()
                        : c.Procesos.Values.Where(p => EstadoProceso.Corre(p.Estado)).Select(p => p.Index).ToHashSet();

                    foreach (var grupo in objetivo.GroupBy(i => c.Procesos.TryGetValue(i, out var p) ? p.OrdenArranque : 8).OrderByDescending(g => g.Key))
                    {
                        var indices = grupo.ToList();
                        lock (_cerrojo) _progreso = _progreso with { Frase = Tx.T("srv.apagandoNombres", ("nombres", Nombres(indices, c))) };
                        Avisar();
                        foreach (var i in indices)
                            if (c.Procesos.TryGetValue(i, out var p) && EstadoProceso.Corre(p.Estado))
                            {
                                await c.ApagarAsync(i);
                                bitacora.Info("servidor.proceso", Tx.T("srv.log.apago", ("nombre", p.Nombre)), $"1201 al índice {i}", porIndex.TryGetValue(i, out var en) ? en.Zona : null);
                            }
                        await EsperarApagadosAsync(c, indices);
                    }
                }
            }

            // Servicios: en una cancelación, solo los que encendió el arranque
            if (solo is null || solo.Controlador) await ApagarServicioAsync(ServiciosDelJuego.Controlador);
            if (solo is null || solo.BaseDeDatos) await ApagarServicioAsync(ServiciosDelJuego.BaseDeDatos);

            CerrarXpadderSiLoAbrio();
            lock (_cerrojo) _progreso = new("apagado", [], solo is null ? Tx.T("srv.todoApagado") : Tx.T("srv.cancelado"));
            Avisar();
            bitacora.Info("servidor.apagar", solo is null ? Tx.T("srv.todoApagado") : Tx.T("srv.log.cancelacionTerminada"));
        }
        catch (Exception e)
        {
            var (frase, detalle) = Explicar(e);
            frase = Tx.T("srv.noSePudoApagar", ("frase", frase));
            lock (_cerrojo) _progreso = new("aviso", [], frase);
            Avisar();
            bitacora.Error("servidor.apagar", frase, detalle);
        }
        finally
        {
            await CerrarConexionAsync();
        }
    }

    private async Task EsperarApagadosAsync(IControlador c, IReadOnlyList<int> indices)
    {
        var limite = DateTime.UtcNow + _t.Apagar;
        while (true)
        {
            var pendientes = indices.Where(i => c.Procesos.TryGetValue(i, out var p) && EstadoProceso.Corre(p.Estado)).ToList();
            if (pendientes.Count == 0) return;
            if (!c.Conectado) throw new ErrorControlador(Tx.T("srv.conexionPerdidaApagando"), "desconectado al apagar", sinConexion: true);
            if (DateTime.UtcNow > limite)
                throw new FalloArranque(Tx.T("srv.noSeApagoATiempo", ("nombres", Nombres(pendientes, c))), $"Índices {string.Join(", ", pendientes)} siguen corriendo tras {_t.Apagar.TotalSeconds:0} s.");
            await Task.Delay(_t.Sondeo);
        }
    }

    private static string Nombres(IEnumerable<int> indices, IControlador c)
    {
        var n = indices.Select(i => c.Procesos.TryGetValue(i, out var p) ? (ListaControlador.NombreLegible(p.Nombre) ?? p.Nombre) : $"#{i}").ToList();
        return n.Count <= 3 ? string.Join(Tx.T("comun.coma"), n) : Tx.T("srv.nombresMas", ("lista", string.Join(Tx.T("comun.coma"), n.Take(3))), ("n", n.Count - 3));
    }

    private async Task CerrarJuegoAsync()
    {
        lock (_cerrojo) _progreso = _progreso with { Frase = Tx.T("srv.cerrandoJuego") };
        Avisar();
        try { juego!.Cerrar(); }
        catch (Exception e) { bitacora.Aviso("juego.cerrar", Tx.T("srv.log.noSePudoPedirCierre"), e.ToString()); }
        var limite = DateTime.UtcNow + _t.CerrarJuego;
        while (JuegoAbierto() && DateTime.UtcNow < limite) await Task.Delay(_t.Sondeo);
        if (JuegoAbierto())
            bitacora.Aviso("juego.cerrar", Tx.T("srv.log.juegoNoCerro"),
                string.Join(", ", juego!.Procesos()));
        else bitacora.Info("juego.cerrar", Tx.T("srv.log.juegoCerradoParaApagar"));
    }

    private void CerrarXpadderSiLoAbrio()
    {
        lock (_cerrojo)
        {
            if (!_abrioXpadder) return;
            _abrioXpadder = false;
        }
        try { juego?.CerrarXpadder(); bitacora.Info("xpadder.cerrar", Tx.T("srv.log.xpadderCerrado")); }
        catch (Exception e) { bitacora.Aviso("xpadder.cerrar", Tx.T("srv.log.xpadderNoCerro"), e.ToString()); }
    }

    // ───────────── Juego: vigilar, cuenta atrás y dejar encendido (paso 6) ─────────────

    private bool JuegoAbierto() => juego is not null && juego.Procesos().Count > 0;

    private bool EnCuentaAtras { get { lock (_cerrojo) return _apagarA is not null; } }

    /// <summary>Empieza a mirar el juego cada segundo (una sola vez). La aplicación lo llama al abrir.</summary>
    public void Vigilar()
    {
        lock (_cerrojo)
        {
            _vigilanciaZonas ??= Task.Run(VigilarZonasAsync);
            if (carpetaPedidos is not null) _vigilanciaPedidos ??= Task.Run(VigilarPedidosAsync);
            if (juego is null || _vigilancia is not null) return;
            _vigilancia = Task.Run(VigilarAsync);
        }
    }

    /// <summary>Deja de vigilar (al salir de la aplicación y en las pruebas).</summary>
    public void DejarDeVigilar() => _finVigilancia.Cancel();

    private async Task VigilarAsync()
    {
        while (!_finVigilancia.IsCancellationRequested)
        {
            try { await RevisarJuegoAsync(); }
            catch (Exception e) { bitacora.Aviso("juego.vigilar", Tx.T("srv.log.noSePudoVigilar"), e.ToString()); }
            try { await Task.Delay(_t.VigilarJuego, _finVigilancia.Token); }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task RevisarJuegoAsync()
    {
        var procesos = juego!.Procesos();
        bool abierto = procesos.Count > 0;
        // Qué procesos del juego corren y con qué pid: queda en la bitácora para comprobar V6.
        var firma = string.Join(", ", procesos);
        if (firma != _firmaJuego)
        {
            _firmaJuego = firma;
            bitacora.Info("juego.procesos", abierto ? Tx.T("srv.log.procesosJuego", ("firma", firma)) : Tx.T("srv.log.sinProcesos"));
        }

        string estado;
        bool operando;
        DateTime? apagarA;
        lock (_cerrojo) { estado = _progreso.Estado; operando = _operacion is { IsCompleted: false }; apagarA = _apagarA; }
        if (operando) { _sinJuegoDesde = null; return; }

        if (abierto)
        {
            _sinJuegoDesde = null;
            if (apagarA is not null)
            {
                lock (_cerrojo) { _apagarA = null; _progreso = new("jugando", [], Tx.T("srv.volvisteAbrir")); }
                Avisar();
                bitacora.Info("servidor.apagar", Tx.T("srv.log.volvioAbrir"));
            }
            else if (estado == "listo")
            {
                lock (_cerrojo) _progreso = new("jugando", [], Tx.T("srv.juegoAbierto"));
                Avisar();
            }
            return;
        }

        if (estado == "jugando")
        {
            _sinJuegoDesde ??= DateTime.UtcNow;
            if (DateTime.UtcNow - _sinJuegoDesde < _t.JuegoCerrado) return;
            _sinJuegoDesde = null;
            AlCerrarJuego();
            return;
        }

        if (apagarA is { } limite)
        {
            int faltan = (int)Math.Ceiling((limite - DateTime.UtcNow).TotalSeconds);
            if (faltan > 0)
            {
                bool cambio;
                lock (_cerrojo)
                {
                    cambio = _apagarA == limite && _progreso.Cuenta != faltan;
                    if (cambio) _progreso = _progreso with { Cuenta = faltan, Frase = Tx.T("srv.apagandoEn", ("n", faltan)) };
                }
                if (cambio) Avisar();
                return;
            }
            lock (_cerrojo)
            {
                if (_apagarA != limite) return;   // alguien pulsó «Dejar encendido» justo ahora
                _apagarA = null;
            }
            await TerminarCuentaAsync();
        }
    }

    /// <summary>Flujo, «Qué pasa al cerrar el juego».</summary>
    private void AlCerrarJuego()
    {
        bitacora.Info("juego.cerrar", Tx.T("srv.log.juegoCerrado"));
        CerrarXpadderSiLoAbrio();
        bool apagarAlCerrar = opciones?.Invoke().ApagarAlCerrar ?? true;
        int segundos = (int)Math.Ceiling(_t.Gracia.TotalSeconds);
        string? quedaEncendido = null;
        lock (_cerrojo)
        {
            if (!_armado) quedaEncendido = Tx.T("srv.cerrasteSinJugar");
            else if (!apagarAlCerrar) quedaEncendido = Tx.T("srv.cerrasteSegunAjustes");

            if (quedaEncendido is not null) _progreso = new("listo", [], quedaEncendido);
            else
            {
                _apagarA = DateTime.UtcNow + _t.Gracia;
                _progreso = new("listo", [], Tx.T("srv.apagandoEn", ("n", segundos)), false, segundos);
            }
        }
        Avisar();
        if (quedaEncendido is not null) bitacora.Info("servidor.apagar", quedaEncendido);
        else bitacora.Info("servidor.apagar", Tx.T("srv.log.apagarSiNadie", ("n", segundos)));
    }

    /// <summary>Fin de la cuenta atrás: si hay alguien más conectado no se apaga; si no se puede saber, tampoco.</summary>
    private async Task TerminarCuentaAsync()
    {
        IReadOnlyList<string> quienes;
        try { quienes = invitados is null ? [] : await invitados(CancellationToken.None); }
        catch (Exception e)
        {
            var frase = Tx.T("srv.noSePudoRevisarConectados");
            lock (_cerrojo) { _armado = false; _progreso = new("aviso", [], frase); }
            Avisar();
            bitacora.Aviso("servidor.apagar", frase, e.ToString());
            return;
        }
        if (quienes.Count > 0)
        {
            var frase = Tx.T(quienes.Count == 1 ? "srv.sigueUno" : "srv.siguenVarios", ("nombres", Juntar(quienes)));
            lock (_cerrojo) { _armado = false; _progreso = new("listo", [], frase); }
            Avisar();
            bitacora.Info("servidor.apagar", frase);
            return;
        }
        IniciarApagado(Tx.T("srv.log.cerroYNadieMas"));
    }

    /// <summary>«Dejar encendido» durante la cuenta atrás. False si no había cuenta atrás.</summary>
    public bool DejarEncendido()
    {
        lock (_cerrojo)
        {
            if (_apagarA is null) return false;
            _apagarA = null;
            _armado = false;
            _progreso = new("listo", [], Tx.T("srv.quedaEncendido"));
        }
        Avisar();
        bitacora.Info("servidor.dejar", Tx.T("srv.log.dejoEncendido"));
        return true;
    }

    /// <summary>Para la hoja «Apagar todo»: si el juego está abierto y quién más está conectado.</summary>
    public async Task<AntesDeApagar> AntesDeApagarAsync(CancellationToken ct = default)
    {
        bool abierto = JuegoAbierto();
        if (invitados is null || servicios.Estado(ServiciosDelJuego.BaseDeDatos) != EstadoServicioWin.Corriendo)
            return new(abierto, [], invitados is not null);
        try { return new(abierto, await invitados(ct), true); }
        catch (ErrorBaseDeDatos e)
        {
            bitacora.Aviso("servidor.conectados", Tx.T("srv.log.noSePudoLeerConectados"), e.Detalle);
            return new(abierto, [], false);
        }
    }

    public static string Juntar(IReadOnlyList<string> nombres) => Tx.Unir(nombres);

    // ───────────── Servicios y conexión ─────────────

    /// <summary>Enciende el servicio si está detenido y espera a que corra. Devuelve true si lo encendió esta vez.</summary>
    private async Task<bool> AsegurarServicioAsync(string servicio, CancellationToken ct)
    {
        var s = servicios.Estado(servicio);
        if (s == EstadoServicioWin.Corriendo) return false;
        if (s == EstadoServicioWin.NoExiste)
            throw new ErrorServicio(Tx.T("srv.servicioNoExiste", ("nombre", ServiciosDelJuego.Nombre(servicio).ToLowerInvariant())), $"Falta el servicio {servicio}.");
        bool encendi = false;
        var limite = DateTime.UtcNow + _t.Servicio;
        while (true)
        {
            s = servicios.Estado(servicio);
            if (s == EstadoServicioWin.Corriendo) break;
            if (s == EstadoServicioWin.Detenido && !encendi)
            {
                servicios.Encender(servicio);
                encendi = true;
                bitacora.Info("servicio.encender", Tx.T("srv.log.encendio", ("nombre", ServiciosDelJuego.Nombre(servicio).ToLowerInvariant())), servicio);
            }
            else if (s == EstadoServicioWin.Detenido && encendi)
                throw new ErrorServicio(FraseServicio(servicio), $"{servicio} se volvió a detener solo.");
            if (DateTime.UtcNow > limite) throw new ErrorServicio(FraseServicio(servicio), $"{servicio} sigue en {s} tras {_t.Servicio.TotalSeconds:0} s.");
            await Task.Delay(_t.Sondeo, ct);
        }
        return encendi;
    }

    private async Task ApagarServicioAsync(string servicio)
    {
        var s = servicios.Estado(servicio);
        if (s is EstadoServicioWin.Detenido or EstadoServicioWin.NoExiste) return;
        if (s == EstadoServicioWin.Corriendo)
        {
            servicios.Apagar(servicio);
            bitacora.Info("servicio.apagar", Tx.T("srv.log.apago", ("nombre", ServiciosDelJuego.Nombre(servicio).ToLowerInvariant())), servicio);
        }
        var limite = DateTime.UtcNow + _t.Servicio;
        while (servicios.Estado(servicio) != EstadoServicioWin.Detenido)
        {
            if (DateTime.UtcNow > limite)
                throw new ErrorServicio(Tx.T("srv.servicioNoSeApago", ("nombre", ServiciosDelJuego.Nombre(servicio))), $"{servicio} sigue en {servicios.Estado(servicio)}.");
            await Task.Delay(_t.Sondeo);
        }
    }

    private static string FraseServicio(string servicio) => servicio == ServiciosDelJuego.BaseDeDatos
        ? Tx.T("srv.baseNoEncendio")
        : Tx.T("srv.servidorNoEncendio");

    /// <summary>Espera a que la base de datos conteste. Lee la zona del personaje, que hace falta de todos modos.</summary>
    private async Task<ZonaDeInicio> EsperarBaseDeDatosAsync(CancellationToken ct)
    {
        var limite = DateTime.UtcNow + _t.BaseDeDatos;
        while (true)
        {
            try { return await zonaDeInicio(ct); }
            catch (ErrorBaseDeDatos e) when (e.Apagada && DateTime.UtcNow < limite) { await Task.Delay(TimeSpan.FromSeconds(1), ct); }
            catch (ErrorBaseDeDatos e) when (e.Apagada)
            {
                throw new ErrorBaseDeDatos(Tx.T("srv.baseNoEncendio"), e.Detalle, true);
            }
        }
    }

    /// <summary>La conexión abierta, o una nueva. Reintenta cada segundo (el controlador tarda en abrir el puerto al arrancar).</summary>
    private async Task<IControlador> ControladorAsync(int intentos, CancellationToken ct)
    {
        await _conexion.WaitAsync(ct);
        try
        {
            if (_controlador is { Conectado: true } c) return c;
            if (_controlador is not null) { await _controlador.DisposeAsync(); _controlador = null; }
            for (int i = 1; ; i++)
            {
                try { return _controlador = await conectar(ct); }
                catch (ErrorControlador e) when (e.SinConexion && i < Math.Max(1, intentos)) { await Task.Delay(TimeSpan.FromSeconds(1), ct); }
            }
        }
        finally { _conexion.Release(); }
    }

    public async Task CerrarConexionAsync()
    {
        await _conexion.WaitAsync();
        try { if (_controlador is not null) { await _controlador.DisposeAsync(); _controlador = null; } }
        finally { _conexion.Release(); }
    }

    private static (string Frase, string Detalle) Explicar(Exception e) => e switch
    {
        FalloArranque f => (f.Message, f.Detalle),
        ErrorControlador c => (c.Frase, c.Detalle),
        ErrorServicio s => (s.Message, s.Detalle),
        ErrorBaseDeDatos b => (b.Frase, b.Detalle),
        UnauthorizedAccessException u => (Tx.T("srv.sinPermiso"), u.ToString()),
        FileNotFoundException or DirectoryNotFoundException => (Tx.T("srv.sinListaZonas"), e.ToString()),
        System.Xml.XmlException => (Tx.T("srv.listaDanada"), e.ToString()),
        _ => (Tx.T("srv.algoFallo"), e.ToString()),
    };

    private Progreso Poner(Progreso p)
    {
        lock (_cerrojo) _progreso = p;
        return p;
    }

    private void Avisar()
    {
        var p = Progreso;
        try { AlCambiar?.Invoke(p); } catch { }
    }
}

public sealed class FalloArranque(string frase, string detalle) : Exception(frase)
{
    public string Detalle { get; } = detalle;
}

public sealed class ErrorServicio(string frase, string detalle) : Exception(frase)
{
    public string Detalle { get; } = detalle;
}
