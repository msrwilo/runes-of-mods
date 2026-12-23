using System.Text.Json;
using RunesOfMods.Nucleo.Datos;
using RunesOfMods.Nucleo.Juego;

namespace RunesOfMods.Nucleo;

// Pestañas «Tienda» (M6) y «Festividades» (M7). Mismo patrón que Conexiones: la orden entra por el puente y sale un objeto.
public sealed partial class Ordenes
{
    private Tienda? TiendaActual()
    {
        if (_rutas is null) return null;
        var instancia = Ajustes.InstanciaSql;
        if (_tienda is not { } t || t.Instancia != instancia)
        {
            var escritor = _crearEscritor?.Invoke(instancia);
            _tienda = t = (instancia, new Tienda(Conexion().Item2, escritor, _bitacora, _rutas.RespaldosBd, _reloj));
        }
        return t.Tienda;
    }

    private CategoriasPropias? _categoriasPropias;

    /// <summary>Los nombres propios de las categorías; al crearse, NombresTienda los empieza a usar.</summary>
    private CategoriasPropias? Propias()
    {
        if (_rutas is null) return null;
        if (_categoriasPropias is null)
        {
            _categoriasPropias = new CategoriasPropias(Path.Combine(_rutas.Datos, "tienda-categorias-propias.json"), Path.Combine(_rutas.Respaldos, "tienda"), _bitacora, _reloj);
            var p = _categoriasPropias;
            NombresTienda.Propio = p.Nombre;
        }
        return _categoriasPropias;
    }

    private static object SinTienda(string orden) => new { orden, ok = false, frase = Tx.T("tienda.err.sinTienda") };

    private object ErrorTienda(string orden, ErrorBaseDeDatos e)
    {
        _bitacora.Error(orden, e.Frase, e.Detalle);
        return new { orden, ok = false, frase = e.Apagada ? Tx.T("tienda.err.apagada") : e.Frase, apagada = e.Apagada };
    }

    private static int Entero(JsonElement? d, string nombre) =>
        Propiedad(d, nombre) is { ValueKind: JsonValueKind.Number } n && n.TryGetInt32(out var v) ? v : -1;

    private async Task<object> TiendaLeerAsync(JsonElement? datos, CancellationToken ct)
    {
        const string orden = "tienda.leer";
        if (TiendaActual() is not { } tienda) return SinTienda(orden);
        var propias = Propias()?.Leer() ?? new Dictionary<string, string>();
        var texto = Propiedad(datos, "texto") is { ValueKind: JsonValueKind.String } t ? t.GetString() ?? "" : "";
        bool quitados = Booleano(datos, "quitados") ?? false;
        int desde = Math.Max(0, Entero(datos, "desde")), cuantos = Entero(datos, "cuantos") is > 0 and var c ? c : 50;
        try
        {
            int[]? filtro = Propiedad(datos, "categoria") is { ValueKind: JsonValueKind.Array } fc && fc.GetArrayLength() is >= 1 and <= 3
                && fc.EnumerateArray().All(x => x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out _))
                ? fc.EnumerateArray().Select(x => x.GetInt32()).ToArray() : null;
            var l = await tienda.LeerAsync(texto, quitados, desde, cuantos, ct, filtro, Entero(datos, "moneda"));
            return new
            {
                orden,
                ok = true,
                total = l.Total,
                quitados,
                articulos = l.Articulos.Select(a => new
                {
                    guid = a.Guid, objeto = a.Objeto, nombre = a.Nombre,
                    categoria = new[] { a.Tipo, a.Sub, a.Sub2 }, ruta = NombresTienda.Ruta(a.Tipo, a.Sub, a.Sub2),
                    diamantes = a.Diamantes, bonificacion = a.Bonificacion, gratis = a.Gratis, oculto = a.Oculto,
                }),
                categorias = l.Categorias.Select(x => new
                {
                    categoria = new[] { x.Tipo, x.Sub, x.Sub2 }, cuantos = x.Cuantos, quitados = x.Quitados, enJuego = x.EnJuego,
                    grupo = NombresTienda.Grupo(x.Tipo), sub = NombresTienda.Sub(x.Tipo, x.Sub), hoja = NombresTienda.Hoja(x.Tipo, x.Sub, x.Sub2),
                    ruta = NombresTienda.Ruta(x.Tipo, x.Sub, x.Sub2),
                }),
                propias = propias.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => new { clave = x.Key, nombre = x.Value }),
            };
        }
        catch (ErrorBaseDeDatos e) { return ErrorTienda(orden, e); }
    }

    /// <summary>Iconos de una lista de objetos: { "203574": "data:image/png;base64,…" }. Los que no tienen icono suelto no salen.</summary>
    private async Task<object> TiendaIconosAsync(JsonElement? datos, CancellationToken ct)
    {
        const string orden = "tienda.iconos";
        if (TiendaActual() is not { } tienda || _rutas is null) return SinTienda(orden);
        var ids = Propiedad(datos, "objetos") is { ValueKind: JsonValueKind.Array } a
            ? a.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out _)).Select(x => x.GetInt32()).Take(Tienda.MaximoDeIconos).ToList()
            : [];
        try
        {
            var campos = await tienda.IconosAsync(ids, ct);
            var iconos = new Dictionary<string, string>();
            var lector = new IconosJuego(() => Ajustes.CarpetaJuego, Path.Combine(_rutas.Datos, "iconos"));
            foreach (var (id, campo) in campos)
                if (lector.DataUrl(campo) is { } url) iconos[id.ToString()] = url;
            return new { orden, ok = true, iconos };
        }
        catch (ErrorBaseDeDatos e) { return ErrorTienda(orden, e); }
    }

    private async Task<object> TiendaBuscarAsync(JsonElement? datos, CancellationToken ct)
    {
        const string orden = "tienda.buscarObjeto";
        if (TiendaActual() is not { } tienda) return SinTienda(orden);
        var texto = Propiedad(datos, "texto") is { ValueKind: JsonValueKind.String } t ? t.GetString() ?? "" : "";
        try
        {
            var r = await tienda.BuscarObjetoAsync(texto, ct);
            return new
            {
                orden,
                ok = true,
                objetos = r.Select(o => new
                {
                    id = o.Id, nombre = o.Nombre, yaSeVende = o.YaSeVende,
                    sugerido = o.Sugerido is { } s ? new { categoria = new[] { s.Tipo, s.Sub, s.Sub2 }, diamantes = s.Diamantes, bonificacion = s.Bonificacion, gratis = s.Gratis } : null,
                }),
            };
        }
        catch (ErrorBaseDeDatos e) { return ErrorTienda(orden, e); }
    }

    private async Task<object> TiendaAgregarAsync(JsonElement? datos, CancellationToken ct)
    {
        const string orden = "tienda.agregar";
        if (TiendaActual() is not { } tienda) return SinTienda(orden);
        int[]? cat = Propiedad(datos, "categoria") is { ValueKind: JsonValueKind.Array } a && a.GetArrayLength() == 3
            && a.EnumerateArray().All(x => x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out _))
            ? a.EnumerateArray().Select(x => x.GetInt32()).ToArray() : null;
        if (cat is null) return new { orden, ok = false, frase = Tx.T("tienda.err.categoria") };
        var pedido = new PedidoAlta(Entero(datos, "objeto"), cat[0], cat[1], cat[2], Entero(datos, "diamantes"), Entero(datos, "bonificacion"), Entero(datos, "gratis"));
        var r = await tienda.AgregarAsync(pedido, ct);
        return new { orden, ok = r.Ok, frase = r.Frase, guid = r.Guid };
    }

    private async Task<object> TiendaLlenarAsync(CancellationToken ct)
    {
        const string orden = "tienda.llenar";
        if (TiendaActual() is not { } tienda) return SinTienda(orden);
        var r = await tienda.LlenarAsync(TiendaInicial.Leer(), ct);
        return new { orden, ok = r.Ok, frase = r.Frase };
    }

    private async Task<object> TiendaCambiarVigenciaAsync(string orden, JsonElement? datos, CancellationToken ct)
    {
        if (TiendaActual() is not { } tienda) return SinTienda(orden);
        int guid = Entero(datos, "guid");
        if (guid <= 0) return new { orden, ok = false, frase = Tx.T("tienda.err.noHayFila") };
        var r = orden == "tienda.quitar" ? await tienda.QuitarAsync(guid, ct) : await tienda.RestaurarAsync(guid, ct);
        return new { orden, ok = r.Ok, frase = r.Frase, guid = r.Guid };
    }

    private async Task<object> TiendaCambiarPrecioAsync(JsonElement? datos, CancellationToken ct)
    {
        const string orden = "tienda.cambiarPrecio";
        if (TiendaActual() is not { } tienda) return SinTienda(orden);
        int guid = Entero(datos, "guid");
        if (guid <= 0) return new { orden, ok = false, frase = Tx.T("tienda.err.noHayFila") };
        var r = await tienda.CambiarPrecioAsync(guid, Entero(datos, "diamantes"), Entero(datos, "bonificacion"), Entero(datos, "gratis"), ct);
        return new { orden, ok = r.Ok, frase = r.Frase, guid = r.Guid };
    }

    private async Task<object> TiendaMoverAsync(JsonElement? datos, CancellationToken ct)
    {
        const string orden = "tienda.mover";
        if (TiendaActual() is not { } tienda) return SinTienda(orden);
        int guid = Entero(datos, "guid");
        var cat = Propiedad(datos, "categoria") is { ValueKind: JsonValueKind.Array } a && a.GetArrayLength() == 3
            && a.EnumerateArray().All(x => x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out _)) ? a.EnumerateArray().Select(x => x.GetInt32()).ToArray() : null;
        if (guid <= 0) return new { orden, ok = false, frase = Tx.T("tienda.err.noHayFila") };
        if (cat is null) return new { orden, ok = false, frase = Tx.T("tienda.err.destino") };
        var propias = Propias()?.Leer().Keys.ToHashSet(StringComparer.Ordinal) ?? [];
        var r = await tienda.MoverAsync(guid, cat[0], cat[1], cat[2], propias, ct);
        return new { orden, ok = r.Ok, frase = r.Frase, guid = r.Guid };
    }

    /// <summary>Nombre propio de una categoría (vacío = volver al de siempre, o quitar la categoría nueva).</summary>
    private object TiendaNombrarCategoria(JsonElement? datos)
    {
        const string orden = "tienda.nombrarCategoria";
        if (Propias() is not { } p) return SinTienda(orden);
        var clave = Propiedad(datos, "clave") is { ValueKind: JsonValueKind.String } c ? c.GetString() ?? "" : "";
        var nombre = Propiedad(datos, "nombre") is { ValueKind: JsonValueKind.String } n ? n.GetString() ?? "" : "";
        if (p.Nombrar(clave, nombre) is { } error) return new { orden, ok = false, frase = Tx.T(error) };
        return new { orden, ok = true, clave, frase = Tx.T(nombre.Trim().Length == 0 ? "tienda.ok.nombreQuitado" : "tienda.ok.nombre", ("nombre", nombre.Trim())) };
    }

    // ───────────────────────── Festividades ─────────────────────────

    private Festividades? FestividadesActual()
    {
        if (_rutas is null) return null;
        return _festividades ??= new Festividades(() => Festividades.RutaIni(Ajustes.CarpetaJuego), _rutas.ArchivoFestividades, _rutas.RespaldosIni, _bitacora,
            () => _servidor?.Progreso.Estado is { } e && e != "apagado",
            () => Path.Combine(Ajustes.CarpetaJuego, "Resource", "fdb", "data.fdb"));
    }

    private object LeerFestividades()
    {
        const string orden = "festividades.leer";
        if (FestividadesActual() is not { } f) return new { orden, ok = false, frase = Tx.T("festi.err.sinFestividades") };
        var v = f.Leer(_reloj());
        return new
        {
            orden,
            ok = true,
            hayArchivo = v.HayArchivo,
            archivo = v.Archivo,
            pendienteReinicio = v.PendienteReinicio,
            servidorEncendido = _servidor?.Progreso.Estado is { } e && e != "apagado",
            festividades = v.Festividades.Select(x => new
            {
                etiqueta = x.Etiqueta,
                modo = x.Modo == ModoFestividad.PorFecha ? "fecha" : x.Modo.ToString().ToLowerInvariant(),
                encendida = x.Encendida,
                coincide = x.Coincide,
                porFechaDisponible = x.PorFechaDisponible,
                fechasPropias = x.FechasPropias,
                fechasDeCajon = x.FechasDeCajon is { } c ? new { desde = new[] { c.MesDesde, c.DiaDesde }, hasta = new[] { c.MesHasta, c.DiaHasta } } : null,
                ventana = x.Ventana is { } w ? new { desde = new[] { w.MesDesde, w.DiaDesde }, hasta = new[] { w.MesHasta, w.DiaHasta } } : null,
                dentroDeLaVentana = x.DentroDeLaVentana,
            }),
        };
    }

    private object GuardarFestividad(JsonElement? datos)
    {
        const string orden = "festividades.guardar";
        if (FestividadesActual() is not { } f) return new { orden, ok = false, frase = Tx.T("festi.err.sinFestividades") };
        int etiqueta = Entero(datos, "etiqueta");
        var modoTexto = Propiedad(datos, "modo") is { ValueKind: JsonValueKind.String } m ? m.GetString() : null;
        ModoFestividad? modo = modoTexto?.ToLowerInvariant() switch
        {
            "apagada" => ModoFestividad.Apagada, "encendida" => ModoFestividad.Encendida, "fecha" => ModoFestividad.PorFecha, _ => null,
        };
        if (modo is null) return new { orden, ok = false, frase = Tx.T("festi.err.modo") };
        var r = f.Elegir(etiqueta, modo.Value, _reloj());
        return new { orden, ok = r.Ok, frase = r.Frase, cambio = r.Cambio };
    }

    private object GuardarFechasDeFestividad(JsonElement? datos)
    {
        const string orden = "festividades.fechas";
        if (FestividadesActual() is not { } f) return new { orden, ok = false, frase = Tx.T("festi.err.sinFestividades") };
        int etiqueta = Entero(datos, "etiqueta");
        Ventana? nueva = null;
        if (Propiedad(datos, "restablecer") is not { ValueKind: JsonValueKind.True })
            nueva = new Ventana(Entero(datos, "mesDesde"), Entero(datos, "diaDesde"), Entero(datos, "mesHasta"), Entero(datos, "diaHasta"));
        var r = f.CambiarFechas(etiqueta, nueva, _reloj());
        return new { orden, ok = r.Ok, frase = r.Frase, cambio = r.Cambio };
    }

    /// <summary>
    /// Al abrir la app y cada hora: las festividades en «Por fecha» se ajustan al reloj de la PC. Devuelve las que cambiaron
    /// (etiqueta y si quedó encendida) y si el servidor está encendido (entonces el cambio pide reiniciarlo).
    /// </summary>
    public (IReadOnlyList<(int Etiqueta, bool Encendida)> Cambios, bool ServidorEncendido) RevisarFestividades()
    {
        if (FestividadesActual() is not { } f) return ([], false);
        var cambios = f.RevisarFechas(_reloj()).Select(c => (c.Festividad.Etiqueta, c.Encendida)).ToList();
        return (cambios, _servidor?.Progreso.Estado is { } e && e != "apagado");
    }
}
