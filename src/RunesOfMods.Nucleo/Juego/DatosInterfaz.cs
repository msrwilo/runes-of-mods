using System.Text.Json;

namespace RunesOfMods.Nucleo.Juego;

/// <summary>
/// Textos largos que no son de la pantalla sino del contenido del juego (nombres de las categorías de la tienda,
/// qué hace cada addon). Viven en <c>interfaz\datos\&lt;archivo&gt;.json</c> con la forma <c>{ "es": { clave: texto }, "en": { … } }</c>.
/// El español es la base; si el ruso o el chino no traen la clave, se usa el inglés y luego el español.
/// </summary>
public static class DatosInterfaz
{
    private static readonly object Cerrojo = new();
    private static readonly Dictionary<string, Dictionary<string, Dictionary<string, string>>> Cache = new();

    private static string Carpeta() => Path.Combine(Path.GetDirectoryName(Textos.Actual.Carpeta.TrimEnd('\\', '/'))!, "datos");

    private static Dictionary<string, Dictionary<string, string>> Archivo(string nombre)
    {
        var ruta = Path.Combine(Carpeta(), nombre + ".json");
        lock (Cerrojo)
        {
            if (Cache.TryGetValue(ruta, out var hecho)) return hecho;
            Dictionary<string, Dictionary<string, string>> d;
            try { d = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(ruta)) ?? new(); }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { d = new(); }
            return Cache[ruta] = d;
        }
    }

    /// <summary>
    /// El texto en el idioma elegido; si falta, en inglés (para quien no lee español, ruso o chino, el inglés se entiende mejor)
    /// y al final en español. Null si no existe en ninguno.
    /// </summary>
    public static string? T(string archivo, string clave)
    {
        var d = Archivo(archivo);
        var idioma = Textos.Actual.Idioma;
        foreach (var l in idioma == Textos.Base ? new[] { idioma } : new[] { idioma, "en", Textos.Base })
            if (d.TryGetValue(l, out var e) && e.TryGetValue(clave, out var texto)) return texto;
        return null;
    }

    /// <summary>Para las pruebas: vacía lo leído.</summary>
    public static void Olvidar() { lock (Cerrojo) Cache.Clear(); }
}

/// <summary>
/// Nombres de las categorías de la tienda. El juego solo trae nombre para el grupo (en chino, en <c>string.db</c>) y no
/// para los niveles de abajo (el cliente muestra la clave cruda); por eso aquí se nombran por lo que contiene cada
/// grupo. Claves: «1» (grupo = SellType), «1.2» (SellType1) y «1.2.3» (SellType2).
/// </summary>
public static class NombresTienda
{
    public const string Archivo = "tienda-categorias";

    /// <summary>Nombres que puso quien usa la app (<see cref="CategoriasPropias"/>); mandan sobre los de siempre.</summary>
    public static Func<string, string?>? Propio { get; set; }

    private static string? Buscar(string clave) => Propio?.Invoke(clave) ?? DatosInterfaz.T(Archivo, clave);

    public static string Grupo(int t) => Buscar($"{t}") ?? Tx.T("tienda.cat.grupoN", ("n", t));

    public static string? Sub(int t, int t1) =>
        t1 < 0 ? null : Buscar($"{t}.{t1}") ?? Tx.T("tienda.cat.subN", ("n", t1));

    public static string? Hoja(int t, int t1, int t2) =>
        t2 < 0 ? null : Buscar($"{t}.{t1}.{t2}") ?? Tx.T("tienda.cat.tipoN", ("n", t2));

    /// <summary>«Mejora de equipo › Accesorios (gemas solares) › Taladros».</summary>
    public static string Ruta(int t, int t1, int t2) =>
        string.Join(" › ", new[] { Grupo(t), Sub(t, t1), Hoja(t, t1, t2) }.Where(x => x is not null));
}
