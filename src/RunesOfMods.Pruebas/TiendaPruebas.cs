using System.Text.Json;
using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Datos;
using RunesOfMods.Nucleo.Juego;

namespace RunesOfMods.Pruebas;

/// <summary>Escritor de mentira: anota el orden de lo que se pidió y contesta lo que se le prepare.</summary>
public sealed class EscritorFalso : IEscritorBase
{
    public List<string> Orden { get; } = [];
    public List<(SentenciaEscritura Sentencia, IReadOnlyList<Parametro> Parametros)> Escritas { get; } = [];
    public List<string> Respaldos { get; } = [];
    public Exception? FallaRespaldo { get; set; }
    public Exception? FallaEscritura { get; set; }
    public Func<SentenciaEscritura, IReadOnlyList<Fila>> Responder { get; set; } = _ => [BaseFalsa.F(("GUID", 2652))];

    public Task RespaldarAsync(string baseDeDatos, string archivo, CancellationToken ct = default)
    {
        Orden.Add("respaldo"); Respaldos.Add(archivo);
        return FallaRespaldo is null ? Task.CompletedTask : Task.FromException(FallaRespaldo);
    }

    public Task<IReadOnlyList<Fila>> EjecutarAsync(SentenciaEscritura sentencia, IReadOnlyList<Parametro> parametros, CancellationToken ct = default)
    {
        Orden.Add("escritura"); Escritas.Add((sentencia, parametros));
        return FallaEscritura is null ? Task.FromResult(Responder(sentencia)) : Task.FromException<IReadOnlyList<Fila>>(FallaEscritura);
    }
}

/// <summary>Tienda (M6): reglas, orden respaldo → escritura, SQL cerrado y lectura. Todo con bases falsas: la real no se toca.</summary>
public static class TiendaPruebas
{
    private static readonly DateTime Hoy = new(2026, 12, 5, 12, 0, 0);

    private static BaseFalsa BaseConTienda(bool existe = true, DateTime? fin = null) => new()
    {
        Responder = (_, sql) =>
        {
            if (sql == Tienda.SqlCategorias)
                return [BaseFalsa.F(("t", 3), ("t1", 2), ("t2", 1), ("n", 390)), BaseFalsa.F(("t", 8), ("t1", 1), ("t2", 2), ("n", 66))];
            if (sql == Tienda.SqlObjetoExiste) return existe ? [BaseFalsa.F(("guid", 206200))] : [];
            if (sql == Tienda.SqlNombreDeObjeto) return [BaseFalsa.F(("en", "Mammoth Mount"), ("es", "Montura Mamut"))];
            if (sql == Tienda.SqlFila)
                return [BaseFalsa.F(("guid", 2651), ("objeto", 206200), ("t", 3), ("t1", 2), ("t2", 1), ("dia", 10), ("bon", 0), ("gra", 0), ("fin", fin ?? new DateTime(2031, 1, 1)))];
            return [];
        },
    };

    private static (Tienda Tienda, BaseFalsa Base, EscritorFalso Escritor, string Dir, Bitacora Bitacora) Armar(bool existe = true, DateTime? fin = null, Func<DateTime>? reloj = null)
    {
        var dir = Temporal.Carpeta();
        var bd = BaseConTienda(existe, fin);
        var escritor = new EscritorFalso();
        var bitacora = new Bitacora(Path.Combine(dir, "bitacora"));
        return (new Tienda(bd, escritor, bitacora, Path.Combine(dir, "bd"), reloj ?? (() => Hoy)), bd, escritor, dir, bitacora);
    }

    private static readonly PedidoAlta Pedido = new(206200, 3, 2, 1, 10, 0, 0);

    // ── SQL cerrado ──

    [Prueba]
    public static void SoloSePuedeEscribirConLasCincoSentenciasConocidas()
    {
        foreach (var s in SentenciasTienda.Todas) EscrituraSegura.Validar(s);
        Afirmar.Igual(5, SentenciasTienda.Todas.Count, "Son cinco");

        void Rechaza(SentenciaEscritura s, string que)
        {
            try { EscrituraSegura.Validar(s); }
            catch (InvalidOperationException) { return; }
            throw new FalloDePrueba($"Debía rechazar: {que}");
        }
        Rechaza(new("tienda.agregar", "ROM_ImportDB", "DELETE FROM dbo.NewShopInfo"), "SQL libre");
        Rechaza(SentenciasTienda.Quitar with { Sql = SentenciasTienda.Quitar.Sql + " OR 1=1" }, "SQL con un pedazo de más");
        Rechaza(SentenciasTienda.Quitar with { BaseDeDatos = "ROM_World" }, "otra base");
        Rechaza(new("otra", "ROM_ImportDB", SentenciasTienda.Quitar.Sql), "nombre desconocido");
    }

    [Prueba]
    public static void ElArchivoDelRespaldoNoPuedeTraerComillasNiRutasRaras()
    {
        EscrituraSegura.ValidarArchivoDeRespaldo("ROM_ImportDB", @"D:\x\ROM_ImportDB-1.bak");
        foreach (var malo in new[] { @"D:\x\a'; DROP.bak", @"relativo.bak", @"D:\x\a.txt" })
        {
            try { EscrituraSegura.ValidarArchivoDeRespaldo("ROM_ImportDB", malo); }
            catch (InvalidOperationException) { continue; }
            throw new FalloDePrueba($"Debía rechazar «{malo}»");
        }
        // Desde el 6 dic 2026 también ROM_World (pestaña Personajes); las demás bases no.
        try { EscrituraSegura.ValidarArchivoDeRespaldo("ROM_Account", @"D:\x\a.bak"); }
        catch (InvalidOperationException) { return; }
        throw new FalloDePrueba("Solo se respaldan ROM_ImportDB y ROM_World");
    }

    [Prueba]
    public static void LasSentenciasNoBorranNadaYElInsertNoTocaOtrasFilas()
    {
        foreach (var s in SentenciasTienda.Todas)
            Afirmar.Cierto(!s.Sql.Contains("DELETE", StringComparison.OrdinalIgnoreCase) && !s.Sql.Contains("DROP", StringComparison.OrdinalIgnoreCase), $"{s.Nombre} no borra");
        Afirmar.Cierto(SentenciasTienda.Quitar.Sql.Contains("WHERE GUID = @guid"), "Quitar toca una sola fila");
        Afirmar.Cierto(SentenciasTienda.CambiarPrecio.Sql.Contains("WHERE GUID = @guid") && !SentenciasTienda.CambiarPrecio.Sql.Contains("Sell_EndTime ="), "Cambiar precio toca una sola fila y no la vigencia");
        Afirmar.Cierto(SentenciasTienda.Agregar.Sql.Contains("World1") && SentenciasTienda.Agregar.Sql.Contains("World30"), "Todas las columnas de mundo");
        Afirmar.Cierto(SentenciasTienda.Agregar.Sql.Contains("NOT EXISTS"), "Sin duplicados en la misma sentencia");
        Afirmar.Cierto(!SentenciasTienda.Agregar.Sql.Contains("(GUID,"), "El GUID lo pone la base (IDENTITY): no se manda");
    }

    [Prueba]
    public static void LasConsultasDeLecturaPasanPorLaRevisionDeSoloLectura()
    {
        ConsultaSegura.Validar("ROM_ImportDB", Tienda.SqlLista(false));
        ConsultaSegura.Validar("ROM_ImportDB", Tienda.SqlLista(true));
        ConsultaSegura.Validar("ROM_ImportDB", Tienda.SqlCategorias);
        ConsultaSegura.Validar("ROM_ImportDB", Tienda.SqlFila);
        ConsultaSegura.Validar("ObjectData", Tienda.SqlObjetoExiste);
        ConsultaSegura.Validar("ObjectData", Tienda.SqlBuscarObjetos);
        ConsultaSegura.Validar("ObjectData", Tienda.SqlNombreDeObjeto);
        Afirmar.Cierto(Tienda.TablasDeObjetos.All(t => Tienda.SqlObjetoExiste.Contains("dbo." + t)), "Las seis tablas");
    }

    // ── Reglas ──

    [Prueba]
    public static void LasReglasRechazanLoQueElServidorDescartaEnSilencio()
    {
        var cats = new[] { new CategoriaTienda(3, 2, 1, 390) };
        Afirmar.Nulo(ReglasTienda.Validar(Pedido, cats, true), "El caso bueno");
        Afirmar.Igual("tienda.err.objetoNoExiste", ReglasTienda.Validar(Pedido, cats, false), "Objeto inexistente");
        Afirmar.Igual("tienda.err.objetoNoExiste", ReglasTienda.Validar(Pedido with { Objeto = 0 }, cats, true), "Objeto 0");
        Afirmar.Igual("tienda.err.sinPrecio", ReglasTienda.Validar(Pedido with { Diamantes = 0 }, cats, true), "Sin ningún precio");
        Afirmar.Igual("tienda.err.precioFuera", ReglasTienda.Validar(Pedido with { Diamantes = -1 }, cats, true), "Negativo");
        Afirmar.Igual("tienda.err.precioFuera", ReglasTienda.Validar(Pedido with { Diamantes = 1_000_000 }, cats, true), "Pasa del tope");
        Afirmar.Igual("tienda.err.categoria", ReglasTienda.Validar(Pedido with { Tipo = 9 }, cats, true), "Categoría que no existe");
        Afirmar.Nulo(ReglasTienda.Validar(Pedido with { Diamantes = 0, Bonificacion = 280 }, cats, true), "Solo bonificación vale");
        Afirmar.Nulo(ReglasTienda.Validar(Pedido with { Diamantes = 0, Gratis = 95 }, cats, true), "Solo gratis vale");
    }

    [Prueba]
    public static void ElTextoDeBusquedaSeEscapaParaLike()
    {
        Afirmar.Igual("%mamut%", ReglasTienda.PatronLike("  mamut "), "Recorta");
        Afirmar.Igual("%100[%]%", ReglasTienda.PatronLike("100%"), "Porcentaje");
        Afirmar.Igual("%a[_]b%", ReglasTienda.PatronLike("a_b"), "Guion bajo");
        Afirmar.Igual("%[[]x%", ReglasTienda.PatronLike("[x"), "Corchete");
    }

    // ── Agregar ──

    [Prueba]
    public static async Task AgregarRespaldaPrimeroEscribeConParametrosYAnotaEnLaBitacora()
    {
        var (tienda, _, escritor, dir, bitacora) = Armar();
        var r = await tienda.AgregarAsync(Pedido);
        Afirmar.Igual(true, r.Ok, "Ok: " + r.Frase);
        Afirmar.Igual(2652, r.Guid ?? 0, "GUID nuevo");
        Afirmar.Igual("respaldo,escritura", string.Join(",", escritor.Orden), "Primero el respaldo");
        Afirmar.Cierto(escritor.Respaldos[0].StartsWith(Path.Combine(dir, "bd", "ROM_ImportDB-20261205-120000")) && escritor.Respaldos[0].EndsWith(".bak"), "Nombre del respaldo");
        var p = escritor.Escritas[0].Parametros.ToDictionary(x => x.Nombre, x => x.Valor);
        Afirmar.Igual(206200, (int)p["@objeto"], "Objeto"); Afirmar.Igual(3, (int)p["@t"], "Tipo"); Afirmar.Igual(2, (int)p["@t1"], "Sub");
        Afirmar.Igual(1, (int)p["@t2"], "Sub2"); Afirmar.Igual(10, (int)p["@diamantes"], "Diamantes");
        Afirmar.Igual("tienda.agregar", escritor.Escritas[0].Sentencia.Nombre, "Sentencia");
        var ev = bitacora.Leer().First(e => e.Accion == "tienda.agregar");
        Afirmar.Cierto(ev.Detalle!.Contains("GUID 2652") && ev.Detalle.Contains("respaldo "), "La bitácora lleva el GUID y el respaldo");
        Afirmar.Cierto(!ev.Detalle.Contains("cuenta", StringComparison.OrdinalIgnoreCase), "Sin datos de jugadores");
    }

    [Prueba]
    public static async Task SiElRespaldoFallaNoSeEscribeNada()
    {
        var (tienda, _, escritor, _, bitacora) = Armar();
        escritor.FallaRespaldo = new ErrorBaseDeDatos("x", "SqlException 3201: no se pudo abrir el archivo", false);
        var r = await tienda.AgregarAsync(Pedido);
        Afirmar.Igual(false, r.Ok, "No ok");
        Afirmar.Igual("respaldo", string.Join(",", escritor.Orden), "Solo el intento de respaldo");
        Afirmar.Cierto(bitacora.Leer().Any(e => e.Accion == "tienda.respaldo" && e.Nivel == Nivel.Error), "Queda en la bitácora");
    }

    [Prueba]
    public static async Task SiNoHayEscritorNoSeEscribe()
    {
        var dir = Temporal.Carpeta();
        var tienda = new Tienda(BaseConTienda(), null, new Bitacora(dir), Path.Combine(dir, "bd"), () => Hoy);
        var r = await tienda.AgregarAsync(Pedido);
        Afirmar.Igual(false, r.Ok, "No ok");
    }

    [Prueba]
    public static async Task UnaReglaRotaNoLlegaNiAlRespaldo()
    {
        var (tienda, _, escritor, _, _) = Armar(existe: false);
        var r = await tienda.AgregarAsync(Pedido);
        Afirmar.Igual(false, r.Ok, "No ok");
        Afirmar.Igual(0, escritor.Orden.Count, "Ni respaldo ni escritura");
    }

    [Prueba]
    public static async Task UnDuplicadoSeDiceYNoSeAgrega()
    {
        var (tienda, _, escritor, _, bitacora) = Armar();
        escritor.Responder = _ => [];   // el NOT EXISTS del INSERT no devolvió fila
        var r = await tienda.AgregarAsync(Pedido);
        Afirmar.Igual(false, r.Ok, "No ok");
        Afirmar.Cierto(!bitacora.Leer().Any(e => e.Accion == "tienda.agregar"), "No se anota como agregado");
    }

    [Prueba]
    public static async Task UnErrorDeLaBaseAlEscribirSeDiceConPalabrasLlanas()
    {
        var (tienda, _, escritor, _, bitacora) = Armar();
        escritor.FallaEscritura = new ErrorBaseDeDatos("La base respondió con un error.", "SqlException 547: x", false);
        var r = await tienda.AgregarAsync(Pedido);
        Afirmar.Igual(false, r.Ok, "No ok");
        Afirmar.Igual("La base respondió con un error.", r.Frase, "Frase");
        Afirmar.Cierto(bitacora.Leer().Any(e => e.Accion == "tienda.agregar" && e.Nivel == Nivel.Error && e.Detalle!.Contains("547")), "Detalle en la bitácora");
    }

    [Prueba]
    public static async Task ElRespaldoSeReutilizaDiezMinutosYLuegoSeHaceOtro()
    {
        var ahora = Hoy;
        var (tienda, _, escritor, _, _) = Armar(reloj: () => ahora);
        await tienda.AgregarAsync(Pedido);
        ahora = Hoy.AddMinutes(5);
        await tienda.AgregarAsync(Pedido with { Diamantes = 11 });
        Afirmar.Igual(1, escritor.Respaldos.Count, "Un solo respaldo en 5 minutos");
        ahora = Hoy.AddMinutes(11);
        await tienda.AgregarAsync(Pedido with { Diamantes = 12 });
        Afirmar.Igual(2, escritor.Respaldos.Count, "Pasados 10 minutos, otro");
    }

    // ── Quitar y volver a poner ──

    [Prueba]
    public static async Task QuitarBajaLaVigenciaYLoDiceEnLaBitacoraSinBorrar()
    {
        var (tienda, _, escritor, _, bitacora) = Armar();
        var r = await tienda.QuitarAsync(2651);
        Afirmar.Igual(true, r.Ok, "Ok: " + r.Frase);
        Afirmar.Igual("respaldo,escritura", string.Join(",", escritor.Orden), "Orden");
        Afirmar.Igual("tienda.quitar", escritor.Escritas[0].Sentencia.Nombre, "Sentencia");
        Afirmar.Igual(2651, (int)escritor.Escritas[0].Parametros.Single(x => x.Nombre == "@guid").Valor, "GUID");
        Afirmar.Cierto(bitacora.Leer().First(e => e.Accion == "tienda.quitar").Detalle!.Contains("vigencia anterior 2031-01-01"), "Anota la vigencia anterior");
    }

    [Prueba]
    public static async Task NoSeQuitaLoYaQuitadoNiSePoneLoVigente()
    {
        var quitado = new DateTime(2000, 1, 1);
        var (t1, _, e1, _, _) = Armar(fin: quitado);
        Afirmar.Igual(false, (await t1.QuitarAsync(2651)).Ok, "Ya estaba quitado");
        Afirmar.Igual(0, e1.Orden.Count, "No escribe");
        var (t2, _, e2, _, _) = Armar();
        Afirmar.Igual(false, (await t2.RestaurarAsync(2651)).Ok, "Ya estaba vigente");
        Afirmar.Igual(0, e2.Orden.Count, "No escribe");
    }

    [Prueba]
    public static async Task VolverAPonerUsaSuPropiaSentenciaYSiHayDuplicadoNoLoHace()
    {
        var (tienda, _, escritor, _, _) = Armar(fin: new DateTime(2000, 1, 1));
        var r = await tienda.RestaurarAsync(2651);
        Afirmar.Igual(true, r.Ok, "Ok: " + r.Frase);
        Afirmar.Igual("tienda.restaurar", escritor.Escritas[0].Sentencia.Nombre, "Sentencia");

        var (t2, _, e2, _, _) = Armar(fin: new DateTime(2000, 1, 1));
        e2.Responder = _ => [];   // el NOT EXISTS del UPDATE encontró otra fila vigente igual
        Afirmar.Igual(false, (await t2.RestaurarAsync(2651)).Ok, "Hay otra fila vigente igual");
    }

    [Prueba]
    public static async Task QuitarUnaFilaQueNoExisteSeDice()
    {
        var (tienda, bd, escritor, _, _) = Armar();
        bd.Responder = (_, _) => [];
        var r = await tienda.QuitarAsync(99999);
        Afirmar.Igual(false, r.Ok, "No ok");
        Afirmar.Igual(0, escritor.Orden.Count, "No escribe");
    }

    // ── Cambiar precio ──

    [Prueba]
    public static async Task CambiarPrecioRespaldaPrimeroEscribeLosTresPreciosYAnotaAntesYAhora()
    {
        var (tienda, _, escritor, _, bitacora) = Armar();
        var r = await tienda.CambiarPrecioAsync(2651, 25, 0, 40);
        Afirmar.Igual(true, r.Ok, "Ok: " + r.Frase);
        Afirmar.Igual("respaldo,escritura", string.Join(",", escritor.Orden), "Primero el respaldo");
        Afirmar.Igual("tienda.cambiarPrecio", escritor.Escritas[0].Sentencia.Nombre, "Sentencia");
        var p = escritor.Escritas[0].Parametros.ToDictionary(x => x.Nombre, x => x.Valor);
        Afirmar.Igual(2651, (int)p["@guid"], "GUID"); Afirmar.Igual(25, (int)p["@diamantes"], "Diamantes");
        Afirmar.Igual(0, (int)p["@bonificacion"], "Bonificación"); Afirmar.Igual(40, (int)p["@gratis"], "Gratis");
        var d = bitacora.Leer().First(e => e.Accion == "tienda.cambiarPrecio").Detalle!;
        Afirmar.Cierto(d.Contains("antes diamantes 10") && d.Contains("ahora diamantes 25"), "Anota el precio de antes y el de ahora");
    }

    [Prueba]
    public static async Task CambiarPrecioNoEscribeConPreciosMalosNiEnLoQuitadoNiEnLoQueNoExiste()
    {
        var (t1, _, e1, _, _) = Armar();
        Afirmar.Igual(false, (await t1.CambiarPrecioAsync(2651, 0, 0, 0)).Ok, "Sin ningún precio");
        Afirmar.Igual(false, (await t1.CambiarPrecioAsync(2651, -5, 0, 0)).Ok, "Negativo");
        Afirmar.Igual(false, (await t1.CambiarPrecioAsync(2651, 1_000_000, 0, 0)).Ok, "Pasa del tope");
        Afirmar.Igual(0, e1.Orden.Count, "Ni respaldo ni escritura");

        var (t2, _, e2, _, _) = Armar(fin: new DateTime(2000, 1, 1));
        Afirmar.Igual(false, (await t2.CambiarPrecioAsync(2651, 5, 0, 0)).Ok, "Quitado: primero hay que volver a ponerlo");
        Afirmar.Igual(0, e2.Orden.Count, "No escribe");

        var (t3, bd3, e3, _, _) = Armar();
        bd3.Responder = (_, _) => [];
        Afirmar.Igual(false, (await t3.CambiarPrecioAsync(99999, 5, 0, 0)).Ok, "Fila inexistente");
        Afirmar.Igual(0, e3.Orden.Count, "No escribe");
    }

    [Prueba]
    public static async Task SiLaFilaSeQuitoJustoAntesCambiarPrecioNoAnotaNada()
    {
        var (tienda, _, escritor, _, bitacora) = Armar();
        escritor.Responder = _ => [];   // el UPDATE no encontró fila vigente
        var r = await tienda.CambiarPrecioAsync(2651, 5, 0, 0);
        Afirmar.Igual(false, r.Ok, "No ok");
        Afirmar.Cierto(!bitacora.Leer().Any(e => e.Accion == "tienda.cambiarPrecio"), "No se anota como cambiado");
    }

    // ── Lectura ──

    [Prueba]
    public static async Task LeerFiltraPorCategoriaYTraeCuantosHayQuitadosEnCadaUna()
    {
        var bd = new BaseFalsa
        {
            Responder = (_, sql) => sql == Tienda.SqlCategorias ? [BaseFalsa.F(("t", 3), ("t1", 2), ("t2", 1), ("n", 390), ("nq", 4))] : [],
        };
        var dir = Temporal.Carpeta();
        var tienda = new Tienda(bd, null, new Bitacora(dir), dir);
        var todas = await tienda.LeerAsync("", false, 0, 50);
        var p0 = bd.Pedidas[0].Parametros.ToDictionary(x => x.Nombre, x => x.Valor);
        Afirmar.Igual(-9, (int)p0["@c0"], "Sin categoría: cualquiera"); Afirmar.Igual(-9, (int)p0["@c2"], "Sin categoría: cualquiera (2)");
        Afirmar.Igual(4, todas.Categorias[0].Quitados, "Quitados por categoría");
        await tienda.LeerAsync("", true, 0, 50, default, [3, 2]);
        var p1 = bd.Pedidas.Last(x => x.Sql != Tienda.SqlCategorias).Parametros.ToDictionary(x => x.Nombre, x => x.Valor);
        Afirmar.Igual(3, (int)p1["@c0"], "Tipo"); Afirmar.Igual(2, (int)p1["@c1"], "Sub"); Afirmar.Igual(-9, (int)p1["@c2"], "Sub2 sin filtrar");
    }

    [Prueba]
    public static async Task LeerPideLaPaginaConLaBusquedaEscapadaYPonaElNombreEnEspanol()
    {
        var bd = new BaseFalsa
        {
            Responder = (_, sql) => sql == Tienda.SqlLista(false)
                ? [BaseFalsa.F(("guid", 1), ("objeto", 203574), ("t", 1), ("t1", 1), ("t2", -1), ("dia", 0), ("bon", 280), ("gra", 0), ("en", "Moon Sword"), ("es", "Espada lunar"), ("total", 2651)),
                   BaseFalsa.F(("guid", 2), ("objeto", 201618), ("t", 1), ("t1", 1), ("t2", -1), ("dia", 5), ("bon", 0), ("gra", 0), ("en", "Sun Sword"), ("es", "Sys201618_name"), ("total", 2651)),
                   BaseFalsa.F(("guid", 3), ("objeto", 555), ("t", 1), ("t1", 1), ("t2", -1), ("dia", 5), ("bon", 0), ("gra", 0), ("en", null), ("es", null), ("total", 2651))]
                : sql == Tienda.SqlCategorias ? [BaseFalsa.F(("t", 1), ("t1", 1), ("t2", -1), ("n", 34))] : [],
        };
        var dir = Temporal.Carpeta();
        var lista = await new Tienda(bd, null, new Bitacora(dir), dir).LeerAsync("50%", false, 100, 50);
        var p = bd.Pedidas[0].Parametros.ToDictionary(x => x.Nombre, x => x.Valor);
        Afirmar.Igual("%50[%]%", (string)p["@p"], "Búsqueda escapada");
        Afirmar.Igual(100, (int)p["@desde"], "Desde"); Afirmar.Igual(50, (int)p["@cuantos"], "Cuántos");
        Afirmar.Igual(2651, lista.Total, "Total");
        Afirmar.Igual("Espada lunar", lista.Articulos[0].Nombre, "Español");
        Afirmar.Igual("Sun Sword", lista.Articulos[1].Nombre, "Si el español es la clave, inglés");
        Afirmar.Igual("#555", lista.Articulos[2].Nombre, "Sin nombre en la base");
        Afirmar.Igual(280, lista.Articulos[0].Bonificacion, "Bonificación");
        Afirmar.Igual(34, lista.Categorias[0].Cuantos, "Categorías");
    }

    [Prueba]
    public static async Task BuscarPorNumeroOPorNombreMarcaLoQueYaSeVende()
    {
        var bd = new BaseFalsa
        {
            Responder = (_, sql) =>
            {
                if (sql == Tienda.SqlObjetoExiste) return [BaseFalsa.F(("guid", 206200))];
                if (sql == Tienda.SqlNombreDeObjeto) return [BaseFalsa.F(("en", "Mammoth"), ("es", "Mamut"))];
                if (sql == Tienda.SqlBuscarObjetos) return [BaseFalsa.F(("id", 206200), ("en", "Mammoth"), ("es", "Mamut")), BaseFalsa.F(("id", 777), ("en", "Mammoth Egg"), ("es", ""))];
                if (sql.Contains("Item_OrgObjID1 IN")) return [BaseFalsa.F(("objeto", 206200), ("t", 3), ("t1", 2), ("t2", 1), ("dia", 10), ("bon", 0), ("gra", 0))];
                return [];
            },
        };
        var dir = Temporal.Carpeta();
        var tienda = new Tienda(bd, null, new Bitacora(dir), dir);
        var porNumero = await tienda.BuscarObjetoAsync("206200");
        Afirmar.Igual(1, porNumero.Count, "Uno"); Afirmar.Igual(true, porNumero[0].YaSeVende, "Ya se vende"); Afirmar.Igual(10, porNumero[0].Sugerido!.Diamantes, "Precio sugerido");
        var porNombre = await tienda.BuscarObjetoAsync("mam");
        Afirmar.Igual(2, porNombre.Count, "Dos");
        Afirmar.Igual(false, porNombre[1].YaSeVende, "Nunca estuvo"); Afirmar.Nulo(porNombre[1].Sugerido, "Sin sugerencia");
        Afirmar.Igual("Mammoth Egg", porNombre[1].Nombre, "Inglés si no hay español");
        Afirmar.Igual(0, (await tienda.BuscarObjetoAsync("a")).Count, "Una letra no busca");
        Afirmar.Igual(0, (await tienda.BuscarObjetoAsync("")).Count, "Vacío no busca");
    }

    // ── Por el puente ──

    private static Ordenes ArmarOrdenes(BaseFalsa bd, EscritorFalso escritor, string dir)
    {
        var almacen = new AlmacenAjustes(Path.Combine(dir, "ajustes.json"));
        return new Ordenes(almacen, new Bitacora(Path.Combine(dir, "bitacora")), _ => bd, crearEscritor: _ => escritor, rutas: new Rutas(dir), reloj: () => Hoy);
    }

    private static JsonElement Pedir(Ordenes o, string json) =>
        JsonSerializer.SerializeToElement(o.AtenderAsync(Puente.Leer(json)!).GetAwaiter().GetResult());

    [Prueba]
    public static void ElPuenteAceptaLasOrdenesNuevasYRechazaLasQueNoSon()
    {
        foreach (var o in new[] { "tienda.leer", "tienda.buscarObjeto", "tienda.agregar", "tienda.quitar", "tienda.restaurar", "festividades.leer", "festividades.guardar" })
            Afirmar.Igual(o, Puente.Leer($$"""{"orden":"{{o}}"}""")?.Orden, o);
        Afirmar.Nulo(Puente.Leer("""{"orden":"tienda.borrar"}"""), "No hay orden de borrar");
        Afirmar.Nulo(Puente.Leer("""{"orden":"tienda.sql","datos":"DELETE"}"""), "Ni SQL libre");
    }

    [Prueba]
    public static void AgregarPorElPuenteEscribeConLosNumerosQueLlegan()
    {
        var dir = Temporal.Carpeta();
        var escritor = new EscritorFalso();
        var o = ArmarOrdenes(BaseConTienda(), escritor, dir);
        var r = Pedir(o, """{"orden":"tienda.agregar","datos":{"objeto":206200,"categoria":[3,2,1],"diamantes":10,"bonificacion":0,"gratis":0}}""");
        Afirmar.Igual(true, r.GetProperty("ok").GetBoolean(), "Ok");
        Afirmar.Igual(2652, r.GetProperty("guid").GetInt32(), "GUID");
        Afirmar.Igual(1, escritor.Escritas.Count, "Una escritura");
    }

    [Prueba]
    public static void LosDatosMalFormadosNoEscribenNada()
    {
        var dir = Temporal.Carpeta();
        var escritor = new EscritorFalso();
        var o = ArmarOrdenes(BaseConTienda(), escritor, dir);
        foreach (var json in new[]
        {
            """{"orden":"tienda.agregar"}""",
            """{"orden":"tienda.agregar","datos":{"objeto":206200,"categoria":[3,2],"diamantes":10}}""",
            """{"orden":"tienda.agregar","datos":{"objeto":"206200","categoria":[3,2,1],"diamantes":10}}""",
            """{"orden":"tienda.agregar","datos":{"objeto":206200,"categoria":[3,2,1]}}""",
            """{"orden":"tienda.quitar","datos":{"guid":"1"}}""",
            """{"orden":"tienda.quitar"}""",
        })
            Afirmar.Igual(false, Pedir(o, json).GetProperty("ok").GetBoolean(), json);
        Afirmar.Igual(0, escritor.Orden.Count, "No se escribió ni se respaldó nada");
    }

    [Prueba]
    public static void ConLaBaseApagadaLaTiendaLoDiceYNoEscribe()
    {
        var dir = Temporal.Carpeta();
        var bd = new BaseFalsa { Falla = new ErrorBaseDeDatos("Sin base", "x", apagada: true) };
        var o = ArmarOrdenes(bd, new EscritorFalso(), dir);
        var r = Pedir(o, """{"orden":"tienda.leer"}""");
        Afirmar.Igual(false, r.GetProperty("ok").GetBoolean(), "No ok");
        Afirmar.Igual(true, r.GetProperty("apagada").GetBoolean(), "Apagada");
    }
}
