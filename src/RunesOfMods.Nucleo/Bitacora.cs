using System.Text.Json;
using System.Text.Json.Serialization;

namespace RunesOfMods.Nucleo;

public enum Nivel { Info, Aviso, Error }

/// <summary>Un renglón de la bitácora (esquema de datos §2). Sin contraseñas, correos ni direcciones IP.</summary>
public sealed record Evento(
    DateTime Hora,
    Nivel Nivel,
    string Accion,
    string Frase,
    string? Detalle = null,
    int? Zona = null);

/// <summary>Bitácora en datos\bitacora\AAAA-MM.jsonl, un archivo por mes, un renglón por evento.</summary>
public sealed class Bitacora(string carpeta, Func<DateTime>? reloj = null)
{
    private static readonly JsonSerializerOptions Formato = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };
    private readonly Func<DateTime> _reloj = reloj ?? (() => DateTime.Now);
    private readonly Lock _cerrojo = new();

    public string Carpeta { get; } = carpeta;

    public string ArchivoDelMes(DateTime fecha) => Path.Combine(Carpeta, $"{fecha:yyyy-MM}.jsonl");

    public Evento Escribir(Nivel nivel, string accion, string frase, string? detalle = null, int? zona = null)
    {
        var hora = _reloj();
        var ev = new Evento(new DateTime(hora.Year, hora.Month, hora.Day, hora.Hour, hora.Minute, hora.Second), nivel, accion, frase, detalle, zona);
        lock (_cerrojo)
        {
            Directory.CreateDirectory(Carpeta);
            File.AppendAllText(ArchivoDelMes(hora), JsonSerializer.Serialize(ev, Formato) + "\n");
        }
        return ev;
    }

    public void Info(string accion, string frase, string? detalle = null, int? zona = null) => Escribir(Nivel.Info, accion, frase, detalle, zona);
    public void Aviso(string accion, string frase, string? detalle = null, int? zona = null) => Escribir(Nivel.Aviso, accion, frase, detalle, zona);
    public void Error(string accion, string frase, string? detalle = null, int? zona = null) => Escribir(Nivel.Error, accion, frase, detalle, zona);

    /// <summary>Lo más reciente primero, del mes actual y el anterior. Renglones dañados se saltan.</summary>
    public IReadOnlyList<Evento> Leer(int maximo = 500)
    {
        var hoy = _reloj();
        var lista = new List<Evento>();
        lock (_cerrojo)
        {
            foreach (var mes in new[] { hoy.AddMonths(-1), hoy })
            {
                var archivo = ArchivoDelMes(mes);
                if (!File.Exists(archivo)) continue;
                foreach (var renglon in File.ReadLines(archivo))
                {
                    if (string.IsNullOrWhiteSpace(renglon)) continue;
                    try { if (JsonSerializer.Deserialize<Evento>(renglon, Formato) is { } e) lista.Add(e); }
                    catch (JsonException) { }
                }
            }
        }
        lista.Reverse();
        return lista.Take(maximo).ToList();
    }
}
