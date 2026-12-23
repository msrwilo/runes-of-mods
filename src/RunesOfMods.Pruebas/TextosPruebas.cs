using System.Text.Json;
using RunesOfMods.Nucleo;

namespace RunesOfMods.Pruebas;

/// <summary>
/// Paso 9, tanda B: los textos por idioma (interfaz/idiomas/*.json). Las primeras pruebas revisan los
/// archivos de verdad, para que una traducción con una clave de más o un {nombre} perdido se note al compilar.
/// </summary>
public static class TextosPruebas
{
    /// <summary>src\interfaz\idiomas, buscando hacia arriba desde las pruebas (como Rutas).</summary>
    public static string CarpetaReal() =>
        Path.Combine(Rutas.Buscar(AppContext.BaseDirectory).Raiz, "src", "interfaz", "idiomas");

    /// <summary>Idiomas que deben estar completos (los mantiene el proyecto). Los demás pueden ir a medias.</summary>
    private static readonly string[] Completos = ["es", "en", "ru", "zh"];

    private static string CarpetaConIdiomas(params (string Codigo, string Json)[] archivos)
    {
        var carpeta = Temporal.Carpeta();
        foreach (var (codigo, json) in archivos) File.WriteAllText(Path.Combine(carpeta, codigo + ".json"), json);
        return carpeta;
    }

    [Prueba]
    public static void LaPrimeraVezAbreEnElIdiomaDeWindowsOEnIngles()
    {
        Afirmar.Igual("ru", Textos.DeWindows(CarpetaReal(), "ru"));
        Afirmar.Igual("es", Textos.DeWindows(CarpetaReal(), "es"));
        Afirmar.Igual("en", Textos.DeWindows(CarpetaReal(), "de"), "Sin archivo para ese idioma");
    }

    [Prueba]
    public static void LosArchivosDeIdiomaSonValidos()
    {
        var textos = new Textos(CarpetaReal());
        var disponibles = textos.Disponibles();
        Afirmar.Igual("es", disponibles[0].Codigo, "El español va primero");
        foreach (var c in Completos)
            Afirmar.Cierto(disponibles.Any(i => i.Codigo == c), $"Falta el archivo {c}.json");
        foreach (var archivo in Directory.EnumerateFiles(CarpetaReal(), "*.json"))
        {
            var codigo = Path.GetFileNameWithoutExtension(archivo);
            Afirmar.Cierto(Textos.CodigoValido(codigo), $"{codigo}.json: el nombre debe ser un código como es, en, ru o zh");
            Afirmar.Cierto(textos.Leer(codigo) is not null, $"{codigo}.json no es un objeto de textos válido");
        }
    }

    [Prueba]
    public static void LasTraduccionesTienenLasMismasClavesYVariables()
    {
        var textos = new Textos(CarpetaReal());
        var es = textos.Leer("es")!;
        foreach (var archivo in Directory.EnumerateFiles(CarpetaReal(), "*.json"))
        {
            var codigo = Path.GetFileNameWithoutExtension(archivo);
            if (codigo == "es") continue;
            var otro = textos.Leer(codigo)!;
            foreach (var (clave, texto) in otro)
            {
                Afirmar.Cierto(es.ContainsKey(clave), $"{codigo}.json trae la clave «{clave}», que no existe en es.json");
                var esperadas = Textos.Variables(es[clave]);
                var llegaron = Textos.Variables(texto);
                Afirmar.Cierto(esperadas.SetEquals(llegaron),
                    $"{codigo}.json, «{clave}»: debe usar {{{string.Join("}, {", esperadas)}}} igual que es.json");
            }
            if (Completos.Contains(codigo))
                foreach (var clave in es.Keys)
                    Afirmar.Cierto(otro.ContainsKey(clave), $"A {codigo}.json le falta la clave «{clave}»");
        }
    }

    [Prueba]
    public static void UneListasConLaYDeCadaIdioma()
    {
        var real = CarpetaReal();
        var es = new Textos(real, "es");
        var en = new Textos(real, "en");
        var zh = new Textos(real, "zh");
        Afirmar.Igual("", es.Unir([]), "Vacía");
        Afirmar.Igual("A", es.Unir(["A"]), "Una");
        Afirmar.Igual("A y B", es.Unir(["A", "B"]), "Dos en español");
        Afirmar.Igual("A, B y C", es.Unir(["A", "B", "C"]), "Tres en español");
        Afirmar.Igual("A, B and C", en.Unir(["A", "B", "C"]), "Tres en inglés");
        Afirmar.Cierto(zh.Unir(["A", "B", "C"]).StartsWith("A"), "Tres en chino");
    }

    [Prueba]
    public static void LosNombresDeClaseYRazaSalenDelIdioma()
    {
        var anterior = Textos.Actual;
        try
        {
            Textos.Actual = new Textos(CarpetaReal(), "es");
            Afirmar.Igual("Pícaro", RunesOfMods.Nucleo.Juego.Nombres.Clase(3), "Clase en español");
            Afirmar.Igual("Clase 99", RunesOfMods.Nucleo.Juego.Nombres.Clase(99), "Clase desconocida");
            Textos.Actual = new Textos(CarpetaReal(), "en");
            Afirmar.Igual("Rogue", RunesOfMods.Nucleo.Juego.Nombres.Clase(3), "Clase en inglés");
            Afirmar.Igual("Race 9", RunesOfMods.Nucleo.Juego.Nombres.Raza(9), "Raza desconocida en inglés");
        }
        finally { Textos.Actual = anterior; }
    }

    [Prueba]
    public static void UsaElEspanolCuandoFaltaUnaClave()
    {
        var carpeta = CarpetaConIdiomas(
            ("es", """{"idioma.nombre":"Español","a":"Hola {nombre}","b":"Solo en español"}"""),
            ("ru", """{"idioma.nombre":"Русский","a":"Привет {nombre}"}"""));
        var t = new Textos(carpeta, "ru");
        Afirmar.Igual("ru", t.Idioma, "Idioma");
        Afirmar.Igual("Привет Ana", t.T("a", ("nombre", "Ana")), "Traducida");
        Afirmar.Igual("Solo en español", t.T("b"), "Respaldo en español");
        Afirmar.Igual("no.existe", t.T("no.existe"), "Clave desconocida");
    }

    [Prueba]
    public static void UnIdiomaSinArchivoSeQuedaEnEspanol()
    {
        var carpeta = CarpetaConIdiomas(("es", """{"a":"Hola"}"""), ("zh", "esto no es json"));
        var t = new Textos(carpeta, "fr");
        Afirmar.Igual("es", t.Idioma, "Sin archivo");
        t.Poner("zh");
        Afirmar.Igual("es", t.Idioma, "Archivo dañado");
        t.Poner("../es");
        Afirmar.Igual("es", t.Idioma, "Código con ruta");
        Afirmar.Igual("Hola", t.T("a"), "Texto");
    }

    [Prueba]
    public static void LaListaSaleDeLaCarpetaConSuNombrePropio()
    {
        var carpeta = CarpetaConIdiomas(
            ("es", """{"idioma.nombre":"Español"}"""),
            ("zh", """{"idioma.nombre":"中文"}"""),
            ("ru", """{"idioma.nombre":"Русский"}"""),
            ("notas", """{"x":"y"}"""));
        var lista = new Textos(carpeta).Disponibles();
        Afirmar.Igual("es", lista[0].Codigo, "Español primero");
        Afirmar.Igual(3, lista.Count, "«notas» no es un código de idioma");
        Afirmar.Cierto(lista.Any(i => i.Codigo == "zh" && i.Nombre == "中文"), "Nombre en su propio idioma");
    }

    [Prueba]
    public static void AvisaAlCambiarDeIdioma()
    {
        var carpeta = CarpetaConIdiomas(("es", """{"a":"Hola"}"""), ("en", """{"a":"Hello"}"""));
        var t = new Textos(carpeta);
        int avisos = 0;
        t.AlCambiar += () => avisos++;
        t.Poner("en");
        t.Poner("en");
        Afirmar.Igual(1, avisos, "Un solo aviso");
        Afirmar.Igual("Hello", t.T("a"), "Texto en inglés");
    }

    [Prueba]
    public static void AppEstadoMandaLosIdiomasYGuardarLosCambia()
    {
        var carpeta = Temporal.Carpeta();
        var almacen = new AlmacenAjustes(Path.Combine(carpeta, "ajustes.json"));
        almacen.Guardar(new Ajustes());
        var textos = new Textos(CarpetaReal());
        var o = new Ordenes(almacen, new Bitacora(Path.Combine(carpeta, "bitacora")), _ => new BaseFalsa(), textos: textos);
        var r = JsonSerializer.SerializeToElement(o.AtenderAsync(Puente.Leer("""{"orden":"app.estado"}""")!).GetAwaiter().GetResult());
        var codigos = r.GetProperty("idiomas").EnumerateArray().Select(i => i.GetProperty("valor").GetString()).ToList();
        Afirmar.Cierto(codigos.Contains("en"), "Llega el inglés");
        o.AtenderAsync(Puente.Leer("""{"orden":"ajustes.guardar","datos":{"idioma":"en"}}""")!).GetAwaiter().GetResult();
        Afirmar.Igual("en", textos.Idioma, "Los textos del C# cambian al guardar");
    }
}
