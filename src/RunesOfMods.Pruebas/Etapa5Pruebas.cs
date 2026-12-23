using System.IO.Compression;
using System.Text;
using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Datos;
using RunesOfMods.Nucleo.Juego;

namespace RunesOfMods.Pruebas;

/// <summary>Comentarios del foro (23 dic 2026): la fiesta va a todos los idiomas y la tienda vacía se puede llenar.</summary>
public static class Etapa5Pruebas
{
    /// <summary>Un .fdb mínimo con archivos guardados con zlib (formato 3), como los del juego.</summary>
    private static void Paquete(string ruta, params (string Nombre, string Texto)[] archivos)
    {
        using var f = File.Create(ruta);
        using var w = new BinaryWriter(f);
        int texto = archivos.Sum(a => a.Nombre.Length + 1), indice = 8 + 16 * archivos.Length + 4 * archivos.Length + 4 + texto;
        var cuerpos = archivos.Select(a =>
        {
            var real = Encoding.Latin1.GetBytes(a.Texto);
            using var m = new MemoryStream();
            using (var z = new ZLibStream(m, CompressionLevel.Optimal, leaveOpen: true)) z.Write(real);
            var guardado = m.ToArray();
            using var c = new MemoryStream(); using var cw = new BinaryWriter(c);
            cw.Write(0); cw.Write(1u); cw.Write(3u); cw.Write(real.Length); cw.Write(guardado.Length); cw.Write(0UL);
            cw.Write(a.Nombre.Length + 1); cw.Write(Encoding.Latin1.GetBytes(a.Nombre + "\0")); cw.Write(guardado);
            return c.ToArray();
        }).ToList();
        w.Write(0x46444201u); w.Write(archivos.Length);
        uint pos = (uint)indice;
        foreach (var c in cuerpos) { w.Write(1u); w.Write(0UL); w.Write(pos); pos += (uint)c.Length; }
        foreach (var a in archivos) w.Write(a.Nombre.Length);
        w.Write(texto);
        foreach (var a in archivos) w.Write(Encoding.Latin1.GetBytes(a.Nombre + "\0"));
        foreach (var c in cuerpos) w.Write(c);
    }

    private const string Apagado = "; E:Snowflake\r\n2\r\n", Encendido = "; E:Snowflake\r\n;2\r\n";

    [Prueba]
    public static void LaFiestaSeEnciendeEnTodosLosIdiomasAunqueNoEstenSueltos()
    {
        var dir = Temporal.Carpeta();
        var data = Path.Combine(dir, "Data"); Directory.CreateDirectory(data);
        var es = Path.Combine(data, "disabletag_es.ini");
        File.WriteAllText(es, Encendido, Encoding.Latin1);
        var fdb = Path.Combine(dir, "data.fdb");
        Paquete(fdb, (@"data\disabletag_es.ini", Apagado), (@"data\otro.txt", "nada"), (@"data\DisableTag_eneu.ini", Apagado), (@"data\disabletag_ru.ini", Apagado));
        Afirmar.Igual(Apagado, Encoding.Latin1.GetString(Fdb.Extraer(fdb, @"DATA\disabletag_ENEU.ini")!), "Se lee del paquete");
        Afirmar.Nulo(Fdb.Extraer(fdb, @"data\no-esta.ini"));

        var f = new Festividades(() => es, Path.Combine(dir, "prefs.json"), Path.Combine(dir, "copias"), new Bitacora(Path.Combine(dir, "b")), () => false, () => fdb);
        var hoy = new DateTime(2026, 12, 25);
        var r = f.Elegir(2, ModoFestividad.Encendida, hoy);
        Afirmar.Igual(true, r.Ok && r.Cambio, r.Frase);
        foreach (var l in new[] { "es", "eneu", "ru" })
            Afirmar.Igual(Encendido, File.ReadAllText(Path.Combine(data, $"disabletag_{l}.ini"), Encoding.Latin1), l);
        Afirmar.Cierto(f.Leer(hoy).Festividades.First(x => x.Etiqueta == 2).Coincide, "Todos dicen lo mismo");

        File.WriteAllText(Path.Combine(data, "disabletag_ru.ini"), Apagado, Encoding.Latin1);
        Afirmar.Cierto(!f.Leer(hoy).Festividades.First(x => x.Etiqueta == 2).Coincide, "Un idioma distinto se nota");
    }

    [Prueba]
    public static void SinArchivoSueltoSeUsaElDelPaquete()
    {
        var dir = Temporal.Carpeta();
        var es = Path.Combine(dir, "Data", "disabletag_es.ini");
        var fdb = Path.Combine(dir, "data.fdb");
        Paquete(fdb, (@"data\disabletag_es.ini", Apagado));
        var f = new Festividades(() => es, Path.Combine(dir, "prefs.json"), Path.Combine(dir, "copias"), new Bitacora(Path.Combine(dir, "b")), () => false, () => fdb);
        Afirmar.Cierto(f.Leer(DateTime.Now).HayArchivo, "Lo encuentra en el paquete");
        Afirmar.Igual(true, f.Elegir(2, ModoFestividad.Encendida, DateTime.Now).Cambio, "Lo crea suelto");
        Afirmar.Igual(Encendido, File.ReadAllText(es, Encoding.Latin1));
    }

    [Prueba]
    public static async Task LaTiendaVaciaSeLlenaConRespaldoYLaQueYaTieneNoSeToca()
    {
        var lista = TiendaInicial.Leer(Path.Combine(TextosPruebas.CarpetaReal(), "..", "datos", "tienda-inicial.csv"));
        Afirmar.Cierto(lista.Count > 2000, $"La lista trae los artículos ({lista.Count})");
        Afirmar.Cierto(lista.All(a => a.Objeto > 0 && a.Cantidad > 0 && a.Tipo is >= 1 and <= 10 && a.Diamantes + a.Bonificacion + a.Gratis > 0), "Renglones completos y con precio");
        System.Xml.Linq.XDocument.Parse(TiendaInicial.Xml(lista));

        var dir = Temporal.Carpeta();
        var escritor = new EscritorFalso { Responder = _ => [BaseFalsa.F(("GUID", 1)), BaseFalsa.F(("GUID", 2))] };
        var tienda = new Tienda(new BaseFalsa(), escritor, new Bitacora(dir), Path.Combine(dir, "bd"), () => new DateTime(2026, 12, 23));
        Afirmar.Igual(true, (await tienda.LlenarAsync(lista)).Ok, "Llena");
        Afirmar.Igual("respaldo,escritura", string.Join(",", escritor.Orden), "Primero la copia");
        escritor.Responder = _ => [];
        Afirmar.Igual(false, (await tienda.LlenarAsync(lista)).Ok, "Con artículos no hace nada");
    }
}
