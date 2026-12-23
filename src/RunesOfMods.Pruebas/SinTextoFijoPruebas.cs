using System.Text.RegularExpressions;
using RunesOfMods.Nucleo;

namespace RunesOfMods.Pruebas;

/// <summary>Lo que se ve va por idioma (interfaz\idiomas); el detalle técnico, en inglés. Nada de español fijo en el código.</summary>
public static partial class SinTextoFijoPruebas
{
    /// <summary>Nombres de idiomas y claves que sí llevan acentos a propósito.</summary>
    private static readonly string[] Permitidos = ["IdiomaDelJuego.cs", "Textos.cs"];

    [GeneratedRegex("\"(?:[^\"\\\\\r\n]|\\\\.)*\"")]
    private static partial Regex Literal();

    [Prueba]
    public static void NoHayEspanolFijoEnElCodigo()
    {
        var src = Path.Combine(Rutas.Buscar(AppContext.BaseDirectory).Raiz, "src");
        var malos = new List<string>();
        foreach (var archivo in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(src, archivo);
            if (rel.Contains(@"\bin\") || rel.Contains(@"\obj\") || rel.StartsWith("RunesOfMods.Pruebas") || Permitidos.Contains(Path.GetFileName(archivo))) continue;
            int n = 0;
            foreach (var linea in File.ReadLines(archivo))
            {
                n++;
                if (linea.TrimStart().StartsWith("//")) continue;
                if (Literal().Matches(linea).Any(m => m.Value != "\"Español\"" && m.Value.IndexOfAny("áéíóúñ¿¡ÁÉÍÓÚÑ".ToCharArray()) >= 0))
                    malos.Add($"{rel}:{n}");
            }
        }
        Afirmar.Cierto(malos.Count == 0, "Texto en español fijo en: " + string.Join(", ", malos));
    }
}
