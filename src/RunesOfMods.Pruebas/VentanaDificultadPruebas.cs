using System.Text;
using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Juego;

namespace RunesOfMods.Pruebas;

/// <summary>Ventana de dificultad de las instancias: el script que se pone en Resource\luascript. Todo en carpetas temporales.</summary>
public static class VentanaDificultadPruebas
{
    private static (VentanaDificultad V, string Juego, string Respaldos) Armar(params int[] zonas)
    {
        var juego = Temporal.Carpeta();
        Directory.CreateDirectory(Path.Combine(juego, "Resource", "luascript"));
        Directory.CreateDirectory(Path.Combine(juego, "Server"));
        foreach (var z in zonas) File.WriteAllText(Path.Combine(juego, "Server", $"Zone_{z}.ini"), "[BOOT]\n");
        File.WriteAllText(Path.Combine(juego, "Server", "ZoneBase.ini"), "[BOOT]\n");
        var resp = Path.Combine(Temporal.Carpeta(), "lua");
        int s = 0;
        return (new VentanaDificultad(() => juego, resp, new Bitacora(Path.Combine(Temporal.Carpeta(), "bit")), () => new DateTime(2026, 12, 6, 10, 0, s++)), juego, resp);
    }

    [Prueba]
    public static void LeeSoloLasZonasQueTienenSuIni()
    {
        var (_, juego, _) = Armar(181, 182, 2, 1001);
        File.WriteAllText(Path.Combine(juego, "Server", "Zone_abc.ini"), "");
        Afirmar.Igual("2,181,182,1001", string.Join(",", VentanaDificultad.ZonasDelServidor(Path.Combine(juego, "Server"))), "Zonas");
        Afirmar.Igual(0, VentanaDificultad.ZonasDelServidor(Path.Combine(juego, "NoHay")).Count, "Sin carpeta");
    }

    [Prueba]
    public static void ElScriptReemplazaLasDosFuncionesYLlevaLasZonas()
    {
        var lua = VentanaDificultad.Generar([183, 181, 182]);
        Afirmar.Cierto(lua.Contains("function All_ZONE_BOSS_IN123(AA, BB, CC, XX, YY, ZZ, Dir)"), "IN123 con los mismos argumentos");
        Afirmar.Cierto(lua.Contains("function All_ZONE_BOSS_IN12(AA, BB, XX, YY, ZZ, Dir)"), "IN12 con los mismos argumentos");
        Afirmar.Cierto(lua.Contains("RoM_Dif_Elegir(CC, BB, AA,"), "Fácil = CC, normal = BB, difícil = AA");
        Afirmar.Cierto(lua.Contains("RoM_Dif_Elegir(BB, AA, nil,"), "Dos modos: fácil = BB, normal = AA");
        Afirmar.Cierto(lua.Contains("[181]=true, [182]=true, [183]=true"), "Zonas en orden");
        Afirmar.Cierto(lua.Contains("EM_LuaDialogType_Select") && lua.Contains("[INSTANCE_LEVEL_EASY]"), "Lista del juego con sus textos");
        Afirmar.Cierto(!lua.Contains("@ZONAS@"), "Sin marcas sin llenar");
        Afirmar.Cierto(lua.All(c => c < 128), "Solo ASCII");
        Afirmar.Igual(CuentaPalabra(lua, "function") , CuentaPalabra(lua, "\nend"), "Cada function tiene su end");
    }

    private static int CuentaPalabra(string s, string p) { int n = 0, i = 0; while ((i = s.IndexOf(p, i, StringComparison.Ordinal)) >= 0) { n++; i += p.Length; } return n; }

    [Prueba]
    public static void SePoneSeActualizaYSeQuitaSinBorrar()
    {
        var (v, juego, resp) = Armar(181, 182, 183);
        var archivo = Path.Combine(juego, "Resource", "luascript", VentanaDificultad.NombreArchivo);
        var r = v.Aplicar(true);
        Afirmar.Cierto(r.Ok && r.Cambio && File.Exists(archivo), "Se pone: " + r.Frase);
        Afirmar.Igual(VentanaDificultad.Generar([181, 182, 183]), File.ReadAllText(archivo, Encoding.ASCII), "Contenido");
        Afirmar.Cierto(v.Aplicar(true) is { Ok: true, Cambio: false }, "Igual: no se reescribe");
        Afirmar.Igual(0, Directory.Exists(resp) ? Directory.GetFiles(resp).Length : 0, "Sin copias si no cambió");

        File.WriteAllText(Path.Combine(juego, "Server", "Zone_184.ini"), "[BOOT]\n");
        Afirmar.Cierto(v.Aplicar(true) is { Ok: true, Cambio: true }, "Zona nueva: se reescribe");
        Afirmar.Cierto(File.ReadAllText(archivo).Contains("[184]=true"), "Ya la trae");
        Afirmar.Igual(1, Directory.GetFiles(resp, "*-anterior-*").Length, "Copia de la versión anterior");

        Afirmar.Cierto(v.Aplicar(false) is { Ok: true, Cambio: true }, "Se quita");
        Afirmar.Cierto(!File.Exists(archivo), "Ya no está en luascript");
        Afirmar.Igual(1, Directory.GetFiles(resp, "*-apagado-*").Length, "Quedó en los respaldos");
        Afirmar.Cierto(Directory.GetFiles(resp).All(f => f.EndsWith(".lua.txt")), "Los respaldos no terminan en .lua");
        Afirmar.Cierto(v.Aplicar(false) is { Ok: true, Cambio: false }, "Apagar dos veces no hace nada");
    }

    [Prueba]
    public static void SinCarpetasNoEscribe()
    {
        var juego = Temporal.Carpeta();
        var v = new VentanaDificultad(() => juego, Path.Combine(Temporal.Carpeta(), "lua"), new Bitacora(Path.Combine(Temporal.Carpeta(), "bit")));
        Afirmar.Cierto(!v.Aplicar(true).Ok, "Sin Resource\\luascript");
        Directory.CreateDirectory(Path.Combine(juego, "Resource", "luascript"));
        Afirmar.Cierto(!v.Aplicar(true).Ok, "Sin Zone_N.ini");
        Afirmar.Cierto(!v.Instalada, "No quedó nada");
    }
}
