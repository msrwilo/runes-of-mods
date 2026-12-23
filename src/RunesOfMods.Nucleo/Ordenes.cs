using System.Text.Json;
using RunesOfMods.Nucleo.Datos;
using RunesOfMods.Nucleo.Juego;
using RunesOfMods.Nucleo.Permisos;
using RunesOfMods.Nucleo.Preparacion;
using RunesOfMods.Nucleo.Servidor;

namespace RunesOfMods.Nucleo;

/// <summary>
/// Atiende las órdenes de la interfaz que no son de la ventana. Devuelve el objeto que se le
/// contesta a la interfaz (con la misma «orden»), o null si no hay nada que contestar.
/// No conoce la ventana: se prueba sin ella.
/// </summary>
public sealed partial class Ordenes
{
    private readonly AlmacenAjustes _almacen;
    private readonly Bitacora _bitacora;
    private readonly Func<string, IBaseDeDatos> _crearBase;
    private readonly string? _columnaEspanol;
    private readonly IPermisoServicios? _permiso;
    private readonly AlmacenRespaldos? _respaldos;
    private (string Instancia, IBaseDeDatos Base, CatalogoZonas Zonas)? _conexion;
    private readonly ControlServidor? _servidor;
    private readonly string? _archivoNovedades;
    private readonly Func<string, IEscritorBase>? _crearEscritor;
    private readonly Rutas? _rutas;
    private readonly Func<DateTime> _reloj;
    private (string Instancia, Tienda Tienda)? _tienda;
    private Festividades? _festividades;
    private readonly Actualizador _actualizador;

    /// <summary>Mensajes que la interfaz no pidió (progreso del encendido). La ventana los reenvía.</summary>
    public event Action<object>? AlAvisar;

    public Ordenes(AlmacenAjustes almacen, Bitacora bitacora, Func<string, IBaseDeDatos> crearBase, string? columnaEspanol = null,
                   IPermisoServicios? permiso = null, AlmacenRespaldos? respaldos = null,
                   IServiciosWindows? servicios = null, Func<CancellationToken, Task<IControlador>>? conectar = null, Tiempos? tiempos = null,
                   IJuego? juego = null, IMemoria? memoria = null, string? archivoNovedades = null,
                   Textos? textos = null, ArranqueConWindows? arranque = null,
                   Func<string, IEscritorBase>? crearEscritor = null, Rutas? rutas = null, Func<DateTime>? reloj = null,
                   Actualizador? actualizador = null, Func<IReadOnlyList<string>>? instanciasSql = null)
    {
        _actualizador = actualizador ?? new Actualizador(InfoAplicacion.Version);
        _crearEscritor = crearEscritor;
        _rutas = rutas;
        _instanciasSql = instanciasSql;
        _reloj = reloj ?? (() => DateTime.Now);
        _arranque = arranque;
        _archivoNovedades = archivoNovedades;
        Textos = textos;
        if (servicios is not null)
        {
            _servidor = new ControlServidor(servicios,
                conectar ?? (async ct => await ClienteControlador.ConectarAsync(ct: ct)),
                LeerLista, ZonaDeInicioAsync, bitacora, tiempos,
                juego, InvitadosAsync, () => new OpcionesJuego(Ajustes.ApagarAlCerrarJuego, Ajustes.AbrirXpadder),
                memoria, () => Ajustes.MinutosZonaVacia, ct => Conexion().Item3.NombresAsync(ct),
                carpetaPedidos: () => Path.Combine(Ajustes.CarpetaJuego, "Server", ControlServidor.CarpetaPedidos),
                antesDeEncender: () => Dificultad()?.Aplicar(Ajustes.VentanaDificultad));
            _servidor.AlCambiar += p => AlAvisar?.Invoke(Progreso("servidor.progreso", p));
            _servidor.AlAvisarZona += (tipo, frase) => AlAvisar?.Invoke(new { orden = "zonas.aviso", tipo, frase });
        }
        _permiso = permiso;
        _respaldos = respaldos;
        _almacen = almacen;
        _bitacora = bitacora;
        _crearBase = crearBase;
        _columnaEspanol = columnaEspanol;
    }

    public Ajustes Ajustes => _almacen.CargarOInicial();

    /// <summary>Textos por idioma (los mismos archivos que la ventana). Null en pruebas que no los usan: solo español.</summary>
    public Textos? Textos { get; }

    public Bitacora Bitacora => _bitacora;

    private readonly ArranqueConWindows? _arranque;

    /// <summary>
    /// Al abrir la app: que el registro de Windows diga lo mismo que el ajuste (por ejemplo, si la carpeta se movió).
    /// Si Windows no deja escribirlo, se anota en la bitácora y la app sigue.
    /// </summary>
    public void SincronizarArranque()
    {
        if (_arranque is null) return;
        try
        {
            if (_arranque.Sincronizar(Ajustes.AbrirConWindows))
                _bitacora.Info("windows.arranque", Ajustes.AbrirConWindows
                    ? Tx.T("ord.log.arranqueCorregido")
                    : Tx.T("ord.log.arranqueQuitado"));
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            _bitacora.Aviso("windows.arranque", Tx.T("ord.log.noPudeRevisarArranque"), e.ToString());
        }
    }

    private IReadOnlyList<IdiomaDisponible> Idiomas() => Textos?.Disponibles() ?? [new(Nucleo.Textos.Base, "Español")];

    public async Task<object?> AtenderAsync(Puente.Peticion p, CancellationToken ct = default)
    {
        switch (p.Orden)
        {
            case "app.estado":
                return EstadoApp();

            case "preparacion.revisarCarpeta":
                return RevisarCarpeta(Texto(p.Datos) ?? Ajustes.CarpetaJuego);

            case "preparacion.baseDeDatos":
                return await ProbarBaseAsync(ct);

            case "personajes.leer":
                return await PersonajesAsync(ct);

            case "preparacion.guardar":
                return Guardar(p.Datos, terminar: true);

            case "personaje.elegir":
                return ElegirPersonaje(p.Datos);

            case "personajes.lista":
                return await PersonajesListaAsync(ct);

            case "personaje.borrar":
            case "personaje.recuperar":
                return await PersonajeCambiarAsync(p.Orden, p.Datos, ct);

            case "permiso.estado":
                return EstadoPermiso();

            case "permiso.dar":
                return await DarPermisoAsync(ct);

            case "permiso.deshacer":
                return await DeshacerPermisoAsync(ct);

            case "servidor.estado":
                return _servidor is null ? SinServidor(p.Orden) : Progreso(p.Orden, await _servidor.ConsultarAsync(ct));

            case "servidor.probar":
                return _servidor is null ? SinServidor(p.Orden) : Prueba(await _servidor.ProbarAsync(ct));

            case "servidor.encender":
            case "servidor.jugar":
                if (_servidor is null) return SinServidor(p.Orden);
                if (!Ajustes.Preparado || _permiso?.TienePermiso() == false)
                    return new { orden = p.Orden, ok = false, frase = Tx.T("srv.sinPermiso") };
                return new
                {
                    orden = p.Orden,
                    ok = p.Orden == "servidor.jugar" ? _servidor.Jugar() : _servidor.Encender(),
                    frase = Tx.T("ord.ocupado"),
                };

            case "servidor.dejarEncendido":
                return _servidor is null ? SinServidor(p.Orden) : new { orden = p.Orden, ok = _servidor.DejarEncendido() };

            case "servidor.antesDeApagar":
                if (_servidor is null) return SinServidor(p.Orden);
                var antes = await _servidor.AntesDeApagarAsync(ct);
                return new { orden = p.Orden, juegoAbierto = antes.JuegoAbierto, invitados = antes.Invitados, seSabe = antes.SeSabe };

            case "servidor.cancelar":
                return _servidor is null ? SinServidor(p.Orden) : new { orden = p.Orden, ok = _servidor.Cancelar() };

            case "servidor.apagar":
                return _servidor is null ? SinServidor(p.Orden) : new { orden = p.Orden, ok = _servidor.ApagarTodo(), frase = Tx.T("ord.ocupado") };

            case "zonas.leer":
                return _servidor is null ? SinServidor(p.Orden) : Zonas(await _servidor.ZonasAsync(ct));

            case "zonas.sinMapa":
                return await ZonasSinMapaAsync(ct);

            case "zonas.abrir":
            {
                if (_servidor is null) return SinServidor(p.Orden);
                if (p.Datos is not { ValueKind: JsonValueKind.Number } n || !n.TryGetInt32(out var numero))
                    return new { orden = p.Orden, ok = false, frase = Tx.T("ord.noEntendiAbrir") };
                var r = await _servidor.AbrirZonaAsync(numero, ct);
                return new { orden = p.Orden, ok = r.Ok, frase = r.Frase };
            }

            case "zonas.cerrar":
            {
                if (_servidor is null) return SinServidor(p.Orden);
                if (Propiedad(p.Datos, "numero") is not { ValueKind: JsonValueKind.Number } n || !n.TryGetInt32(out var numero))
                    return new { orden = p.Orden, ok = false, frase = Tx.T("ord.noEntendiCerrar") };
                bool confirmado = Propiedad(p.Datos, "confirmado") is { ValueKind: JsonValueKind.True };
                var r = await _servidor.CerrarZonaAsync(numero, confirmado, ct);
                return new { orden = p.Orden, ok = r.Ok, frase = r.Frase, pideConfirmar = r.PideConfirmar };
            }

            // Paso 9: ajustes completos, bitácora y novedades
            case "ajustes.leer":
                return LeerAjustes();

            case "ajustes.guardar":
                return GuardarAjustes(p.Datos);

            case "bitacora.leer":
                return LeerBitacora();

            case "app.novedades":
                return Novedades();

            case "conexiones.leer":
                return await ConexionesAsync(ct);

            // Tienda y Festividades (M6 y M7)
            case "tienda.leer":
                return await TiendaLeerAsync(p.Datos, ct);

            case "tienda.iconos":
                return await TiendaIconosAsync(p.Datos, ct);

            case "tienda.buscarObjeto":
                return await TiendaBuscarAsync(p.Datos, ct);

            case "tienda.llenar":
                return await TiendaLlenarAsync(ct);

            case "tienda.agregar":
                return await TiendaAgregarAsync(p.Datos, ct);

            case "tienda.quitar":
            case "tienda.restaurar":
                return await TiendaCambiarVigenciaAsync(p.Orden, p.Datos, ct);

            case "tienda.cambiarPrecio":
                return await TiendaCambiarPrecioAsync(p.Datos, ct);

            case "tienda.mover":
                return await TiendaMoverAsync(p.Datos, ct);

            case "tienda.nombrarCategoria":
                return TiendaNombrarCategoria(p.Datos);

            case "addons.leer":
                return LeerAddons();

            case "addons.cambiar":
                return CambiarAddon(p.Datos);

            case "addons.agregar":
                return AgregarAddon(p.Datos);

            case "addons.quitar":
                return QuitarAddon(p.Datos);

            case "zonas.ajustes.leer":
                return LeerAjustesDeZona(p.Datos);

            case "zonas.ajustes.guardar":
                return GuardarAjustesDeZona(p.Datos);

            case "festividades.leer":
                return LeerFestividades();

            case "festividades.guardar":
                return GuardarFestividad(p.Datos);

            case "festividades.fechas":
                return GuardarFechasDeFestividad(p.Datos);

            case "actualizacion.revisar":
                return await RevisarActualizacionAsync(ct);

            case "actualizacion.instalar":
                return await InstalarActualizacionAsync(ct);

            default:
                return null;
        }
    }

    private readonly Func<IReadOnlyList<string>>? _instanciasSql;

    private object LeerAjustes()
    {
        var a = Ajustes;
        return new
        {
            orden = "ajustes.leer",
            version = InfoAplicacion.Version,
            carpetaJuego = a.CarpetaJuego,
            personajeDBID = a.PersonajeDBID,
            apagarAlCerrarJuego = a.ApagarAlCerrarJuego,
            minutosZonaVacia = a.MinutosZonaVacia,
            abrirXpadder = a.AbrirXpadder,
            idioma = a.Idioma,
            abrirConWindows = a.AbrirConWindows,
            ventanaDificultad = a.VentanaDificultad,
            instanciaSql = a.InstanciaSql,
            instanciasSql = _instanciasSql?.Invoke().Select(Permisos.InstanciasSql.Cadena).ToList() ?? [],
            idiomaJuego = IdiomaJuegoActual()?.Actual(),
            idiomaServidor = IdiomaJuegoActual()?.ActualServidor(),
            idiomasJuego = IdiomaJuegoActual()?.Disponibles().Select(i => new { codigo = i.Codigo, nombre = i.Nombre, app = IdiomaDelJuego.IdiomaApp(i.Codigo) }) ?? [],
        };
    }

    /// <summary>
    /// Guarda lo que cambió en la pantalla Ajustes. Solo toca los campos que llegan; lo demás
    /// (preparado, instancia SQL) se queda como está. Anota en la bitácora qué cambió. Si cambia «abrir con
    /// Windows», escribe o quita el arranque antes de guardar; si Windows no deja, no guarda nada.
    /// </summary>
    private object GuardarAjustes(JsonElement? datos)
    {
        const string orden = "ajustes.guardar";
        if (datos is not { ValueKind: JsonValueKind.Object })
            return new { orden, ok = false, frase = Tx.T("ord.noEntendiAjustes") };
        var antes = Ajustes;

        string? carpeta = Propiedad(datos, "carpetaJuego") is { ValueKind: JsonValueKind.String } c ? c.GetString()?.Trim() : null;
        if (carpeta is not null && carpeta != antes.CarpetaJuego && !RevisionCarpeta.Completa(RevisionCarpeta.Revisar(carpeta)))
            return new { orden, ok = false, frase = Tx.T("ord.juegoNoEnCarpeta") };

        int? minutos = Propiedad(datos, "minutosZonaVacia") is { ValueKind: JsonValueKind.Number } m && m.TryGetInt32(out var mm) ? mm : null;
        if (minutos is not null && !Nucleo.Ajustes.MinutosPermitidos.Contains(minutos.Value))
            return new { orden, ok = false, frase = Tx.T("ord.tiempoNoValido") };

        string? idioma = Propiedad(datos, "idioma") is { ValueKind: JsonValueKind.String } i ? i.GetString() : null;
        if (idioma is not null && !Idiomas().Any(i => i.Codigo == idioma))
            return new { orden, ok = false, frase = Tx.T("ord.idiomaNoDisponible") };

        // Solo se acepta una instancia que esté instalada en esta PC.
        string? sql = Propiedad(datos, "instanciaSql") is { ValueKind: JsonValueKind.String } sq ? sq.GetString() : null;
        if (sql is not null && _instanciasSql?.Invoke().Select(Permisos.InstanciasSql.Cadena).Contains(sql) != true) sql = null;

        int? dbid = Propiedad(datos, "personajeDBID") is { ValueKind: JsonValueKind.Number } d && d.TryGetInt32(out var dd) && dd > 0 ? dd : null;

        var nuevo = antes with
        {
            CarpetaJuego = carpeta ?? antes.CarpetaJuego,
            PersonajeDBID = dbid ?? antes.PersonajeDBID,
            ApagarAlCerrarJuego = Booleano(datos, "apagarAlCerrarJuego") ?? antes.ApagarAlCerrarJuego,
            MinutosZonaVacia = minutos ?? antes.MinutosZonaVacia,
            AbrirXpadder = Booleano(datos, "abrirXpadder") ?? antes.AbrirXpadder,
            Idioma = idioma ?? antes.Idioma,
            AbrirConWindows = Booleano(datos, "abrirConWindows") ?? antes.AbrirConWindows,
            VentanaDificultad = Booleano(datos, "ventanaDificultad") ?? antes.VentanaDificultad,
            InstanciaSql = sql ?? antes.InstanciaSql,
        };

        var cambios = new List<string>();
        if (nuevo.CarpetaJuego != antes.CarpetaJuego) cambios.Add(Tx.T("cambio.carpeta", ("v", nuevo.CarpetaJuego)));
        if (nuevo.PersonajeDBID != antes.PersonajeDBID) cambios.Add(Tx.T("cambio.personaje", ("v", nuevo.PersonajeDBID)));
        if (nuevo.ApagarAlCerrarJuego != antes.ApagarAlCerrarJuego) cambios.Add(Tx.T("cambio.apagar", ("v", nuevo.ApagarAlCerrarJuego ? Tx.T("comun.si") : Tx.T("comun.no"))));
        if (nuevo.MinutosZonaVacia != antes.MinutosZonaVacia) cambios.Add(Tx.T("cambio.zonas", ("v", nuevo.MinutosZonaVacia == 0 ? Tx.T("cambio.nunca") : nuevo.MinutosZonaVacia + " min")));
        if (nuevo.AbrirXpadder != antes.AbrirXpadder) cambios.Add(Tx.T("cambio.xpadder", ("v", nuevo.AbrirXpadder ? Tx.T("comun.si") : Tx.T("comun.no"))));
        if (nuevo.Idioma != antes.Idioma) cambios.Add(Tx.T("cambio.idioma", ("v", nuevo.Idioma)));
        if (nuevo.AbrirConWindows != antes.AbrirConWindows) cambios.Add(Tx.T("cambio.windows", ("v", nuevo.AbrirConWindows ? Tx.T("comun.si") : Tx.T("comun.no"))));
        if (nuevo.InstanciaSql != antes.InstanciaSql) cambios.Add(Tx.T("cambio.sql", ("v", nuevo.InstanciaSql)));
        if (nuevo.VentanaDificultad != antes.VentanaDificultad) cambios.Add(Tx.T("cambio.dificultad", ("v", nuevo.VentanaDificultad ? Tx.T("comun.si") : Tx.T("comun.no"))));

        // Idioma y región del juego (RuneDev.ini del juego, no ajustes.json)
        string? idiomaJuego = Propiedad(datos, "idiomaJuego") is { ValueKind: JsonValueKind.String } ij ? ij.GetString()?.Trim().ToLowerInvariant() : null;
        bool cambiaJuego = idiomaJuego is not null && IdiomaJuegoActual() is { } ig0 && idiomaJuego != ig0.Actual();
        if (cambiaJuego) cambios.Add(Tx.T("cambio.idiomaJuego", ("v", idiomaJuego)));
        string? idiomaServidor = Propiedad(datos, "idiomaServidor") is { ValueKind: JsonValueKind.String } isv ? isv.GetString()?.Trim().ToLowerInvariant() : null;
        bool cambiaServidor = idiomaServidor is not null && IdiomaJuegoActual() is { } is0 && idiomaServidor != is0.ActualServidor();
        if (cambiaServidor) cambios.Add(Tx.T("cambio.idiomaServidor", ("v", idiomaServidor)));

        if (cambios.Count == 0) return new { orden, ok = true, cambios = 0 };
        if (cambiaJuego)
        {
            var rj = IdiomaJuegoActual()!.Guardar(idiomaJuego!);
            if (!rj.Ok) return new { orden, ok = false, frase = rj.Frase };
        }
        if (cambiaServidor)
        {
            var rs = IdiomaJuegoActual()!.GuardarServidor(idiomaServidor!);
            if (!rs.Ok) return new { orden, ok = false, frase = rs.Frase };
        }
        if (nuevo.AbrirConWindows != antes.AbrirConWindows && _arranque is not null)
        {
            try { _arranque.Sincronizar(nuevo.AbrirConWindows); }
            catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                _bitacora.Error("windows.arranque", Tx.T("ord.log.arranqueNoCambio"), e.ToString());
                return new { orden, ok = false, frase = Tx.T("ord.arranqueNoCambio") };
            }
        }
        // El script se pone o se quita en el acto; el servidor lo toma la próxima vez que arranque.
        if (nuevo.VentanaDificultad != antes.VentanaDificultad && Dificultad() is { } vd)
        {
            var rd = vd.Aplicar(nuevo.VentanaDificultad);
            if (!rd.Ok) return new { orden, ok = false, frase = rd.Frase };
        }
        _almacen.Guardar(nuevo);
        if (nuevo.Idioma != antes.Idioma) Textos?.Poner(nuevo.Idioma);
        if (nuevo.InstanciaSql != antes.InstanciaSql) Permisos.ServiciosDelJuego.Usar(nuevo.InstanciaSql);
        _bitacora.Info("ajustes.guardar", Tx.T(cambios.Count == 1 ? "ord.log.ajustesUno" : "ord.log.ajustesVarios", ("n", cambios.Count)), string.Join("\n", cambios));
        return new { orden, ok = true, cambios = cambios.Count };
    }

    private VentanaDificultad? _dificultad;

    /// <summary>La ventana de dificultad de las instancias (script en Resource\luascript); null sin rutas (pruebas).</summary>
    private VentanaDificultad? Dificultad() =>
        _rutas is null ? null : _dificultad ??= new VentanaDificultad(() => Ajustes.CarpetaJuego, Path.Combine(_rutas.Respaldos, "lua"), _bitacora, _reloj);

    private object LeerBitacora()
    {
        var eventos = _bitacora.Leer(500);
        return new
        {
            orden = "bitacora.leer",
            eventos = eventos.Select(e => new
            {
                hora = e.Hora.ToString("yyyy-MM-ddTHH:mm:ss"),
                nivel = e.Nivel switch { Nivel.Error => "error", Nivel.Aviso => "aviso", _ => "info" },
                accion = e.Accion,
                frase = e.Frase,
                detalle = e.Detalle,
                zona = e.Zona,
            }),
        };
    }

    private object Novedades()
    {
        if (_archivoNovedades is null || !File.Exists(_archivoNovedades))
            return new { orden = "app.novedades", ok = false, frase = Tx.T("ord.noNovedades") };
        return new { orden = "app.novedades", ok = true, version = InfoAplicacion.Version, texto = File.ReadAllText(_archivoNovedades) };
    }

    private static bool? Booleano(JsonElement? e, string nombre) => Propiedad(e, nombre) switch
    {
        { ValueKind: JsonValueKind.True } => true,
        { ValueKind: JsonValueKind.False } => false,
        _ => null,
    };

    private object EstadoApp()
    {
        var a = _almacen.Cargar();
        return new
        {
            orden = "app.estado",
            hayAjustes = a is not null,
            preparado = a?.Preparado ?? false,
            carpetaJuego = (a ?? new Ajustes()).CarpetaJuego,
            idioma = (a ?? new Ajustes()).Idioma,
            idiomas = Idiomas().Select(i => new { valor = i.Codigo, texto = i.Nombre }),
            personajeDBID = a?.PersonajeDBID,
            permisoDisponible = _permiso is not null,
        };
    }

    public static object RevisarCarpeta(string carpeta)
    {
        var piezas = RevisionCarpeta.Revisar(carpeta);
        return new
        {
            orden = "preparacion.revisarCarpeta",
            carpeta,
            completa = RevisionCarpeta.Completa(piezas),
            piezas = piezas.Select(x => new { clave = x.Clave, nombre = x.Nombre, ruta = x.RutaRelativa, encontrada = x.Encontrada }),
        };
    }

    private async Task<object> ProbarBaseAsync(CancellationToken ct)
    {
        try
        {
            var lista = await Lector().PersonajesAsync(ct);
            _bitacora.Info("base.probar", Tx.T("ord.log.baseRespondio", ("n", lista.Count)));
            return new { orden = "preparacion.baseDeDatos", ok = true, personajes = lista.Count };
        }
        catch (ErrorBaseDeDatos e)
        {
            _bitacora.Error("base.probar", e.Frase, e.Detalle);
            return new { orden = "preparacion.baseDeDatos", ok = false, frase = e.Frase, apagada = e.Apagada };
        }
    }

    private async Task<object> PersonajesAsync(CancellationToken ct)
    {
        try
        {
            var (_, _, zonas) = Conexion();
            var lista = await Lector().PersonajesAsync(ct);
            var nombres = new Dictionary<int, string>(await NombresSeguros(zonas, ct));
            // En español cuando la lista del servidor lo trae («ZONE_17 [Bosque Norte De Janost]»)
            foreach (var (z, n) in NombresDelServidor()) nombres[z] = n;
            var elegido = Ajustes.PersonajeDBID;
            return new
            {
                orden = "personajes.leer",
                ok = true,
                elegido = lista.Any(x => x.DBID == elegido) ? elegido : null,
                personajes = lista.Select(x => new
                {
                    dbid = x.DBID,
                    nombre = x.Nombre,
                    nivel = x.Nivel,
                    nivelSub = x.NivelSub,
                    clase = Nombres.Clase(x.Clase),
                    claseSub = x.ClaseSub > 0 ? Nombres.Clase(x.ClaseSub) : null,
                    zona = x.Zona,
                    zonaNombre = nombres.TryGetValue(x.Zona, out var n) ? n : CatalogoZonas.Generico(x.Zona),
                    esGM = x.EsGM,
                    ultimaSalida = x.UltimaSalida?.ToLocalTime().ToString("yyyy-MM-ddTHH:mm:ss"),
                }),
            };
        }
        catch (ErrorBaseDeDatos e)
        {
            _bitacora.Error("personajes.leer", e.Frase, e.Detalle);
            return new { orden = "personajes.leer", ok = false, frase = e.Frase, apagada = e.Apagada };
        }
    }

    /// <summary>«Falta el mapa»: zonas que la base tiene con NPC pero sin mapa. Se pide una vez por visita a la pestaña Zonas.</summary>
    private async Task<object> ZonasSinMapaAsync(CancellationToken ct)
    {
        const string orden = "zonas.sinMapa";
        try
        {
            var (_, bd, zonas) = Conexion();
            var (conNpc, vacias) = await ZonasSinMapa.LeerAsync(bd, ct);
            var nombres = await NombresSeguros(zonas, ct);
            return new
            {
                orden,
                ok = true,
                vacias,
                zonas = conNpc.Select(z => new { numero = z.Numero, npcs = z.Npcs, nombre = nombres.TryGetValue(z.Numero, out var n) ? n : CatalogoZonas.Generico(z.Numero) }),
            };
        }
        catch (ErrorBaseDeDatos e)
        {
            _bitacora.Aviso(orden, e.Frase, e.Detalle);
            return new { orden, ok = false, frase = e.Frase, apagada = e.Apagada };
        }
    }

    private async Task<IReadOnlyDictionary<int, string>> NombresSeguros(CatalogoZonas zonas, CancellationToken ct)
    {
        try { return await zonas.NombresAsync(ct); }
        catch (ErrorBaseDeDatos e)
        {
            _bitacora.Aviso("zonas.nombres", Tx.T("ord.log.nombresZonas"), e.Detalle);
            return new Dictionary<int, string>();
        }
    }

    /// <summary>Guarda carpeta y personaje de la preparación. «Preparado» no cambia: lo pone el paso del permiso.</summary>
    private object Guardar(JsonElement? datos, bool terminar)
    {
        var actual = Ajustes;
        var carpeta = Propiedad(datos, "carpeta") is { ValueKind: JsonValueKind.String } c ? c.GetString() : null;
        var dbid = Propiedad(datos, "personajeDBID") is { ValueKind: JsonValueKind.Number } d && d.TryGetInt32(out var n) ? n : (int?)null;

        if (carpeta is not null && !RevisionCarpeta.Completa(RevisionCarpeta.Revisar(carpeta)))
            return new { orden = "preparacion.guardar", ok = false, frase = Tx.T("ord.juegoNoEnCarpeta") };

        var nuevo = actual with
        {
            CarpetaJuego = carpeta ?? actual.CarpetaJuego,
            PersonajeDBID = dbid ?? actual.PersonajeDBID,
        };
        _almacen.Guardar(nuevo);
        _bitacora.Info("preparacion.guardar", terminar ? Tx.T("ord.log.prepGuardada") : Tx.T("ord.log.ajustesGuardados"));
        return new { orden = "preparacion.guardar", ok = true };
    }

    private object ElegirPersonaje(JsonElement? datos)
    {
        if (datos is not { ValueKind: JsonValueKind.Number } d || !d.TryGetInt32(out var dbid) || dbid <= 0)
            return new { orden = "personaje.elegir", ok = false };
        _almacen.Guardar(Ajustes with { PersonajeDBID = dbid });
        _bitacora.Info("personaje.elegir", Tx.T("ord.log.personajeCambiado"));
        return new { orden = "personaje.elegir", ok = true, personajeDBID = dbid };
    }

    private object EstadoPermiso()
    {
        if (_permiso is null) return new { orden = "permiso.estado", disponible = false };
        return new
        {
            orden = "permiso.estado",
            disponible = true,
            tienePermiso = _permiso.TienePermiso(),
            preparado = Ajustes.Preparado,
            hayRespaldo = _respaldos?.MasAntiguo() is not null,
            servicios = _permiso.Estado().Select(x => new
            {
                nombre = ServiciosDelJuego.Nombre(x.Nombre),
                inicio = ServiciosDelJuego.EnPalabras(x.Inicio),
                manual = x.Inicio == TipoInicio.Manual,
            }),
        };
    }

    private async Task<object> DarPermisoAsync(CancellationToken ct)
    {
        if (_permiso is null) return new { orden = "permiso.dar", ok = false, frase = Tx.T("ord.sinPermisoVersion") };
        var r = await _permiso.DarAsync(ct);
        if (r.Ok)
        {
            _almacen.Guardar(Ajustes with { Preparado = true });
            _bitacora.Info("permiso.dar", r.Frase, $"Backup: {r.Respaldo}");
        }
        else if (r.Cancelado) _bitacora.Aviso("permiso.dar", Tx.T("ord.log.permisoCancelado"));
        else _bitacora.Error("permiso.dar", r.Frase, r.Detalle);
        return new { orden = "permiso.dar", ok = r.Ok, cancelado = r.Cancelado, frase = r.Frase };
    }

    private async Task<object> DeshacerPermisoAsync(CancellationToken ct)
    {
        var respaldo = _respaldos?.MasAntiguo();
        if (_permiso is null || respaldo is null)
            return new { orden = "permiso.deshacer", ok = false, frase = Tx.T("ord.sinRespaldo") };
        var r = await _permiso.DeshacerAsync(respaldo, ct);
        if (r.Ok)
        {
            _almacen.Guardar(Ajustes with { Preparado = false });
            _bitacora.Info("permiso.deshacer", r.Frase, $"Backup used: {respaldo}");
        }
        else if (r.Cancelado) _bitacora.Aviso("permiso.deshacer", Tx.T("ord.log.deshacerCancelado"));
        else _bitacora.Error("permiso.deshacer", r.Frase, r.Detalle);
        return new { orden = "permiso.deshacer", ok = r.Ok, cancelado = r.Cancelado, frase = r.Frase };
    }

    public ControlServidor? Servidor => _servidor;

    private static object SinServidor(string orden) => new { orden, ok = false, frase = Tx.T("ord.sinServidorVersion") };

    private static object Progreso(string orden, Servidor.Progreso p) => new
    {
        orden,
        estado = p.Estado,
        frase = p.Frase,
        operando = p.Operando,
        cuenta = p.Cuenta,
        pasos = p.Pasos.Select(x => new { clave = x.Clave, titulo = x.Titulo, estado = x.Estado.ToString().ToLowerInvariant(), detalle = x.Detalle }),
    };

    private static object Zonas(VistaZonas v) => new
    {
        orden = "zonas.leer",
        servidor = v.Servidor,
        frase = v.Frase,
        minutosVacia = v.MinutosVacia,
        megasLibres = v.MegasLibres,
        megasZonas = v.MegasZonas,
        abiertas = v.Abiertas.Select(z => new
        {
            numero = z.Numero,
            nombre = z.Nombre,
            region = z.Region,
            grupo = z.Grupo,
            ordenGrupo = z.OrdenGrupo,
            estado = z.Estado switch
            {
                EstadoZona.Abriendo => "abriendo",
                EstadoZona.Abierta => "abierta",
                EstadoZona.Cerrando => "cerrando",
                EstadoZona.NoContesta => "nocontesta",
                _ => "fallo",
            },
            jugadores = z.Jugadores,
            megas = z.Megas,
            cierraEn = z.CierraEn,
            frase = z.Frase,
        }),
        todas = v.Todas.Select(z => new { numero = z.Numero, nombre = z.Nombre, region = z.Region, grupo = z.Grupo, ordenGrupo = z.OrdenGrupo }),
    };

    private static object Prueba(ControlServidor.ResultadoPrueba r) => new
    {
        orden = "servidor.probar",
        ok = r.Ok,
        frase = r.Frase,
        enXml = r.EnXml,
        enControlador = r.EnControlador,
        corriendo = r.Corriendo,
        diferencias = r.Diferencias.Take(20),
        masDiferencias = Math.Max(0, r.Diferencias.Count - 20),
        zona = r.Zona?.Numero,
        zonaNombre = r.Zona?.Nombre,
        indexZona = r.IndexZona,
        encendieron = r.Encendieron,
    };

    private IEnumerable<(int Zona, string Nombre)> NombresDelServidor()
    {
        ListaControlador lista;
        try { lista = LeerLista(); }
        catch (Exception e) when (e is IOException or System.Xml.XmlException or UnauthorizedAccessException) { yield break; }
        foreach (var g in lista.Entradas.Where(e => e.Zona is not null && lista.EsDelMundo(e)).GroupBy(e => e.Zona!.Value))
            if (lista.Zona(g.Key) is { } e && ListaControlador.NombreLegible(e.Nombre) is { } n) yield return (g.Key, n);
    }

    /// <summary>RAServerController.xml de la carpeta del juego, leído de nuevo en cada operación.</summary>
    private ListaControlador LeerLista()
    {
        var carpeta = Ajustes.CarpetaJuego;
        return ListaControlador.Leer(Path.Combine(carpeta, "Server", "Controller", "RAServerController.xml"), carpeta);
    }

    /// <summary>
    /// Zona del personaje elegido, sin canal (V5). Sin personaje: la zona 1, la de entrada del juego.
    /// El nombre sale de la lista del servidor, que lo trae en español («ZONE_17 [Bosque Norte De Janost]»).
    /// </summary>
    private async Task<ZonaDeInicio> ZonaDeInicioAsync(CancellationToken ct)
    {
        var lista = await Lector().PersonajesAsync(ct);
        var p = lista.FirstOrDefault(x => x.DBID == Ajustes.PersonajeDBID);
        int zona = p?.Zona ?? 1;
        string? nombre = null;
        try { nombre = LeerLista().Zona(zona) is { } e ? ListaControlador.NombreLegible(e.Nombre) : null; }
        catch (Exception e) when (e is IOException or System.Xml.XmlException or UnauthorizedAccessException) { }
        nombre ??= await Conexion().Item3.NombreAsync(zona, ct);
        return new ZonaDeInicio(zona, nombre, p?.Nombre);
    }

    /// <summary>
    /// Quién más está conectado: cuentas con IsLogin = 1 que no son la del personaje elegido. Se nombra
    /// por su personaje (la cuenta no se muestra en pantalla). Sin verificar: si IsLogin vuelve a 0 enseguida al salir.
    /// </summary>
    private async Task<IReadOnlyList<string>> InvitadosAsync(CancellationToken ct)
    {
        var lector = Lector();
        var propia = (await lector.PersonajesAsync(ct)).FirstOrDefault(x => x.DBID == Ajustes.PersonajeDBID)?.Cuenta;
        var conexiones = await lector.ConexionesAsync(ct);
        return conexiones
            .Where(c => propia is null || !string.Equals(c.Cuenta, propia, StringComparison.OrdinalIgnoreCase))
            .Select(c => c.Personaje ?? Tx.T("srv.invitado"))
            .ToList();
    }

    /// <summary>Primera vez que Runes Of Mods vio conectada cada cuenta: respaldo de «desde» si la base no lo dice.</summary>
    private readonly Dictionary<string, DateTime> _vistas = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Conexiones (flujo, paso 9, tanda B): cuenta, personaje, zona y desde cuándo. Solo lectura.
    /// Con el servidor apagado no se consulta (IsLogin puede quedarse en 1 si el servidor se cayó).
    /// «desde» sale de PlayerAccount.LastLoginTime; si no está o es anterior a la hora en que se vio, se usa esa
    /// hora y se marca como aproximada.
    /// </summary>
    private async Task<object> ConexionesAsync(CancellationToken ct)
    {
        const string orden = "conexiones.leer";
        // Recién abierta la app el estado guardado puede decir «apagado» aunque el servidor corra: se confirma.
        var estado = _servidor?.Progreso.Estado;
        if (estado == "apagado") estado = (await _servidor!.ConsultarAsync(ct)).Estado;
        if (_servidor is null || estado is "apagado" or "apagando")
        {
            lock (_vistas) _vistas.Clear();
            return new { orden, ok = true, encendido = false, conexiones = Array.Empty<object>() };
        }
        try
        {
            var lector = Lector();
            var conexiones = await lector.ConexionesAsync(ct);
            var entradas = await lector.UltimasEntradasAsync(ct);
            string? propia = null;
            if (Ajustes.PersonajeDBID is int dbid)
                propia = (await lector.PersonajesAsync(ct)).FirstOrDefault(x => x.DBID == dbid)?.Cuenta;

            IReadOnlyList<Conectado> lista;
            lock (_vistas) lista = Conectados.Armar(conexiones, entradas, propia, _vistas, DateTime.Now);
            var filas = new List<object>();
            foreach (var c in lista)
                filas.Add(new
                {
                    cuenta = c.Cuenta,
                    personaje = c.Personaje,
                    zona = c.Zona,
                    zonaNombre = c.Zona is int z ? await NombreZonaAsync(z, ct) : null,
                    desde = c.Desde.ToString("yyyy-MM-ddTHH:mm:ss"),
                    aproximado = c.Aproximado,
                    tuya = c.Tuya,
                });
            return new { orden, ok = true, encendido = true, conexiones = filas };
        }
        catch (ErrorBaseDeDatos e)
        {
            if (e.Apagada) return new { orden, ok = true, encendido = false, conexiones = Array.Empty<object>() };
            _bitacora.Error(orden, e.Frase, e.Detalle);
            return new { orden, ok = false, frase = e.Frase };
        }
    }

    /// <summary>Nombre legible de una zona: primero la lista del servidor y, si no, el catálogo de la base.</summary>
    private async Task<string> NombreZonaAsync(int zona, CancellationToken ct)
    {
        try { if (LeerLista().Zona(zona) is { } e) return ListaControlador.NombreLegible(e.Nombre); }
        catch (Exception e) when (e is IOException or System.Xml.XmlException or UnauthorizedAccessException) { }
        return await Conexion().Item3.NombreAsync(zona, ct);
    }

    private (string, IBaseDeDatos, CatalogoZonas) Conexion()
    {
        var instancia = Ajustes.InstanciaSql;
        if (_conexion is not { } c || c.Instancia != instancia)
        {
            var bd = new BaseConReintento(_crearBase(instancia), _bitacora);
            _conexion = c = (instancia, bd, new CatalogoZonas(bd, _columnaEspanol));
        }
        return c;
    }

    private LectorJuego Lector() => new(Conexion().Item2);

    private static string? Texto(JsonElement? e) => e is { ValueKind: JsonValueKind.String } s ? s.GetString() : null;

    private static JsonElement? Propiedad(JsonElement? e, string nombre) =>
        e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(nombre, out var v) ? v : null;
}
