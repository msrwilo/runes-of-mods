using System.Globalization;
using RunesOfMods.Nucleo.Datos;

namespace RunesOfMods.Nucleo.Juego;

/// <summary>Categoría de la tienda: las tres columnas SellType, SellType1 y SellType2, y cuántos artículos vigentes y quitados tiene.</summary>
public sealed record CategoriaTienda(int Tipo, int Sub, int Sub2, int Cuantos, int Quitados = 0, int EnJuego = -1);

/// <summary>Un renglón de NewShopInfo, con el nombre del objeto (español si lo hay, si no inglés).</summary>
public sealed record ArticuloTienda(int Guid, int Objeto, string Nombre, int Tipo, int Sub, int Sub2, int Diamantes, int Bonificacion, int Gratis, bool Quitado, int Oculto = -1);

/// <summary>
/// Por qué el juego esconde un artículo. Es la misma regla del servidor (NetDC_DepartmentStoreChild::_SQLCmdOnTimeProc):
/// el objeto tiene que llevar la marca «tienda» (bit 0x4 de su mode) o la de «tienda gratis» (0x8) con precio gratis,
/// y algún precio mayor que cero. Lo que no pasa, el servidor no lo manda y su categoría no sale si se queda vacía.
/// </summary>
public static class OcultoEnJuego
{
    public const int SinDato = -1, Visible = 0, SinMarca = 1, GratisSinMarca = 2, SinPrecio = 3, OtroMundo = 4;

    /// <summary>Objetos con columna mode en ObjectData (las runas y llaves no la tienen: quedan «sin dato»).</summary>
    public const string Modos =
        "(SELECT guid, mode FROM ObjectData.dbo.ItemObjectDB UNION ALL SELECT guid, mode FROM ObjectData.dbo.ArmorObjectDB " +
        "UNION ALL SELECT guid, mode FROM ObjectData.dbo.WeaponObjectDB UNION ALL SELECT guid, mode FROM ObjectData.dbo.RecipeObjectDB)";

    /// <summary>Expresión SQL con n = NewShopInfo y o = <see cref="Modos"/>.</summary>
    public const string Expresion =
        "CASE WHEN o.mode IS NULL THEN -1 WHEN n.World1 <> 1 THEN 4 " +
        "WHEN n.Sell_Cost <= 0 AND n.Sell_Cost_Bonus <= 0 AND n.Sell_Cost_Free <= 0 THEN 3 " +
        "WHEN (o.mode & 4) = 0 AND ((o.mode & 8) = 0 OR n.Sell_Cost_Free = 0) THEN 1 " +
        "WHEN (o.mode & 4) <> 0 AND (o.mode & 8) = 0 AND n.Sell_Cost_Free <> 0 THEN 2 ELSE 0 END";

    /// <summary>La misma regla en C#, para las pruebas y para quien no pase por SQL.</summary>
    public static int Calcular(int? mode, int mundo1, int diamantes, int bonificacion, int gratis)
    {
        if (mode is not { } m) return SinDato;
        if (mundo1 != 1) return OtroMundo;
        if (diamantes <= 0 && bonificacion <= 0 && gratis <= 0) return SinPrecio;
        if ((m & 4) == 0 && ((m & 8) == 0 || gratis == 0)) return SinMarca;
        if ((m & 4) != 0 && (m & 8) == 0 && gratis != 0) return GratisSinMarca;
        return Visible;
    }
}

public sealed record ListaTienda(int Total, IReadOnlyList<ArticuloTienda> Articulos, IReadOnlyList<CategoriaTienda> Categorias);

/// <summary>Un objeto que ya existe en ObjectData. «Sugerido» = cómo se vende hoy, si ya se vende (para precargar el formulario).</summary>
public sealed record ObjetoBuscado(int Id, string Nombre, bool YaSeVende, PedidoAlta? Sugerido);

/// <summary>Lo que Wilo pide agregar a la tienda.</summary>
public sealed record PedidoAlta(int Objeto, int Tipo, int Sub, int Sub2, int Diamantes, int Bonificacion, int Gratis);

/// <summary>Resultado de una acción de la tienda: la frase ya va en el idioma elegido.</summary>
public sealed record ResultadoTienda(bool Ok, string Frase, int? Guid = null);

/// <summary>Las reglas de «buena lógica» de la tienda, sin acceso a nada para poder probarlas.</summary>
public static class ReglasTienda
{
    public const int PrecioMaximo = 999_999;

    /// <summary>Clave de texto del primer error de la petición, o null si está bien.</summary>
    public static string? Validar(PedidoAlta p, IReadOnlyCollection<CategoriaTienda> categorias, bool objetoExiste)
    {
        if (p.Objeto <= 0 || !objetoExiste) return "tienda.err.objetoNoExiste";
        if (p.Diamantes < 0 || p.Bonificacion < 0 || p.Gratis < 0
            || p.Diamantes > PrecioMaximo || p.Bonificacion > PrecioMaximo || p.Gratis > PrecioMaximo) return "tienda.err.precioFuera";
        if (p.Diamantes == 0 && p.Bonificacion == 0 && p.Gratis == 0) return "tienda.err.sinPrecio";
        if (!categorias.Any(c => c.Tipo == p.Tipo && c.Sub == p.Sub && c.Sub2 == p.Sub2)) return "tienda.err.categoria";
        return null;
    }

    /// <summary>Clave de texto del primer error de unos precios nuevos, o null si están bien.</summary>
    public static string? ValidarPrecios(int diamantes, int bonificacion, int gratis)
    {
        if (diamantes < 0 || bonificacion < 0 || gratis < 0
            || diamantes > PrecioMaximo || bonificacion > PrecioMaximo || gratis > PrecioMaximo) return "tienda.err.precioFuera";
        if (diamantes == 0 && bonificacion == 0 && gratis == 0) return "tienda.err.sinPrecio";
        return null;
    }

    /// <summary>Escapa % _ [ para usar un texto de búsqueda dentro de LIKE.</summary>
    /// <summary>Grupo 1..255 (el cliente lo lee como un byte y descarta el 0); subcategoría 1..255; tercer nivel -1 (ninguno) o 1..255.</summary>
    public static bool DestinoValido(int t, int t1, int t2) => t is >= 1 and <= 255 && t1 is >= 1 and <= 255 && (t2 == -1 || t2 is >= 1 and <= 255);

    /// <summary>«3», «3.2» o «3.2.1», la misma clave de los nombres.</summary>
    public static string Clave(int t, int t1 = -1, int t2 = -1) => t1 < 0 ? $"{t}" : t2 < 0 ? $"{t}.{t1}" : $"{t}.{t1}.{t2}";

    public static string PatronLike(string texto) =>
        "%" + texto.Trim().Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%";
}

/// <summary>
/// Pestaña «Tienda» (M6): lee y escribe ROM_ImportDB.dbo.NewShopInfo. Nunca borra: «quitar» le baja la vigencia
/// y «volver a poner» se la devuelve. Antes de escribir: validar, respaldo .bak (si falla, no se escribe) y bitácora.
/// </summary>
public sealed class Tienda(IBaseDeDatos lectura, IEscritorBase? escritor, Bitacora bitacora, string carpetaRespaldos, Func<DateTime>? reloj = null)
{
    /// <summary>Tablas de ObjectData donde viven los artículos que se venden (los 2 359 de hoy caen todos aquí). Lista fija: nunca viene de la interfaz.</summary>
    public static readonly IReadOnlyList<string> TablasDeObjetos =
        ["ItemObjectDB", "ArmorObjectDB", "WeaponObjectDB", "RuneObjectDB", "RecipeObjectDB", "KeyItemObjectDB"];

    /// <summary>Un respaldo sirve para varias acciones seguidas si es de hace menos de esto.</summary>
    public static readonly TimeSpan VidaDelRespaldo = TimeSpan.FromMinutes(10);
    public const int MaximoDeResultados = 30;

    private readonly Func<DateTime> _reloj = reloj ?? (() => DateTime.Now);
    private (DateTime Hora, string Archivo)? _ultimoRespaldo;
    private readonly SemaphoreSlim _uno = new(1, 1);

    // Se arma una vez: «SELECT guid FROM dbo.X WHERE guid = @id UNION ALL …»
    private static string SqlExiste(string variable) =>
        string.Join(" UNION ALL ", TablasDeObjetos.Select(t => $"SELECT guid FROM dbo.{t} WHERE guid = {variable}"));

    private static string TodosLosObjetos =>
        string.Join(" UNION ALL ", TablasDeObjetos.Select(t => $"SELECT guid FROM dbo.{t}"));

    public static readonly string SqlObjetoExiste = $"SELECT TOP 1 guid FROM ({SqlExiste("@id")}) x";

    public const string SqlCategorias =
        "SELECT n.SellType AS t, n.SellType1 AS t1, n.SellType2 AS t2, SUM(CASE WHEN n.Sell_EndTime > '" + SentenciasTienda.FinQuitado + "' THEN 1 ELSE 0 END) AS n, " +
        "SUM(CASE WHEN n.Sell_EndTime = '" + SentenciasTienda.FinQuitado + "' THEN 1 ELSE 0 END) AS nq, " +
        "SUM(CASE WHEN n.Sell_EndTime > '" + SentenciasTienda.FinQuitado + "' AND (" + OcultoEnJuego.Expresion + ") <= 0 THEN 1 ELSE 0 END) AS nj " +
        "FROM dbo.NewShopInfo n LEFT JOIN " + OcultoEnJuego.Modos + " o ON o.guid = n.Item_OrgObjID1 " +
        "GROUP BY n.SellType, n.SellType1, n.SellType2 ORDER BY n.SellType, n.SellType1, n.SellType2";

    private const string Nombre = "s.Content AS en, s.Content_Language14 AS es";

    public static string SqlLista(bool quitados) =>
        "SELECT n.GUID AS guid, n.Item_OrgObjID1 AS objeto, n.SellType AS t, n.SellType1 AS t1, n.SellType2 AS t2, " +
        $"n.Sell_Cost AS dia, n.Sell_Cost_Bonus AS bon, n.Sell_Cost_Free AS gra, {Nombre}, {OcultoEnJuego.Expresion} AS oculto, COUNT(*) OVER() AS total " +
        "FROM dbo.NewShopInfo n LEFT JOIN ObjectData.dbo.StringDB s ON s.KeyStr = 'Sys' + CAST(n.Item_OrgObjID1 AS varchar(12)) + '_name' " +
        $"LEFT JOIN {OcultoEnJuego.Modos} o ON o.guid = n.Item_OrgObjID1 " +
        $"WHERE n.Sell_EndTime {(quitados ? "=" : ">")} '{SentenciasTienda.FinQuitado}' " +
        "AND (@c0 = -9 OR n.SellType = @c0) AND (@c1 = -9 OR n.SellType1 = @c1) AND (@c2 = -9 OR n.SellType2 = @c2) " +
        "AND (@p = N'' OR s.Content_Language14 LIKE @p OR s.Content LIKE @p OR CAST(n.Item_OrgObjID1 AS varchar(12)) = @num) " +
        "AND (@m = 0 OR (@m = 1 AND n.Sell_Cost > 0) OR (@m = 2 AND n.Sell_Cost_Bonus > 0) OR (@m = 3 AND n.Sell_Cost_Free > 0)) " +
        "ORDER BY n.SellType, n.SellType1, n.SellType2, n.GUID OFFSET @desde ROWS FETCH NEXT @cuantos ROWS ONLY";

    public static readonly string SqlBuscarObjetos =
        $"SELECT TOP {MaximoDeResultados} s.orgobjid AS id, {Nombre} FROM dbo.StringDB s " +
        "WHERE s.KeyStr LIKE N'Sys%[_]name' AND (s.Content_Language14 LIKE @p OR s.Content LIKE @p) " +
        $"AND s.orgobjid IN ({TodosLosObjetos}) ORDER BY s.orgobjid";

    /// <summary>Dónde está el icono de cada objeto: ImageID del objeto → ImageObjectDB.ActField («interface/icons/…»).</summary>
    public static string SqlIconos(int cuantos) =>
        "SELECT x.guid AS id, m.ActField AS icono FROM (" +
        string.Join(" UNION ALL ", TablasDeObjetos.Select(t => $"SELECT guid, ImageID FROM dbo.{t} WHERE guid IN ({string.Join(", ", Enumerable.Range(0, cuantos).Select(i => "@o" + i))})")) +
        ") x JOIN dbo.ImageObjectDB m ON m.guid = x.ImageID";

    public const int MaximoDeIconos = 120;

    public static readonly string SqlNombreDeObjeto = $"SELECT TOP 1 {Nombre} FROM dbo.StringDB s WHERE s.KeyStr = @clave";

    public const string SqlFila =
        "SELECT n.GUID AS guid, n.Item_OrgObjID1 AS objeto, n.SellType AS t, n.SellType1 AS t1, n.SellType2 AS t2, n.Sell_Cost AS dia, n.Sell_Cost_Bonus AS bon, " +
        "n.Sell_Cost_Free AS gra, n.Sell_EndTime AS fin FROM dbo.NewShopInfo n WHERE n.GUID = @guid";

    // ───────────────────────── Lectura ─────────────────────────

    /// <summary>Valor de @c0, @c1 o @c2 que quiere decir «cualquiera» (sin filtrar por esa columna).</summary>
    public const int CualquierCategoria = -9;

    /// <param name="categoria">Opcional: [tipo], [tipo, sub] o [tipo, sub, sub2]; lo que no se da, no filtra.</param>
    public async Task<ListaTienda> LeerAsync(string texto, bool quitados, int desde, int cuantos, CancellationToken ct = default, IReadOnlyList<int>? categoria = null, int moneda = 0)
    {
        desde = Math.Max(0, desde);
        cuantos = Math.Clamp(cuantos, 1, 200);
        texto = (texto ?? "").Trim();
        var sql = SqlLista(quitados);
        ConsultaSegura.Validar(SentenciasTienda.Base, sql);
        var filas = await lectura.ConsultarAsync(SentenciasTienda.Base, sql, [
            new("@p", texto.Length == 0 ? "" : ReglasTienda.PatronLike(texto)),
            new("@num", texto.Length is > 0 and <= 9 && texto.All(char.IsAsciiDigit) ? texto : "-"),
            new("@desde", desde), new("@cuantos", cuantos), new("@m", Math.Clamp(moneda, 0, 3)),
            new("@c0", Filtro(categoria, 0)), new("@c1", Filtro(categoria, 1)), new("@c2", Filtro(categoria, 2))], ct);
        var articulos = filas.Select(f => new ArticuloTienda(f.Entero("guid"), f.Entero("objeto"), NombreDe(f), f.Entero("t"), f.Entero("t1"), f.Entero("t2"),
            f.Entero("dia"), f.Entero("bon"), f.Entero("gra"), quitados, f["oculto"] is null ? OcultoEnJuego.SinDato : f.Entero("oculto"))).ToList();
        int total = filas.Count > 0 ? filas[0].Entero("total") : 0;
        return new ListaTienda(total, articulos, await CategoriasAsync(ct));
    }

    private static int Filtro(IReadOnlyList<int>? categoria, int i) => categoria is not null && i < categoria.Count ? categoria[i] : CualquierCategoria;

    public async Task<IReadOnlyList<CategoriaTienda>> CategoriasAsync(CancellationToken ct = default)
    {
        ConsultaSegura.Validar(SentenciasTienda.Base, SqlCategorias);
        var filas = await lectura.ConsultarAsync(SentenciasTienda.Base, SqlCategorias, [], ct);
        return filas.Select(f => new CategoriaTienda(f.Entero("t"), f.Entero("t1"), f.Entero("t2"), f.Entero("n"), f["nq"] is null ? 0 : f.Entero("nq"), f["nj"] is null ? -1 : f.Entero("nj"))).ToList();
    }

    /// <summary>Objeto → texto de ImageObjectDB.ActField (solo los que lo tienen). Hasta <see cref="MaximoDeIconos"/> objetos por pedido.</summary>
    public async Task<IReadOnlyDictionary<int, string>> IconosAsync(IReadOnlyList<int> objetos, CancellationToken ct = default)
    {
        var ids = objetos.Where(x => x > 0).Distinct().Take(MaximoDeIconos).ToList();
        if (ids.Count == 0) return new Dictionary<int, string>();
        var sql = SqlIconos(ids.Count);
        ConsultaSegura.Validar("ObjectData", sql);
        var filas = await lectura.ConsultarAsync("ObjectData", sql, ids.Select((id, i) => new Parametro("@o" + i, id)).ToList(), ct);
        var r = new Dictionary<int, string>();
        foreach (var f in filas)
            if (f.Texto("icono") is { Length: > 0 } t) r.TryAdd(f.Entero("id"), t);
        return r;
    }

    /// <summary>Busca objetos que ya existen. Un número busca ese objeto; un texto, por nombre en español o inglés (mínimo 2 letras).</summary>
    public async Task<IReadOnlyList<ObjetoBuscado>> BuscarObjetoAsync(string texto, CancellationToken ct = default)
    {
        texto = (texto ?? "").Trim();
        var encontrados = new List<(int Id, string Nombre)>();
        if (texto.Length is > 0 and <= 9 && texto.All(char.IsAsciiDigit))
        {
            int id = int.Parse(texto, CultureInfo.InvariantCulture);
            if (await ObjetoExisteAsync(id, ct)) encontrados.Add((id, await NombreDeObjetoAsync(id, ct)));
        }
        else if (texto.Length >= 2)
        {
            ConsultaSegura.Validar("ObjectData", SqlBuscarObjetos);
            foreach (var f in await lectura.ConsultarAsync("ObjectData", SqlBuscarObjetos, [new("@p", ReglasTienda.PatronLike(texto))], ct))
                encontrados.Add((f.Entero("id"), NombreDe(f)));
        }
        if (encontrados.Count == 0) return [];

        var sugeridos = await SugeridosAsync(encontrados.Select(x => x.Id).ToList(), ct);
        return encontrados.Select(x => new ObjetoBuscado(x.Id, x.Nombre, sugeridos.ContainsKey(x.Id), sugeridos.GetValueOrDefault(x.Id))).ToList();
    }

    /// <summary>Cómo se vende hoy cada objeto (la primera fila vigente), para los que ya se venden.</summary>
    private async Task<Dictionary<int, PedidoAlta>> SugeridosAsync(IReadOnlyList<int> ids, CancellationToken ct)
    {
        var nombres = ids.Select((_, i) => "@o" + i).ToList();
        var sql = "SELECT n.Item_OrgObjID1 AS objeto, n.SellType AS t, n.SellType1 AS t1, n.SellType2 AS t2, n.Sell_Cost AS dia, n.Sell_Cost_Bonus AS bon, n.Sell_Cost_Free AS gra " +
                  $"FROM dbo.NewShopInfo n WHERE n.Sell_EndTime > '{SentenciasTienda.FinQuitado}' AND n.Item_OrgObjID1 IN ({string.Join(", ", nombres)}) ORDER BY n.GUID";
        ConsultaSegura.Validar(SentenciasTienda.Base, sql);
        var filas = await lectura.ConsultarAsync(SentenciasTienda.Base, sql, ids.Select((id, i) => new Parametro("@o" + i, id)).ToList(), ct);
        var r = new Dictionary<int, PedidoAlta>();
        foreach (var f in filas)
            r.TryAdd(f.Entero("objeto"), new PedidoAlta(f.Entero("objeto"), f.Entero("t"), f.Entero("t1"), f.Entero("t2"), f.Entero("dia"), f.Entero("bon"), f.Entero("gra")));
        return r;
    }

    private async Task<bool> ObjetoExisteAsync(int id, CancellationToken ct)
    {
        if (id <= 0) return false;
        ConsultaSegura.Validar("ObjectData", SqlObjetoExiste);
        return (await lectura.ConsultarAsync("ObjectData", SqlObjetoExiste, [new("@id", id)], ct)).Count > 0;
    }

    private async Task<string> NombreDeObjetoAsync(int id, CancellationToken ct)
    {
        ConsultaSegura.Validar("ObjectData", SqlNombreDeObjeto);
        var f = await lectura.ConsultarAsync("ObjectData", SqlNombreDeObjeto, [new("@clave", $"Sys{id}_name")], ct);
        return f.Count > 0 ? NombreDe(f[0]) : $"#{id}";
    }

    /// <summary>
    /// El nombre en el idioma de la pantalla: la base solo trae español e inglés, así que español para el español y inglés para
    /// los demás; si falta uno se usa el otro (y si falta todo, «#N»).
    /// </summary>
    private static string NombreDe(Fila f)
    {
        var es = f.Texto("es"); var en = f.Texto("en");
        bool clave(string t) => t.StartsWith("Sys", StringComparison.Ordinal) && t.EndsWith("_name", StringComparison.Ordinal);
        bool espanol = Textos.Actual.Idioma == Textos.Base;
        var (primero, segundo) = espanol ? (es, en) : (en, es);
        if (primero.Length > 0 && !clave(primero)) return primero;
        if (segundo.Length > 0 && !clave(segundo)) return segundo;
        int id = f["objeto"] is not null ? f.Entero("objeto") : f.Entero("id");
        return $"#{id}";
    }

    // ───────────────────────── Escritura ─────────────────────────

    public async Task<ResultadoTienda> AgregarAsync(PedidoAlta p, CancellationToken ct = default)
    {
        await _uno.WaitAsync(ct);
        try
        {
            IReadOnlyList<CategoriaTienda> categorias;
            bool existe;
            try { categorias = await CategoriasAsync(ct); existe = await ObjetoExisteAsync(p.Objeto, ct); }
            catch (ErrorBaseDeDatos e) { return Fallo("tienda.agregar", e); }
            if (ReglasTienda.Validar(p, categorias, existe) is { } clave) return new(false, Tx.T(clave));

            var nombre = await NombreDeObjetoAsync(p.Objeto, ct);
            var (ok, respaldo, error) = await RespaldarAsync(ct);
            if (!ok) return error!;
            try
            {
                var filas = await escritor!.EjecutarAsync(SentenciasTienda.Agregar, [
                    new("@objeto", p.Objeto), new("@t", p.Tipo), new("@t1", p.Sub), new("@t2", p.Sub2),
                    new("@diamantes", p.Diamantes), new("@bonificacion", p.Bonificacion), new("@gratis", p.Gratis)], ct);
                if (filas.Count == 0) return new(false, Tx.T("tienda.err.duplicado"));
                int guid = filas[0].Entero("GUID");
                bitacora.Info("tienda.agregar", Tx.T("tienda.log.agregado", ("nombre", nombre), ("objeto", p.Objeto)),
                    $"GUID {guid}; item {p.Objeto}; category {p.Tipo}/{p.Sub}/{p.Sub2}; diamonds {p.Diamantes}; bonus {p.Bonificacion}; free {p.Gratis}; backup {respaldo}");
                return new(true, Tx.T("tienda.ok.agregado", ("nombre", nombre)), guid);
            }
            catch (ErrorBaseDeDatos e) { return Fallo("tienda.agregar", e, respaldo); }
        }
        finally { _uno.Release(); }
    }

    public Task<ResultadoTienda> QuitarAsync(int guid, CancellationToken ct = default) => CambiarVigenciaAsync(guid, quitar: true, ct);
    public Task<ResultadoTienda> RestaurarAsync(int guid, CancellationToken ct = default) => CambiarVigenciaAsync(guid, quitar: false, ct);

    private async Task<ResultadoTienda> CambiarVigenciaAsync(int guid, bool quitar, CancellationToken ct)
    {
        string accion = quitar ? "tienda.quitar" : "tienda.restaurar";
        await _uno.WaitAsync(ct);
        try
        {
            Fila? fila;
            try
            {
                ConsultaSegura.Validar(SentenciasTienda.Base, SqlFila);
                fila = (await lectura.ConsultarAsync(SentenciasTienda.Base, SqlFila, [new("@guid", guid)], ct)).FirstOrDefault();
            }
            catch (ErrorBaseDeDatos e) { return Fallo(accion, e); }
            if (fila is null) return new(false, Tx.T("tienda.err.noHayFila"));
            bool vigente = fila.Fecha("fin") is { } fin && fin > new DateTime(2000, 1, 1, 0, 0, 1);
            if (quitar && !vigente) return new(false, Tx.T("tienda.err.yaQuitado"));
            if (!quitar && vigente) return new(false, Tx.T("tienda.err.yaVigente"));

            int objeto = fila.Entero("objeto");
            var nombre = await NombreDeObjetoAsync(objeto, ct);
            var (ok, respaldo, error) = await RespaldarAsync(ct);
            if (!ok) return error!;
            try
            {
                var filas = await escritor!.EjecutarAsync(quitar ? SentenciasTienda.Quitar : SentenciasTienda.Restaurar, [new("@guid", guid)], ct);
                if (filas.Count == 0)
                    return new(false, Tx.T(quitar ? "tienda.err.yaQuitado" : "tienda.err.duplicadoAlRestaurar"));
                bitacora.Info(accion, Tx.T(quitar ? "tienda.log.quitado" : "tienda.log.restaurado", ("nombre", nombre), ("objeto", objeto)),
                    $"GUID {guid}; item {objeto}; previous end date {fila.Fecha("fin"):yyyy-MM-dd}; backup {respaldo}");
                return new(true, Tx.T(quitar ? "tienda.ok.quitado" : "tienda.ok.restaurado", ("nombre", nombre)), guid);
            }
            catch (ErrorBaseDeDatos e) { return Fallo(accion, e, respaldo); }
        }
        finally { _uno.Release(); }
    }

    /// <summary>Cambia los tres precios de un artículo vigente. Mismo camino que las demás: validar, respaldo y bitácora.</summary>
    public async Task<ResultadoTienda> CambiarPrecioAsync(int guid, int diamantes, int bonificacion, int gratis, CancellationToken ct = default)
    {
        const string accion = "tienda.cambiarPrecio";
        if (ReglasTienda.ValidarPrecios(diamantes, bonificacion, gratis) is { } clave) return new(false, Tx.T(clave));
        await _uno.WaitAsync(ct);
        try
        {
            Fila? fila;
            try
            {
                ConsultaSegura.Validar(SentenciasTienda.Base, SqlFila);
                fila = (await lectura.ConsultarAsync(SentenciasTienda.Base, SqlFila, [new("@guid", guid)], ct)).FirstOrDefault();
            }
            catch (ErrorBaseDeDatos e) { return Fallo(accion, e); }
            if (fila is null) return new(false, Tx.T("tienda.err.noHayFila"));
            bool vigente = fila.Fecha("fin") is { } fin && fin > new DateTime(2000, 1, 1, 0, 0, 1);
            if (!vigente) return new(false, Tx.T("tienda.err.precioQuitado"));

            int objeto = fila.Entero("objeto");
            var nombre = await NombreDeObjetoAsync(objeto, ct);
            var (ok, respaldo, error) = await RespaldarAsync(ct);
            if (!ok) return error!;
            try
            {
                var filas = await escritor!.EjecutarAsync(SentenciasTienda.CambiarPrecio, [
                    new("@guid", guid), new("@diamantes", diamantes), new("@bonificacion", bonificacion), new("@gratis", gratis)], ct);
                if (filas.Count == 0) return new(false, Tx.T("tienda.err.precioQuitado"));
                bitacora.Info(accion, Tx.T("tienda.log.precio", ("nombre", nombre), ("objeto", objeto)),
                    $"GUID {guid}; item {objeto}; before: diamonds {fila.Entero("dia")}, bonus {fila.Entero("bon")}, free {fila.Entero("gra")}; " +
                    $"now: diamonds {diamantes}, bonus {bonificacion}, free {gratis}; backup {respaldo}");
                return new(true, Tx.T("tienda.ok.precio", ("nombre", nombre)), guid);
            }
            catch (ErrorBaseDeDatos e) { return Fallo(accion, e, respaldo); }
        }
        finally { _uno.Release(); }
    }

    /// <summary>
    /// Pasa un artículo vigente a otra categoría (lo que hace arrastrarlo en la pestaña). La categoría de destino tiene que existir
    /// en la base o en las categorías propias de la app; el grupo solo no basta (todas las filas del juego llevan subcategoría).
    /// </summary>
    public async Task<ResultadoTienda> MoverAsync(int guid, int t, int t1, int t2, IReadOnlyCollection<string> propias, CancellationToken ct = default)
    {
        const string accion = "tienda.mover";
        if (!ReglasTienda.DestinoValido(t, t1, t2)) return new(false, Tx.T("tienda.err.destino"));
        await _uno.WaitAsync(ct);
        try
        {
            Fila? fila;
            IReadOnlyList<CategoriaTienda> categorias;
            try
            {
                ConsultaSegura.Validar(SentenciasTienda.Base, SqlFila);
                fila = (await lectura.ConsultarAsync(SentenciasTienda.Base, SqlFila, [new("@guid", guid)], ct)).FirstOrDefault();
                categorias = await CategoriasAsync(ct);
            }
            catch (ErrorBaseDeDatos e) { return Fallo(accion, e); }
            if (fila is null) return new(false, Tx.T("tienda.err.noHayFila"));
            if (!(fila.Fecha("fin") is { } fin && fin > new DateTime(2000, 1, 1, 0, 0, 1))) return new(false, Tx.T("tienda.err.moverQuitado"));
            var clave = ReglasTienda.Clave(t, t1, t2);
            if (!categorias.Any(c => c.Tipo == t && c.Sub == t1 && c.Sub2 == t2) && !propias.Contains(clave)) return new(false, Tx.T("tienda.err.categoria"));
            var (a0, a1, a2) = (fila.Entero("t"), fila.Entero("t1"), fila.Entero("t2"));
            if (a0 == t && a1 == t1 && a2 == t2) return new(false, Tx.T("tienda.err.mismaCategoria"));

            int objeto = fila.Entero("objeto");
            var nombre = await NombreDeObjetoAsync(objeto, ct);
            var (ok, respaldo, error) = await RespaldarAsync(ct);
            if (!ok) return error!;
            try
            {
                var filas = await escritor!.EjecutarAsync(SentenciasTienda.Mover, [new("@guid", guid), new("@t", t), new("@t1", t1), new("@t2", t2)], ct);
                if (filas.Count == 0) return new(false, Tx.T("tienda.err.yaEnDestino"));
                var ruta = NombresTienda.Ruta(t, t1, t2);
                bitacora.Info(accion, Tx.T("tienda.log.movido", ("nombre", nombre), ("ruta", ruta)),
                    $"GUID {guid}; item {objeto}; before {a0}/{a1}/{a2}; now {t}/{t1}/{t2}; backup {respaldo}");
                return new(true, Tx.T("tienda.ok.movido", ("nombre", nombre), ("ruta", ruta)), guid);
            }
            catch (ErrorBaseDeDatos e) { return Fallo(accion, e, respaldo); }
        }
        finally { _uno.Release(); }
    }

    /// <summary>Pone los artículos del juego en una tienda vacía. Si ya hay alguno (también quitado), no hace nada.</summary>
    public async Task<ResultadoTienda> LlenarAsync(IReadOnlyList<ArticuloInicial> articulos, CancellationToken ct = default)
    {
        await _uno.WaitAsync(ct);
        try
        {
            if (articulos.Count == 0) return new(false, Tx.T("tienda.err.sinLista"));
            var (ok, respaldo, error) = await RespaldarAsync(ct);
            if (!ok) return error!;
            try
            {
                var filas = await escritor!.EjecutarAsync(SentenciasTienda.Llenar, [new("@datos", TiendaInicial.Xml(articulos))], ct);
                if (filas.Count == 0) return new(false, Tx.T("tienda.err.noVacia"));
                bitacora.Info("tienda.llenar", Tx.T("tienda.log.llena", ("n", filas.Count)), $"{filas.Count} rows; backup {respaldo}");
                return new(true, Tx.T("tienda.ok.llena", ("n", filas.Count)));
            }
            catch (ErrorBaseDeDatos e) { return Fallo("tienda.llenar", e, respaldo); }
        }
        finally { _uno.Release(); }
    }

    /// <summary>Respaldo .bak antes de escribir. Si no se puede, no se escribe nada.</summary>
    private async Task<(bool Ok, string? Archivo, ResultadoTienda? Error)> RespaldarAsync(CancellationToken ct)
    {
        if (escritor is null) return (false, null, new(false, Tx.T("tienda.err.sinEscritura")));
        var ahora = _reloj();
        if (_ultimoRespaldo is { } u && ahora - u.Hora < VidaDelRespaldo && ahora >= u.Hora) return (true, u.Archivo, null);
        var archivo = Path.Combine(carpetaRespaldos, $"{SentenciasTienda.Base}-{ahora:yyyyMMdd-HHmmss}.bak");
        try
        {
            Directory.CreateDirectory(carpetaRespaldos);
            await escritor.RespaldarAsync(SentenciasTienda.Base, archivo, ct);
            _ultimoRespaldo = (ahora, archivo);
            return (true, archivo, null);
        }
        catch (Exception e) when (e is ErrorBaseDeDatos or IOException or UnauthorizedAccessException)
        {
            var detalle = e is ErrorBaseDeDatos b ? b.Detalle : e.ToString();
            bitacora.Error("tienda.respaldo", Tx.T("tienda.log.respaldoFallo"), $"{archivo}\n{detalle}");
            return (false, null, new(false, Tx.T("tienda.err.respaldo")));
        }
    }

    private ResultadoTienda Fallo(string accion, ErrorBaseDeDatos e, string? respaldo = null)
    {
        bitacora.Error(accion, e.Frase, respaldo is null ? e.Detalle : $"{e.Detalle}\nbackup {respaldo}");
        return new(false, e.Apagada ? Tx.T("tienda.err.apagada") : e.Frase);
    }
}
