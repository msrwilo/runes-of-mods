using System.Text.Json;
using System.Text.RegularExpressions;

namespace RunesOfMods.Nucleo;

/// <summary>Atajo para pedir un texto al idioma actual: <c>Tx.T("clave", ("nombre", valor))</c>.</summary>
public static class Tx
{
    public static string T(string clave, params (string Nombre, object? Valor)[] valores) => Textos.Actual.T(clave, valores);
    public static string Unir(IEnumerable<string> lista) => Textos.Actual.Unir(lista);
}

/// <summary>Un idioma que hay en la carpeta: su código (nombre del archivo) y cómo se llama en su propio idioma.</summary>
public sealed record IdiomaDisponible(string Codigo, string Nombre);

/// <summary>
/// Textos de la aplicación por idioma (paso 9, tanda B). Son los mismos archivos que usa la ventana:
/// interfaz/idiomas/&lt;código&gt;.json, un objeto plano «clave»: «texto». El español (es.json) es la base:
/// toda clave nueva se escribe ahí primero y es el respaldo cuando falta en otro idioma.
/// Agregar un idioma es poner su archivo en la carpeta (ver TRADUCIR.md); no hay que tocar código.
/// </summary>
public sealed partial class Textos
{
    public const string Base = "es";

    private static Textos? _actual;
    private static readonly object _cerrojoActual = new();

    /// <summary>
    /// Los textos que usa todo el núcleo (frases de error, avisos, bitácora). Program.cs pone aquí el idioma elegido;
    /// sin eso (las pruebas) se leen en español de interfaz\idiomas, buscando junto al programa o en src\.
    /// </summary>
    public static Textos Actual
    {
        get { lock (_cerrojoActual) return _actual ??= PorOmision(); }
        set { lock (_cerrojoActual) _actual = value; }
    }

    private static Textos PorOmision()
    {
        var junto = Path.Combine(AppContext.BaseDirectory, "interfaz", "idiomas");
        if (Directory.Exists(junto)) return new Textos(junto);
        var fuente = Path.Combine(Rutas.Buscar(AppContext.BaseDirectory).Raiz, "src", "interfaz", "idiomas");
        return new Textos(fuente);
    }
    public const string ClaveNombre = "idioma.nombre";

    /// <summary>El idioma de Windows si hay archivo para él; si no, inglés.</summary>
    public static string DeWindows(string carpeta, string codigoWindows) =>
        CodigoValido(codigoWindows) && File.Exists(Path.Combine(carpeta, codigoWindows + ".json")) ? codigoWindows : "en";

    private readonly string _carpeta;
    private Dictionary<string, string> _base = new();
    private Dictionary<string, string> _elegido = new();

    public Textos(string carpeta, string idioma = Base)
    {
        _carpeta = carpeta;
        Poner(idioma);
    }

    public string Carpeta => _carpeta;
    public string Idioma { get; private set; } = Base;

    /// <summary>Se avisa después de cambiar de idioma (la bandeja rehace su menú).</summary>
    public event Action? AlCambiar;

    /// <summary>Código válido: «es», «en», «ru», «zh», «pt-BR», «zh-Hant». Evita rutas raras en el nombre.</summary>
    public static bool CodigoValido(string? codigo) => codigo is not null && Patron().IsMatch(codigo);

    [GeneratedRegex("^[a-z]{2,3}(-[A-Za-z]{2,4})?$")]
    private static partial Regex Patron();

    /// <summary>Idiomas con archivo en la carpeta. El español va primero; los demás, por nombre.</summary>
    public IReadOnlyList<IdiomaDisponible> Disponibles()
    {
        if (!Directory.Exists(_carpeta)) return [new(Base, "Español")];
        var lista = new List<IdiomaDisponible>();
        foreach (var archivo in Directory.EnumerateFiles(_carpeta, "*.json"))
        {
            var codigo = Path.GetFileNameWithoutExtension(archivo);
            if (!CodigoValido(codigo)) continue;
            var d = Leer(codigo);
            if (d is null) continue;
            lista.Add(new(codigo, d.TryGetValue(ClaveNombre, out var n) && !string.IsNullOrWhiteSpace(n) ? n : codigo));
        }
        if (!lista.Any(i => i.Codigo == Base)) lista.Add(new(Base, "Español"));
        return lista.OrderBy(i => i.Codigo == Base ? 0 : 1).ThenBy(i => i.Nombre, StringComparer.CurrentCulture).ToList();
    }

    public bool Existe(string? codigo) => CodigoValido(codigo) && File.Exists(Ruta(codigo!));

    /// <summary>Cambia de idioma. Si el archivo no existe o está dañado, se queda en español.</summary>
    public void Poner(string? codigo)
    {
        _base = Leer(Base) ?? new();
        var elegido = codigo is not null && codigo != Base && CodigoValido(codigo) ? Leer(codigo) : null;
        var antes = Idioma;
        Idioma = elegido is null ? Base : codigo!;
        _elegido = elegido ?? _base;
        if (antes != Idioma) AlCambiar?.Invoke();
    }

    /// <summary>Texto de la clave con {nombre} cambiado por su valor. Si no existe en ningún idioma, devuelve la clave.</summary>
    public string T(string clave, params (string Nombre, object? Valor)[] valores)
    {
        var texto = _elegido.TryGetValue(clave, out var e) ? e : _base.TryGetValue(clave, out var b) ? b : clave;
        foreach (var (nombre, valor) in valores)
            texto = texto.Replace("{" + nombre + "}", Convert.ToString(valor) ?? "");
        return texto;
    }

    /// <summary>Lista en lenguaje natural: «a, b y c» (cada idioma pone su coma y su «y»).</summary>
    public string Unir(IEnumerable<string> lista)
    {
        var l = lista.ToList();
        if (l.Count <= 1) return l.Count == 0 ? "" : l[0];
        return T("comun.listaY", ("lista", string.Join(T("comun.coma"), l.Take(l.Count - 1))), ("ultimo", l[^1]));
    }

    /// <summary>Lee un archivo de idioma. Null si no existe o no es un objeto de textos.</summary>
    public Dictionary<string, string>? Leer(string codigo)
    {
        var ruta = Ruta(codigo);
        if (!File.Exists(ruta)) return null;
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(ruta));
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private string Ruta(string codigo) => Path.Combine(_carpeta, codigo + ".json");

    /// <summary>Los {nombre} que trae un texto (sirve para revisar traducciones).</summary>
    public static IReadOnlySet<string> Variables(string texto) =>
        Variable().Matches(texto).Select(m => m.Groups[1].Value).ToHashSet();

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Variable();
}
