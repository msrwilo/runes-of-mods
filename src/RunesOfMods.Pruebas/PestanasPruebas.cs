using System.Text;
using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Juego;

namespace RunesOfMods.Pruebas;

/// <summary>Iconos de la tienda, addons del juego e idioma del juego. Todo en carpetas temporales: el juego real no se toca.</summary>
public static class PestanasPruebas
{
    private static byte[] DdsSinComprimir(int ancho, int alto, byte b, byte g, byte r, byte a)
    {
        var d = new byte[128 + ancho * alto * 4];
        "DDS "u8.CopyTo(d);
        void W(int i, uint v) { for (int k = 0; k < 4; k++) d[i + k] = (byte)(v >> (8 * k)); }
        W(12, (uint)alto); W(16, (uint)ancho); W(80, 0x41); W(88, 32);
        W(92, 0x00FF0000); W(96, 0x0000FF00); W(100, 0x000000FF); W(104, 0xFF000000);
        for (int i = 0; i < ancho * alto; i++) { d[128 + i * 4] = b; d[129 + i * 4] = g; d[130 + i * 4] = r; d[131 + i * 4] = a; }
        return d;
    }

    [Prueba]
    public static void DdsSinComprimirPasaAPng()
    {
        var px = Dds.Leer(DdsSinComprimir(2, 2, 10, 20, 30, 255), out int w, out int h)!;
        Afirmar.Igual(2, w, "Ancho"); Afirmar.Igual(2, h, "Alto");
        Afirmar.Igual((byte)30, px[0], "R"); Afirmar.Igual((byte)20, px[1], "G"); Afirmar.Igual((byte)10, px[2], "B");
        var png = Dds.APng(DdsSinComprimir(2, 2, 10, 20, 30, 255))!;
        Afirmar.Cierto(png[1] == 'P' && png[2] == 'N' && png[3] == 'G', "Firma de PNG");
    }

    [Prueba]
    public static void DdsRaroNoSeLee() => Afirmar.Nulo(Dds.APng(new byte[200]), "Sin firma DDS");

    [Prueba]
    public static void IconosSoloLeenDentroDeInterface()
    {
        Afirmar.Nulo(IconosJuego.NombreSeguro("../x"), "Sube carpeta");
        Afirmar.Nulo(IconosJuego.NombreSeguro("Data/x"), "Otra carpeta");
        Afirmar.Nulo(IconosJuego.NombreSeguro("interface/../x"), "Con ..");
        Afirmar.Igual("interface/icons/a_1", IconosJuego.NombreSeguro(@"interface\icons\a_1.dds"), "Normaliza");
        var juego = Temporal.Carpeta();
        var carpeta = Path.Combine(juego, "Resource", "interface", "icons");
        Directory.CreateDirectory(carpeta);
        File.WriteAllBytes(Path.Combine(carpeta, "a_1.dds"), DdsSinComprimir(4, 4, 1, 2, 3, 255));
        var iconos = new IconosJuego(() => juego, Path.Combine(Temporal.Carpeta(), "cache"));
        Afirmar.Cierto(iconos.DataUrl("interface/icons/a_1")!.StartsWith("data:image/png;base64,"), "Icono listo");
        Afirmar.Nulo(iconos.DataUrl("interface/icons/no_existe"), "Sin archivo");
    }

    private static (AddonsDelJuego Addons, string Juego, string Respaldos) ArmarAddons()
    {
        var juego = Temporal.Carpeta();
        var dir = Path.Combine(juego, "Resource", "interface", "addons", "Uno");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Uno.toc"), "## Title: Uno\n## Notes: Prueba\nUno.lua\n");
        var resp = Path.Combine(Temporal.Carpeta(), "resp");
        return (new AddonsDelJuego(() => juego, resp, new Bitacora(Path.Combine(Temporal.Carpeta(), "bit")), [], () => new DateTime(2026, 12, 6, 10, 0, 0)), juego, resp);
    }

    [Prueba]
    public static void AddonSeApagaYSeEnciendeSinBorrarNada()
    {
        var (a, juego, resp) = ArmarAddons();
        var toc = Path.Combine(juego, "Resource", "interface", "addons", "Uno", "Uno.toc");
        Afirmar.Igual("encendido", a.Listar().Single().Estado, "Empieza encendido");
        Afirmar.Cierto(a.Cambiar("Uno", false).Ok, "Apaga");
        Afirmar.Cierto(!File.Exists(toc) && File.Exists(toc + ".apagado"), "Solo cambió el nombre");
        Afirmar.Igual("apagado", a.Listar().Single().Estado, "Apagado");
        Afirmar.Cierto(Directory.EnumerateFiles(resp, "*", SearchOption.AllDirectories).Any(), "Hay copia previa");
        Afirmar.Cierto(a.Cambiar("Uno", true).Ok && File.Exists(toc), "Enciende");
    }

    [Prueba]
    public static void AddonSeAgregaYSeQuitaALaPapeleraSinBorrar()
    {
        var (a, juego, resp) = ArmarAddons();
        var origen = Path.Combine(Temporal.Carpeta(), "Dos");
        Directory.CreateDirectory(Path.Combine(origen, "sub"));
        File.WriteAllText(Path.Combine(origen, "Dos.toc"), "## Title: Dos\nDos.lua\n");
        File.WriteAllText(Path.Combine(origen, "sub", "x.lua"), "x");
        Afirmar.Cierto(a.Agregar(origen).Ok, "Agrega");
        Afirmar.Cierto(File.Exists(Path.Combine(juego, "Resource", "interface", "addons", "Dos", "sub", "x.lua")), "Copia todo");
        Afirmar.Cierto(!a.Agregar(origen).Ok, "No pisa uno que ya está");
        var sinToc = Path.Combine(Temporal.Carpeta(), "Tres");
        Directory.CreateDirectory(sinToc);
        Afirmar.Cierto(!a.Agregar(sinToc).Ok, "Sin .toc no es addon");
        Afirmar.Cierto(a.Quitar("Dos").Ok, "Quita");
        Afirmar.Cierto(!Directory.Exists(Path.Combine(juego, "Resource", "interface", "addons", "Dos")), "Ya no está en el juego");
        Afirmar.Cierto(Directory.EnumerateFiles(resp, "Dos.toc", SearchOption.AllDirectories).Count() == 1, "Quedó en la papelera");
        Afirmar.Cierto(!a.Quitar(@"..\Uno").Ok, "Sin rutas");
    }

    [Prueba]
    public static void AddonRechazaNombresConRuta()
    {
        var (a, _, _) = ArmarAddons();
        Afirmar.Cierto(!a.Cambiar(@"..\Otro", false).Ok, "Con ruta");
        Afirmar.Cierto(!a.Cambiar("NoHay", false).Ok, "No existe");
    }

    [Prueba]
    public static void IdiomaDelJuegoCambiaClienteYServidorSoloEnSusRenglones()
    {
        var juego = Temporal.Carpeta();
        var res = Path.Combine(juego, "Resource");
        Directory.CreateDirectory(Path.Combine(res, "Data"));
        foreach (var c in new[] { "ENEU", "ES" }) { File.WriteAllText(Path.Combine(res, "Data", $"String_{c}.DB"), "x"); File.WriteAllText(Path.Combine(res, "Data", $"String_{c}.lua"), "x"); }
        File.WriteAllText(Path.Combine(res, "RuneDev.ini"), "[Video]\nWidth=1\n[Locale]\nLanguage=eneu\n[Otro]\nLanguage=zz\n", Encoding.Latin1);
        Directory.CreateDirectory(Path.Combine(juego, "Server"));
        var global = Path.Combine(juego, "Server", "Global.ini");
        File.WriteAllText(global, "[BOOT]\r\nX = 1\r\nLanguageType\t\t= \"eneu\"\r\nDatalanguage = \"eneu\"\r\nStringlanguage = \"eneu\"\r\nY = \"eneu\"\r\n", Encoding.Latin1);
        var resp = Path.Combine(Temporal.Carpeta(), "ini");
        var idioma = new IdiomaDelJuego(() => juego, resp, new Bitacora(Path.Combine(Temporal.Carpeta(), "bit")), () => new DateTime(2026, 12, 6, 10, 0, 0));
        Afirmar.Igual("eneu", idioma.Actual(), "Actual");
        Afirmar.Igual(2, idioma.Disponibles().Count, "Con sus dos archivos");
        Afirmar.Cierto(!idioma.Guardar("xx").Ok, "No disponible");
        Afirmar.Cierto(idioma.Guardar("es").Ok, "Guarda");
        Afirmar.Igual("[Video]\nWidth=1\n[Locale]\nLanguage=es\n[Otro]\nLanguage=zz\n", File.ReadAllText(idioma.ArchivoIni).Replace("\r\n", "\n"), "Solo ese renglón");
        Afirmar.Igual("eneu", idioma.ActualServidor(), "El servidor no cambia con el cliente");
        Afirmar.Cierto(idioma.GuardarServidor("es").Ok, "Guarda el servidor");
        Afirmar.Igual("es", idioma.ActualServidor(), "Servidor en es");
        Afirmar.Igual("[BOOT]\r\nX = 1\r\nLanguageType\t\t= \"es\"\r\nDatalanguage = \"es\"\r\nStringlanguage = \"es\"\r\nY = \"eneu\"\r\n", File.ReadAllText(global, Encoding.Latin1), "El servidor cambia sus tres renglones y nada más");
        Afirmar.Igual(2, Directory.GetFiles(resp).Length, "Copias previas (RuneDev.ini y Global.ini)");
        Afirmar.Igual("es", IdiomaDelJuego.IdiomaApp("saes"), "Español");
        Afirmar.Igual("en", IdiomaDelJuego.IdiomaApp("enus"), "Inglés");
        Afirmar.Igual("zh", IdiomaDelJuego.IdiomaApp("cn"), "Chino");
        Afirmar.Igual("en", IdiomaDelJuego.IdiomaApp("de"), "Lo demás, inglés");
    }
}
