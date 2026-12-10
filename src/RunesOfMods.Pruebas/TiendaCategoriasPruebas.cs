using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Datos;
using RunesOfMods.Nucleo.Juego;

namespace RunesOfMods.Pruebas;

/// <summary>Tienda 0.15: qué esconde el juego, mover artículos de categoría y los nombres propios. Todo con bases falsas y carpetas temporales.</summary>
public static class TiendaCategoriasPruebas
{
    private static readonly DateTime Hoy = new(2026, 12, 6, 12, 0, 0);

    [Prueba]
    public static void LaReglaDelJuegoEsLaDelServidor()
    {
        // Valores reales de ObjectData: 2318 (0x90E) sí lleva la marca de tienda; 2306 (0x902) y 17152 (0x4300), los de «Lotes y legendarios», no.
        Afirmar.Igual(OcultoEnJuego.Visible, OcultoEnJuego.Calcular(2318, 1, 10, 0, 0), "Con marca y precio");
        Afirmar.Igual(OcultoEnJuego.SinMarca, OcultoEnJuego.Calcular(2306, 1, 10, 0, 0), "Sin marca de tienda");
        Afirmar.Igual(OcultoEnJuego.SinMarca, OcultoEnJuego.Calcular(17152, 1, 10, 0, 0), "Arma de lote");
        Afirmar.Igual(OcultoEnJuego.Visible, OcultoEnJuego.Calcular(8, 1, 0, 0, 5), "Solo tienda gratis, con precio gratis");
        Afirmar.Igual(OcultoEnJuego.SinMarca, OcultoEnJuego.Calcular(8, 1, 5, 0, 0), "Solo tienda gratis, sin precio gratis");
        Afirmar.Igual(OcultoEnJuego.GratisSinMarca, OcultoEnJuego.Calcular(4, 1, 0, 0, 5), "Precio gratis sin marca gratis");
        Afirmar.Igual(OcultoEnJuego.SinPrecio, OcultoEnJuego.Calcular(12, 1, 0, 0, 0), "Sin precio");
        Afirmar.Igual(OcultoEnJuego.OtroMundo, OcultoEnJuego.Calcular(12, 0, 5, 0, 0), "Otro mundo");
        Afirmar.Igual(OcultoEnJuego.SinDato, OcultoEnJuego.Calcular(null, 1, 5, 0, 0), "Sin mode");
        ConsultaSegura.Validar(SentenciasTienda.Base, Tienda.SqlCategorias);
        ConsultaSegura.Validar(SentenciasTienda.Base, Tienda.SqlLista(false));
    }

    private static (Tienda Tienda, EscritorFalso Escritor, Bitacora Bitacora) Armar(DateTime? fin = null)
    {
        var dir = Temporal.Carpeta();
        var bd = new BaseFalsa
        {
            Responder = (_, sql) =>
            {
                if (sql == Tienda.SqlCategorias)
                    return [BaseFalsa.F(("t", 3), ("t1", 2), ("t2", 1), ("n", 390), ("nq", 0), ("nj", 390)), BaseFalsa.F(("t", 9), ("t1", 1), ("t2", -1), ("n", 16), ("nq", 0), ("nj", 0))];
                if (sql == Tienda.SqlNombreDeObjeto) return [BaseFalsa.F(("en", "Mammoth Mount"), ("es", "Montura Mamut"))];
                if (sql == Tienda.SqlFila)
                    return [BaseFalsa.F(("guid", 2651), ("objeto", 206200), ("t", 3), ("t1", 2), ("t2", 1), ("dia", 10), ("bon", 0), ("gra", 0), ("fin", fin ?? new DateTime(2031, 1, 1)))];
                return [];
            },
        };
        var escritor = new EscritorFalso();
        var bitacora = new Bitacora(Path.Combine(dir, "bitacora"));
        return (new Tienda(bd, escritor, bitacora, Path.Combine(dir, "bd"), () => Hoy), escritor, bitacora);
    }

    [Prueba]
    public static async Task MoverRespaldaPrimeroYCambiaSoloLasTresColumnas()
    {
        var (tienda, escritor, bitacora) = Armar();
        var r = await tienda.MoverAsync(2651, 9, 1, -1, []);
        Afirmar.Igual(true, r.Ok, "Ok: " + r.Frase);
        Afirmar.Igual("respaldo,escritura", string.Join(",", escritor.Orden), "Primero el respaldo");
        Afirmar.Igual("tienda.mover", escritor.Escritas[0].Sentencia.Nombre, "Sentencia");
        var p = escritor.Escritas[0].Parametros.ToDictionary(x => x.Nombre, x => x.Valor);
        Afirmar.Igual(9, (int)p["@t"], "Grupo"); Afirmar.Igual(1, (int)p["@t1"], "Sub"); Afirmar.Igual(-1, (int)p["@t2"], "Sin tercer nivel");
        Afirmar.Cierto(bitacora.Leer().First(e => e.Accion == "tienda.mover").Detalle!.Contains("antes 3/2/1; ahora 9/1/-1"), "Anota antes y ahora");
        Afirmar.Cierto(!SentenciasTienda.Mover.Sql.Contains("Sell_Cost") && !SentenciasTienda.Mover.Sql.Contains("SET Sell_EndTime"), "No toca precios ni vigencia");
    }

    [Prueba]
    public static async Task MoverNoEscribeADondeNoSePuede()
    {
        var (t1, e1, _) = Armar();
        Afirmar.Igual(false, (await t1.MoverAsync(2651, 3, 2, 1, [])).Ok, "Misma categoría");
        Afirmar.Igual(false, (await t1.MoverAsync(2651, 7, 7, 7, [])).Ok, "Categoría que no existe");
        Afirmar.Igual(false, (await t1.MoverAsync(2651, 3, -1, -1, [])).Ok, "Solo el grupo");
        Afirmar.Igual(false, (await t1.MoverAsync(2651, 0, 1, -1, [])).Ok, "Grupo 0");
        Afirmar.Igual(false, (await t1.MoverAsync(2651, 256, 1, -1, [])).Ok, "Más de un byte");
        Afirmar.Igual(0, e1.Orden.Count, "Ni respaldo ni escritura");
        Afirmar.Igual(true, (await t1.MoverAsync(2651, 7, 7, -1, ["7.7"])).Ok, "Una categoría propia sí sirve de destino");

        var (t2, e2, _) = Armar(new DateTime(2000, 1, 1));
        Afirmar.Igual(false, (await t2.MoverAsync(2651, 9, 1, -1, [])).Ok, "Quitado");
        Afirmar.Igual(0, e2.Orden.Count, "No escribe");
    }

    [Prueba]
    public static void LosNombresPropiosMandanYSeGuardanConCopia()
    {
        var dir = Temporal.Carpeta();
        var archivo = Path.Combine(dir, "datos", "tienda-categorias-propias.json");
        var resp = Path.Combine(dir, "resp");
        var p = new CategoriasPropias(archivo, resp, new Bitacora(Path.Combine(dir, "bit")), () => Hoy);
        Afirmar.Nulo(p.Nombrar("9", "Lotes"), "Guarda");
        Afirmar.Nulo(p.Nombrar("9.3", "Nueva"), "Guarda otra");
        Afirmar.Igual("Lotes", p.Nombre("9"), "Lee");
        Afirmar.Cierto(Directory.GetFiles(resp).Length == 1, "Copia antes del segundo cambio");
        var otra = new CategoriasPropias(archivo, resp, new Bitacora(Path.Combine(dir, "bit")));
        Afirmar.Igual("Nueva", otra.Nombre("9.3"), "Queda en el archivo");
        Afirmar.Nulo(p.Nombrar("9.3", ""), "Vacío quita");
        Afirmar.Nulo(p.Nombre("9.3"), "Ya no está");
        Afirmar.Igual("tienda.err.clave", p.Nombrar("0", "x"), "Sin el 0");
        Afirmar.Igual("tienda.err.clave", p.Nombrar("1.2.3.4", "x"), "Tres niveles nada más");
        Afirmar.Igual("tienda.err.clave", p.Nombrar("300", "x"), "Un byte");
        Afirmar.Igual("tienda.err.clave", p.Nombrar("../x", "x"), "Sin rutas");
        Afirmar.Igual("tienda.err.nombreCat", p.Nombrar("9", new string('a', 61)), "Largo");
        Afirmar.Igual("tienda.err.nombreCat", p.Nombrar("9", "a\nb"), "Sin saltos");

        NombresTienda.Propio = p.Nombre;
        try { Afirmar.Igual("Lotes", NombresTienda.Grupo(9), "NombresTienda usa el propio"); }
        finally { NombresTienda.Propio = null; }
    }
}
