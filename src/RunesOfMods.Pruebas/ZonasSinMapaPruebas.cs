using System.Text;
using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Datos;
using RunesOfMods.Nucleo.Juego;

namespace RunesOfMods.Pruebas;

/// <summary>Zonas sin mapa y el índice de los .fdb (6 dic 2026). Sin base ni juego reales.</summary>
public static class ZonasSinMapaPruebas
{
    [Prueba]
    public static async Task SeparaLasQueTienenNpcDeLasVacias()
    {
        var bd = new BaseFalsa { Responder = (_, _) => [BaseFalsa.F(("zona", 35), ("npcs", 732)), BaseFalsa.F(("zona", 40), ("npcs", 0)), BaseFalsa.F(("zona", 41), ("npcs", 0))] };
        var (con, vacias) = await ZonasSinMapa.LeerAsync(bd);
        Afirmar.Igual(1, con.Count, "Una con NPC");
        Afirmar.Igual(35, con[0].Numero, "La 35");
        Afirmar.Igual(2, vacias, "Dos vacías");
        ConsultaSegura.Validar("ObjectData", ZonasSinMapa.Sql);
        Afirmar.Cierto(bd.Pedidas.Single().Base == "ObjectData", "Solo lee ObjectData (y NPCData de ROM_GlobalDB dentro de la consulta)");
    }

    private static byte[] FdbFalso(params string[] nombres)
    {
        using var m = new MemoryStream();
        using var w = new BinaryWriter(m);
        w.Write(0x12345678u); w.Write(nombres.Length);
        foreach (var _ in nombres) { w.Write(0u); w.Write(0UL); w.Write(0u); }
        foreach (var n in nombres) w.Write(n.Length);
        var texto = string.Concat(nombres.Select(n => n + "\0"));
        w.Write(texto.Length);
        w.Write(Encoding.Latin1.GetBytes(texto));
        return m.ToArray();
    }

    [Prueba]
    public static void ElIndiceDelFdbSeLeeSinAbrirNada()
    {
        var ruta = Path.Combine(Temporal.Carpeta(), "data.fdb");
        File.WriteAllBytes(ruta, FdbFalso(@"data\string_es.db", @"data\string_es.lua", @"data\otro.db"));
        var n = Fdb.Nombres(ruta);
        Afirmar.Igual(3, n.Count, "Tres nombres");
        Afirmar.Igual(@"data\string_es.lua", n[1], "Segundo nombre");
        File.WriteAllBytes(ruta, [1, 2, 3]);
        Afirmar.Igual(0, Fdb.Nombres(ruta).Count, "Dañado: lista vacía");
    }

    [Prueba]
    public static void LosIdiomasSalenDelFdbSiDataNoEstaSuelta()
    {
        var juego = Temporal.Carpeta();
        Directory.CreateDirectory(Path.Combine(juego, "Resource", "fdb"));
        File.WriteAllBytes(Path.Combine(juego, "Resource", "fdb", "data.fdb"),
            FdbFalso(@"data\string_eneu.db", @"data\string_eneu.lua", @"data\string_saes.db", @"data\string_saes.lua", @"data\string_de.db", @"data\string_tw.db", @"data\string_tw.lua"));
        File.WriteAllText(Path.Combine(juego, "Resource", "RuneDev.ini"), "[Locale]\nLanguage=eneu\n", Encoding.Latin1);
        var idioma = new IdiomaDelJuego(() => juego, Temporal.Carpeta(), new Bitacora(Path.Combine(Temporal.Carpeta(), "bit")));
        var codigos = idioma.Disponibles().Select(i => i.Codigo).OrderBy(c => c).ToArray();
        Afirmar.Igual("eneu,saes", string.Join(",", codigos), "Solo los que traen .db y .lua (y sin tw)");
    }
}
