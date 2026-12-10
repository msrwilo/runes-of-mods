using System.Text.RegularExpressions;
using RunesOfMods.Nucleo;

namespace RunesOfMods.Pruebas;

public static class PuentePruebas
{
    [Prueba]
    public static void AceptaUnaOrdenPermitida() =>
        Afirmar.Igual("hola", Puente.Leer("""{"orden":"hola"}""")?.Orden, "Orden");

    [Prueba]
    public static void AceptaLasOrdenesDeVentana()
    {
        foreach (var o in new[] { "ventana.arrastrar", "ventana.redimensionar", "ventana.minimizar", "ventana.maximizar", "ventana.cerrar" })
            Afirmar.Igual(o, Puente.Leer($$"""{"orden":"{{o}}"}""")?.Orden, o);
    }

    /// <summary>
    /// Toda orden que la interfaz manda con pedir() o enviar() debe estar en la lista cerrada; si no, la ventana
    /// la descarta sin contestar y la pantalla se queda esperando (0.7.0: «Revisando las zonas…» sin fin).
    /// </summary>
    [Prueba]
    public static void LaInterfazSoloUsaOrdenesPermitidas()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "interfaz", "js"))) dir = dir.Parent;
        if (dir is null) throw new FalloDePrueba("No encontré src\\interfaz\\js");
        var usadas = new SortedSet<string>();
        foreach (var archivo in Directory.GetFiles(Path.Combine(dir.FullName, "src", "interfaz", "js"), "*.js", SearchOption.AllDirectories))
        {
            if (Path.GetFileName(archivo) == "simulado.js") continue;
            foreach (Match m in Regex.Matches(File.ReadAllText(archivo), @"\b(?:pedir|enviar)\(\s*""([a-zA-Z.]+)"""))
                usadas.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(File.ReadAllText(archivo), @"enviar\(`ventana\.\$\{"))
                usadas.Add("ventana.*");
        }
        usadas.Remove("ventana.*");
        Afirmar.Cierto(usadas.Count > 10, $"Se encontraron pocas órdenes ({usadas.Count}): revisar la búsqueda");
        var faltan = usadas.Where(o => !Puente.OrdenesPermitidas.Contains(o)).ToList();
        Afirmar.Cierto(faltan.Count == 0, "Órdenes que usa la interfaz y el puente no acepta: " + string.Join(", ", faltan));
    }

    [Prueba]
    public static void RechazaLoDemas()
    {
        string[] malos =
        [
            """{"orden":"borrarTodo"}""",
            """{"orden":5}""",
            """["hola"]""",
            "no es json",
            "{}",
            """{"orden":"ventana.borrar"}""",
            """{"orden":"HOLA"}""",
            """{"orden":"base.borrar"}""",
        ];
        foreach (var json in malos) Afirmar.Nulo(Puente.Leer(json), json);
    }
}
