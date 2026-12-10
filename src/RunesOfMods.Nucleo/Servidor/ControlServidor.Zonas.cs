using RunesOfMods.Nucleo.Permisos;

namespace RunesOfMods.Nucleo.Servidor;

/// <summary>Memoria de Windows. La implementación vive en la aplicación; las pruebas usan una de mentira.</summary>
public interface IMemoria
{
    /// <summary>Memoria que usa ahora el proceso (conjunto de trabajo), en MB. Null si ya no existe.</summary>
    long? MegasDelProceso(int pid);
    /// <summary>Memoria libre de la PC, en MB. Null si no se pudo leer.</summary>
    long? MegasLibres();
}

/// <summary>Cómo está una zona en la pantalla de zonas.</summary>
public enum EstadoZona { Abriendo, Abierta, Cerrando, NoContesta, Fallo }

/// <param name="Jugadores">Lo que contestó la zona al controlador (1110). Null si todavía no dice.</param>
/// <param name="CierraEn">Minutos que faltan para cerrarla por vacía. Null si no se va a cerrar.</param>
public sealed record ZonaAbierta(int Numero, string Nombre, int Index, EstadoZona Estado, int? Jugadores, long? Megas, int? CierraEn, string? Frase = null,
    string Region = "", string Grupo = "", int OrdenGrupo = 0);

/// <param name="Region">«Region» de RAServerController.xml (Inicio, Candara, Zandorya…).</param>
/// <param name="Grupo">«GroupName» del mismo archivo (Home, Zona, Instancia, Instancia Mundial…).</param>
/// <param name="OrdenGrupo">Lugar de la pareja región+grupo en el archivo (0 = la primera que aparece). Con él la lista conserva el orden de Wilo.</param>
public sealed record ZonaDisponible(int Numero, string Nombre, string Region = "", string Grupo = "", int OrdenGrupo = 0);

/// <param name="Servidor">«apagado», «ocupado» (encendiendo o apagando) o «encendido».</param>
public sealed record VistaZonas(string Servidor, string? Frase, IReadOnlyList<ZonaAbierta> Abiertas, IReadOnlyList<ZonaDisponible> Todas,
    int MinutosVacia, long? MegasLibres, long? MegasZonas);

/// <param name="Empezo">true solo si esta llamada mandó encender la zona (paso 8: el pedido de Zone.exe avisa solo entonces).</param>
/// <param name="Nombre">Nombre legible de la zona, si se llegó a saber.</param>
public sealed record ResultadoZona(bool Ok, string Frase, bool PideConfirmar = false, bool Empezo = false, string? Nombre = null);

/// <summary>
/// Paso 7: zonas abiertas a mano y cierre de las vacías. Una zona sin jugadores durante «minutosZonaVacia»
/// (Ajustes; 10 por omisión, 0 = nunca) se cierra sola, salvo que sea la única abierta: así el servidor
/// nunca se queda sin zona por donde entrar. Los jugadores los cuenta el controlador (orden 1212).
/// </summary>
public sealed partial class ControlServidor
{
    /// <summary>
    /// Por debajo de esto no se abre otra zona. Provisional hasta medir V4: el volcado de una zona pesaba 1.2 GB.
    /// </summary>
    public const long MegasMinimosParaAbrir = 1024;

    private Task? _vigilanciaZonas;
    private readonly Dictionary<int, CancellationTokenSource> _abriendo = [];
    private readonly Dictionary<int, string> _fallos = [];
    private readonly Dictionary<int, DateTime> _vaciaDesde = [];
    private readonly Dictionary<int, DateTime> _listaDesde = [];
    private readonly HashSet<int> _medidas = [];
    private readonly Dictionary<int, int> _ultimosJugadores = [];
    private IReadOnlyDictionary<int, string>? _nombres;

    /// <summary>Avisos de zonas que no pidió la pantalla («Se cerró la zona X por estar vacía»). Tipo: exito, info, aviso, peligro.</summary>
    public event Action<string, string>? AlAvisarZona;

    private int MinutosVacia => Math.Max(0, minutosZonaVacia?.Invoke() ?? 0);

    // ───────────── Leer ─────────────

    public async Task<VistaZonas> ZonasAsync(CancellationToken ct = default)
    {
        int minutos = MinutosVacia;
        ListaControlador lista;
        try { lista = leerLista(); }
        catch (Exception e) when (e is IOException or System.Xml.XmlException or UnauthorizedAccessException)
        {
            var (frase, _) = Explicar(e);
            return new("apagado", frase, [], [], minutos, memoria?.MegasLibres(), null);
        }
        var nombres = await NombresAsync(lista, ct);
        var todas = TodasLasZonas(lista, nombres);

        if (Operando)
            return new("ocupado", Tx.T(Progreso.Estado == "apagando" ? "zona.apagandoServidor" : "zona.encendiendoServidor"),
                [], todas, minutos, memoria?.MegasLibres(), null);
        if (servicios.Estado(ServiciosDelJuego.Controlador) != EstadoServicioWin.Corriendo)
            return new("apagado", Tx.T("zona.servidorApagado"), [], todas, minutos, memoria?.MegasLibres(), null);

        IControlador c;
        try { c = await ControladorAsync(intentos: 1, ct); }
        catch (ErrorControlador e)
        {
            bitacora.Aviso("zonas.leer", e.Frase, e.Detalle);
            return new("apagado", Tx.T("srv.controladorNoContesta"), [], todas, minutos, memoria?.MegasLibres(), null);
        }

        var abiertas = Abiertas(lista, c, nombres, minutos);
        bool baseLista = lista.Base().All(e => c.Procesos.TryGetValue(e.Index, out var p) && EstadoProceso.Listo(p.Estado));
        long? megasZonas = abiertas.Any(z => z.Megas is not null) ? abiertas.Sum(z => z.Megas ?? 0) : null;
        return new(baseLista ? "encendido" : "apagado",
            baseLista ? null : Tx.T("zona.servidorAMedias"),
            abiertas, todas, minutos, memoria?.MegasLibres(), megasZonas);
    }

    private List<ZonaAbierta> Abiertas(ListaControlador lista, IControlador c, IReadOnlyDictionary<int, string> nombres, int minutos)
    {
        var procesos = c.Procesos;
        var jugadores = c.Jugadores;
        var res = new List<ZonaAbierta>();
        var grupos = Grupos(lista);
        foreach (var e in ZonasDelMundo(lista))
        {
            int numero = e.Zona!.Value;
            int s = procesos.TryGetValue(e.Index, out var p) ? p.Estado : EstadoProceso.SinDato;
            bool abriendo, fallo;
            string? frase;
            lock (_cerrojo) { abriendo = _abriendo.ContainsKey(e.Index); fallo = _fallos.TryGetValue(e.Index, out frase); }
            if (!EstadoProceso.Corre(s) && !abriendo && !fallo) continue;

            var estado = EstadoProceso.Listo(s) ? EstadoZona.Abierta
                : s == EstadoProceso.Deteniendose ? EstadoZona.Cerrando
                : s is EstadoProceso.Lento or EstadoProceso.Desconectado or EstadoProceso.SinRespuesta ? EstadoZona.NoContesta
                : abriendo || s == EstadoProceso.Arrancando ? EstadoZona.Abriendo
                : EstadoZona.Fallo;
            int? j = jugadores.TryGetValue(e.Index, out var n) ? n : null;
            long? megas = p is { Pid: > 0 } && EstadoProceso.Corre(s) ? memoria?.MegasDelProceso(p.Pid) : null;
            int? cierraEn = null;
            if (estado == EstadoZona.Abierta && minutos > 0 && j == 0)
                lock (_cerrojo)
                    if (_vaciaDesde.TryGetValue(e.Index, out var desde))
                        cierraEn = Math.Max(1, (int)Math.Ceiling((desde + _t.Minuto * minutos - DateTime.UtcNow) / _t.Minuto));
            var (region, grupo, ordenGrupo) = grupos(e);
            res.Add(new(numero, Nombre(e, nombres), e.Index, estado, j, megas, cierraEn, estado == EstadoZona.Fallo ? frase : null, region, grupo, ordenGrupo));
        }
        return res.OrderBy(z => z.OrdenGrupo).ThenBy(z => z.Index).ToList();
    }

    /// <summary>Una entrada por número de zona del mundo principal (la que elige ListaControlador.Zona).</summary>
    private static IEnumerable<EntradaControlador> ZonasDelMundo(ListaControlador lista) =>
        lista.Entradas.Where(e => e.Zona is not null && lista.EsDelMundo(e)).Select(e => e.Zona!.Value).Distinct()
            .Select(n => lista.Zona(n)!).Where(e => e is not null);

    private static List<ZonaDisponible> TodasLasZonas(ListaControlador lista, IReadOnlyDictionary<int, string> nombres)
    {
        var grupos = Grupos(lista);
        return ZonasDelMundo(lista).OrderBy(e => e.Index).Select(e =>
        {
            var (region, grupo, orden) = grupos(e);
            return new ZonaDisponible(e.Zona!.Value, Nombre(e, nombres), region, grupo, orden);
        }).OrderBy(z => z.OrdenGrupo).ToList();
    }

    /// <summary>
    /// Región y grupo de cada zona del mundo, tal como los pone RAServerController.xml (0.7.2). El orden es el de la primera
    /// aparición de cada pareja región+grupo en el archivo, y dentro de cada grupo las zonas van como están en el archivo
    /// (0.15.1: antes iban por número). Así la pestaña sigue el orden que Wilo dio al XML, igual que la habilidad de
    /// teletransporte del GM y el plugin de GM (herramientas\zonas). Mayúsculas y minúsculas no separan grupos
    /// («kolydia» = «Kolydia»); se escribe como aparece la primera vez. Una entrada sin región o sin grupo queda en «Sin grupo».
    /// </summary>
    private static Func<EntradaControlador, (string Region, string Grupo, int Orden)> Grupos(ListaControlador lista)
    {
        static string Texto(string s) => string.IsNullOrWhiteSpace(s) ? Tx.T("srv.sinGrupo") : s.Trim();
        static string Clave(string s) => Texto(s).ToLowerInvariant();
        var regiones = new Dictionary<string, string>();
        var parejas = new Dictionary<(string, string), (string Grupo, int Orden)>();
        foreach (var e in ZonasDelMundo(lista).OrderBy(e => e.Index))
        {
            regiones.TryAdd(Clave(e.Region), Texto(e.Region));
            parejas.TryAdd((Clave(e.Region), Clave(e.Grupo)), (Texto(e.Grupo), parejas.Count));
        }
        return e =>
        {
            var p = parejas[(Clave(e.Region), Clave(e.Grupo))];
            return (regiones[Clave(e.Region)], p.Grupo, p.Orden);
        };
    }

    /// <summary>En español si el XML lo trae entre corchetes; si no, el de la base (en inglés); si no, «Zona N».</summary>
    private static string Nombre(EntradaControlador e, IReadOnlyDictionary<int, string> nombres) =>
        ListaControlador.NombreLegible(e.Nombre) ?? (nombres.TryGetValue(e.Zona!.Value, out var n) ? n : Tx.T("zona.nombreNumero", ("n", e.Zona)));

    private async Task<IReadOnlyDictionary<int, string>> NombresAsync(ListaControlador lista, CancellationToken ct)
    {
        if (_nombres is not null) return _nombres;
        // Solo hace falta la base si a alguna zona le falta el nombre entre corchetes.
        if (nombresZonas is null || ZonasDelMundo(lista).All(e => ListaControlador.NombreLegible(e.Nombre) is not null))
            return new Dictionary<int, string>();
        if (servicios.Estado(ServiciosDelJuego.BaseDeDatos) != EstadoServicioWin.Corriendo) return new Dictionary<int, string>();
        try { return _nombres = await nombresZonas(ct); }
        catch (Exception e) when (e is Datos.ErrorBaseDeDatos) { return new Dictionary<int, string>(); }
    }

    // ───────────── Abrir ─────────────

    /// <summary>Enciende la zona N. Contesta enseguida; la zona tarda en cargar y la pantalla la ve como «Abriendo».</summary>
    public Task<ResultadoZona> AbrirZonaAsync(int numero, CancellationToken ct = default) => AbrirAsync(numero, porPedido: false, ct);

    /// <param name="porPedido">Paso 8: la pidió Zone.exe para que un jugador cruce. Al terminar de abrir se avisa también en la bandeja.</param>
    private async Task<ResultadoZona> AbrirAsync(int numero, bool porPedido, CancellationToken ct)
    {
        if (Operando) return new(false, Tx.T("zona.esperaTermine"));
        if (servicios.Estado(ServiciosDelJuego.Controlador) != EstadoServicioWin.Corriendo)
            return new(false, Tx.T("zona.servidorApagado"));
        try
        {
            var lista = leerLista();
            var entrada = lista.Zona(numero);
            if (entrada is null) return new(false, Tx.T("zona.noEnLista", ("numero", numero)));
            var c = await ControladorAsync(intentos: 1, ct);
            await ComprobarQueAceptaAsync(c, ct);
            if (!lista.Base().All(e => c.Procesos.TryGetValue(e.Index, out var p) && EstadoProceso.Listo(p.Estado)))
                return new(false, Tx.T("zona.servidorAMedias"));
            var nombre = Nombre(entrada, await NombresAsync(lista, ct));
            int s = EstadoDe(c, entrada);
            if (EstadoProceso.Corre(s)) return new(true, Tx.T("zona.yaAbierta", ("nombre", nombre)), Nombre: nombre);
            lock (_cerrojo) if (_abriendo.ContainsKey(entrada.Index)) return new(true, Tx.T("zona.yaAbriendo", ("nombre", nombre)), Nombre: nombre);
            if (memoria?.MegasLibres() is { } libres && libres < MegasMinimosParaAbrir)
            {
                bitacora.Aviso("zona.abrir", Tx.T("zona.sinMemoria"), $"Libres: {libres} MB; mínimo {MegasMinimosParaAbrir} MB.", numero);
                return new(false, Tx.T("zona.sinMemoria"), Nombre: nombre);
            }

            var cancelar = new CancellationTokenSource();
            lock (_cerrojo)
            {
                _abriendo[entrada.Index] = cancelar;
                _fallos.Remove(entrada.Index);
                if (porPedido) _porPedido.Add(entrada.Index);
            }
            try
            {
                if (!await EncenderProcesoAsync(c, entrada, ct))
                {
                    lock (_cerrojo) { _abriendo.Remove(entrada.Index); _porPedido.Remove(entrada.Index); }
                    return new(true, Tx.T("zona.yaAbriendo", ("nombre", nombre)), Nombre: nombre);
                }
            }
            catch
            {
                lock (_cerrojo) { _abriendo.Remove(entrada.Index); _porPedido.Remove(entrada.Index); }
                throw;
            }
            bitacora.Info("zona.abrir", Tx.T(porPedido ? "zona.log.abriendoPedida" : "zona.log.abriendo", ("nombre", nombre)), $"1200 al índice {entrada.Index}", numero);
            _ = Task.Run(() => EsperarZonaAsync(c, entrada, nombre, cancelar));
            return new(true, Tx.T("zona.abriendo", ("nombre", nombre)), Empezo: true, Nombre: nombre);
        }
        catch (Exception e) when (e is ErrorControlador or FalloArranque or IOException or System.Xml.XmlException or UnauthorizedAccessException)
        {
            var (frase, detalle) = Explicar(e);
            bitacora.Error("zona.abrir", frase, detalle, numero);
            return new(false, frase);
        }
    }

    private async Task EsperarZonaAsync(IControlador c, EntradaControlador e, string nombre, CancellationTokenSource cancelar)
    {
        try
        {
            await EsperarListoAsync(c, e, _t.Zona, cancelar.Token);
            bitacora.Info("zona.abrir", Tx.T("zona.log.abierta", ("nombre", nombre)), null, e.Zona);
            bool pedido;
            lock (_cerrojo) pedido = _porPedido.Contains(e.Index);
            AlAvisarZona?.Invoke("exito", Tx.T("zona.yaAbierta", ("nombre", nombre)));
            if (pedido) AlAvisarPedido?.Invoke("exito", Tx.T("zona.pasaSolo", ("nombre", nombre)));
        }
        catch (OperationCanceledException) { }   // se apagó todo mientras abría
        catch (Exception ex)
        {
            var (frase, detalle) = Explicar(ex);
            frase = Tx.T("zona.noEncendio", ("nombre", nombre));
            bool pedido;
            lock (_cerrojo) { _fallos[e.Index] = frase; pedido = _porPedido.Contains(e.Index); }
            bitacora.Error("zona.abrir", frase, detalle, e.Zona);
            AlAvisarZona?.Invoke("peligro", frase);
            if (pedido) AlAvisarPedido?.Invoke("peligro", Tx.T("zona.noPodrasCruzar", ("nombre", nombre)));
        }
        finally
        {
            lock (_cerrojo) { _abriendo.Remove(e.Index); _porPedido.Remove(e.Index); }
            cancelar.Dispose();
        }
    }

    private void CancelarAperturas()
    {
        lock (_cerrojo)
        {
            foreach (var c in _abriendo.Values) try { c.Cancel(); } catch (ObjectDisposedException) { }
            _fallos.Clear();
            _porPedido.Clear();
            _vaciaDesde.Clear();
            _listaDesde.Clear();
            _medidas.Clear();
        }
    }

    // ───────────── Cerrar ─────────────

    /// <summary>
    /// Cierra la zona N (1201: guarda y se cierra). Con jugadores dentro y sin «confirmado», no cierra:
    /// contesta PideConfirmar para que la pantalla muestre la hoja.
    /// </summary>
    public async Task<ResultadoZona> CerrarZonaAsync(int numero, bool confirmado, CancellationToken ct = default)
    {
        if (Operando) return new(false, Tx.T("zona.esperaTermine"));
        try
        {
            var lista = leerLista();
            var entrada = lista.Zona(numero);
            if (entrada is null) return new(false, Tx.T("zona.noEnLista", ("numero", numero)));
            var nombre = Nombre(entrada, await NombresAsync(lista, ct));
            lock (_cerrojo)
            {
                if (_abriendo.TryGetValue(entrada.Index, out var ab)) ab.Cancel();
                if (_fallos.Remove(entrada.Index) && servicios.Estado(ServiciosDelJuego.Controlador) != EstadoServicioWin.Corriendo)
                    return new(true, Tx.T("zona.quitada", ("nombre", nombre)));
            }
            if (servicios.Estado(ServiciosDelJuego.Controlador) != EstadoServicioWin.Corriendo)
                return new(false, Tx.T("zona.servidorApagadoCorto"));
            var c = await ControladorAsync(intentos: 1, ct);
            await ComprobarQueAceptaAsync(c, ct);
            int s = EstadoDe(c, entrada);
            if (!EstadoProceso.Corre(s)) return new(true, Tx.T("zona.yaCerrada", ("nombre", nombre)));
            int jugadores = c.Jugadores.TryGetValue(entrada.Index, out var j) ? j : 0;
            if (jugadores > 0 && !confirmado)
                return new(false, jugadores == 1
                    ? Tx.T("zona.hayUnJugador", ("nombre", nombre))
                    : Tx.T("zona.hayJugadores", ("n", jugadores), ("nombre", nombre)), PideConfirmar: true);
            await CerrarAsync(c, entrada, nombre, jugadores > 0 ? Tx.T("zona.motivoManoJugadores", ("n", jugadores)) : Tx.T("zona.motivoMano"));
            return new(true, Tx.T("zona.cerrando", ("nombre", nombre)));
        }
        catch (Exception e) when (e is ErrorControlador or IOException or System.Xml.XmlException or UnauthorizedAccessException)
        {
            var (frase, detalle) = Explicar(e);
            bitacora.Error("zona.cerrar", frase, detalle, numero);
            return new(false, frase);
        }
    }

    private async Task CerrarAsync(IControlador c, EntradaControlador e, string nombre, string motivo)
    {
        var pid = c.Procesos.TryGetValue(e.Index, out var p) ? p.Pid : 0;
        long? megas = pid > 0 ? memoria?.MegasDelProceso(pid) : null;
        await c.ApagarAsync(e.Index);
        lock (_cerrojo) { _vaciaDesde.Remove(e.Index); _listaDesde.Remove(e.Index); _medidas.Remove(e.Index); }
        bitacora.Info("zona.cerrar", Tx.T("zona.log.cerrada", ("nombre", nombre), ("motivo", motivo)),
            $"1201 al índice {e.Index}" + (megas is null ? "" : $"; usaba {megas} MB"), e.Zona);
    }

    // ───────────── Vigilar: zonas vacías y memoria (V4) ─────────────

    private async Task VigilarZonasAsync()
    {
        while (!_finVigilancia.IsCancellationRequested)
        {
            try { await RevisarZonasAsync(); }
            catch (Exception e) { bitacora.Aviso("zonas.vigilar", Tx.T("zona.log.noSePudoVigilar"), e.ToString()); }
            try { await Task.Delay(_t.VigilarZonas, _finVigilancia.Token); }
            catch (OperationCanceledException) { return; }
        }
    }

    /// <summary>Una vuelta de la vigilancia. Pública para las pruebas.</summary>
    public async Task RevisarZonasAsync()
    {
        int minutos = MinutosVacia;
        if (minutos == 0 && memoria is null) return;
        if (Operando || servicios.Estado(ServiciosDelJuego.Controlador) != EstadoServicioWin.Corriendo)
        {
            lock (_cerrojo) { _vaciaDesde.Clear(); _listaDesde.Clear(); }
            return;
        }
        IControlador c;
        try { c = await ControladorAsync(intentos: 1, CancellationToken.None); }
        catch (ErrorControlador) { return; }
        if (!c.RecibioEstado) return;

        var lista = leerLista();
        var procesos = c.Procesos;
        var jugadores = c.Jugadores;
        var ahora = DateTime.UtcNow;
        var abiertas = ZonasDelMundo(lista).Where(e => procesos.TryGetValue(e.Index, out var p) && EstadoProceso.Listo(p.Estado)).ToList();
        var nombres = await NombresAsync(lista, CancellationToken.None);

        foreach (var e in abiertas)
        {
            int? j = jugadores.TryGetValue(e.Index, out var n) ? n : null;
            AnotarJugadores(e, j, nombres);
            lock (_cerrojo)
            {
                _listaDesde.TryAdd(e.Index, ahora);
                if (j == 0) _vaciaDesde.TryAdd(e.Index, ahora);
                else _vaciaDesde.Remove(e.Index);   // con jugadores, o sin dato: no se cuenta
            }
            MedirSiToca(e, procesos[e.Index].Pid, nombres, ahora);
        }
        lock (_cerrojo)
            foreach (var i in _vaciaDesde.Keys.Where(i => abiertas.All(e => e.Index != i)).ToList()) _vaciaDesde.Remove(i);

        if (minutos == 0) return;
        var limite = _t.Minuto * minutos;
        List<EntradaControlador> vencidas;
        lock (_cerrojo) vencidas = abiertas.Where(e => _vaciaDesde.TryGetValue(e.Index, out var d) && ahora - d >= limite).ToList();
        int quedan = abiertas.Count;
        foreach (var e in vencidas)
        {
            if (quedan <= 1)
            {
                // La única zona abierta no se cierra: es por donde se entra al juego.
                lock (_cerrojo) _vaciaDesde.Remove(e.Index);
                continue;
            }
            if (Operando) return;
            var nombre = Nombre(e, nombres);
            await CerrarAsync(c, e, nombre, Tx.T("zona.motivoVacia", ("minutos", minutos)));
            AlAvisarZona?.Invoke("info", Tx.T("zona.cerradaVacia", ("nombre", nombre), ("minutos", minutos)));
            quedan--;
        }
    }

    /// <summary>
    /// Anota en la bitácora cada vez que cambia el número de jugadores de una zona. Sirve para comprobar
    /// qué cuenta el controlador (protocolo, GSCensus: sin verificar).
    /// </summary>
    private void AnotarJugadores(EntradaControlador e, int? j, IReadOnlyDictionary<int, string> nombres)
    {
        if (j is null) return;
        lock (_cerrojo)
        {
            if (_ultimosJugadores.TryGetValue(e.Index, out var antes) && antes == j) return;
            _ultimosJugadores[e.Index] = j.Value;
        }
        bitacora.Info("zona.jugadores", Tx.T(j == 1 ? "zona.log.jugadoresUno" : "zona.log.jugadoresVarios", ("nombre", Nombre(e, nombres)), ("n", j)), null, e.Zona);
    }

    /// <summary>V4: una sola vez por apertura, a los 60 s de estar lista, se anota cuánta memoria usa.</summary>
    private void MedirSiToca(EntradaControlador e, int pid, IReadOnlyDictionary<int, string> nombres, DateTime ahora)
    {
        if (memoria is null || pid <= 0) return;
        lock (_cerrojo)
        {
            if (_medidas.Contains(e.Index) || !_listaDesde.TryGetValue(e.Index, out var desde) || ahora - desde < _t.MedirZona) return;
            _medidas.Add(e.Index);
        }
        var megas = memoria.MegasDelProceso(pid);
        if (megas is null) return;
        bitacora.Info("zona.memoria", Tx.T("zona.log.memoria", ("nombre", Nombre(e, nombres)), ("megas", megas)), $"pid {pid}; libres en la PC: {memoria.MegasLibres()?.ToString() ?? "?"} MB", e.Zona);
    }
}
