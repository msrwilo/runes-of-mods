using System.Text.Json;
using System.Text.RegularExpressions;

namespace RunesOfMods.Nucleo.Juego;

/// <summary>
/// Nombres de categorías de la tienda que pone quien usa la app, y categorías nuevas (las que todavía no tienen artículos).
/// Se guardan en <c>datos\tienda-categorias-propias.json</c> como <c>{ "9": "Lotes", "9.3": "Nueva" }</c>, en un solo idioma:
/// mandan sobre los nombres de <c>interfaz\datos\tienda-categorias.json</c>. Quitar una clave devuelve el nombre de siempre
/// (o quita la categoría nueva). El juego no se entera: sus pestañas toman el nombre de sus propios textos.
/// Antes de cada cambio se guarda copia del archivo en la carpeta de respaldos.
/// </summary>
public sealed partial class CategoriasPropias(string archivo, string carpetaRespaldos, Bitacora bitacora, Func<DateTime>? reloj = null)
{
    public const int LargoMaximo = 60;
    private readonly Func<DateTime> _reloj = reloj ?? (() => DateTime.Now);
    private readonly object _cerrojo = new();
    private Dictionary<string, string>? _cache;

    [GeneratedRegex(@"^([1-9]\d{0,2})(\.([1-9]\d{0,2})){0,2}$")]
    private static partial Regex FormaDeClave();

    public static bool ClaveValida(string? clave) =>
        clave is not null && FormaDeClave().IsMatch(clave) && clave.Split('.').All(p => int.Parse(p) <= 255);

    public IReadOnlyDictionary<string, string> Leer()
    {
        lock (_cerrojo)
        {
            if (_cache is not null) return _cache;
            try
            {
                var d = File.Exists(archivo) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(archivo)) : null;
                _cache = (d ?? new()).Where(p => ClaveValida(p.Key) && !string.IsNullOrWhiteSpace(p.Value))
                    .ToDictionary(p => p.Key, p => p.Value.Trim(), StringComparer.Ordinal);
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { _cache = new(StringComparer.Ordinal); }
            return _cache;
        }
    }

    public string? Nombre(string clave) => Leer().TryGetValue(clave, out var n) ? n : null;

    /// <summary>Pone el nombre (o lo quita si viene vacío). Devuelve la clave de texto del error, o null si se guardó.</summary>
    public string? Nombrar(string clave, string? nombre)
    {
        if (!ClaveValida(clave)) return "tienda.err.clave";
        nombre = (nombre ?? "").Trim();
        if (nombre.Length > LargoMaximo || nombre.Any(char.IsControl)) return "tienda.err.nombreCat";
        lock (_cerrojo)
        {
            var nuevo = new Dictionary<string, string>(Leer(), StringComparer.Ordinal);
            var antes = nuevo.GetValueOrDefault(clave);
            if (nombre.Length == 0) { if (!nuevo.Remove(clave)) return null; }
            else nuevo[clave] = nombre;
            try
            {
                if (File.Exists(archivo))
                {
                    Directory.CreateDirectory(carpetaRespaldos);
                    File.Copy(archivo, Path.Combine(carpetaRespaldos, $"tienda-categorias-propias-{_reloj():yyyyMMdd-HHmmss}.json"), true);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(archivo)!);
                var temporal = archivo + ".tmp";
                File.WriteAllText(temporal, JsonSerializer.Serialize(nuevo.OrderBy(p => p.Key, StringComparer.Ordinal).ToDictionary(),
                    new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
                File.Move(temporal, archivo, true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                bitacora.Error("tienda.categoria", Tx.T("tienda.err.guardarCat"), $"{archivo}\n{e}");
                return "tienda.err.guardarCat";
            }
            _cache = nuevo;
            bitacora.Info("tienda.categoria", Tx.T("tienda.log.categoria", ("clave", clave), ("nombre", nombre.Length == 0 ? "—" : nombre)),
                $"clave {clave}; antes «{antes}»; ahora «{nombre}»");
            return null;
        }
    }
}
