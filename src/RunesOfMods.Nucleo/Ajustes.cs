using System.Text.Json;
using System.Text.Json.Serialization;

namespace RunesOfMods.Nucleo;

/// <summary>Ajustes de la aplicación (esquema de datos §2, datos\ajustes.json).</summary>
public sealed record Ajustes
{
    public int Version { get; init; } = 1;
    /// <summary>Carpeta del juego. Vacía hasta que la preparación la encuentre o la persona la elija: no se da por hecho ningún disco.</summary>
    public string CarpetaJuego { get; init; } = "";
    public string InstanciaSql { get; init; } = Permisos.InstanciasSql.PorOmision;
    public int? PersonajeDBID { get; init; }
    public bool ApagarAlCerrarJuego { get; init; } = true;
    /// <summary>0 = nunca. Solo se aceptan 0, 5, 10 y 30 (flujo, Ajustes).</summary>
    public int MinutosZonaVacia { get; init; } = 10;
    public bool AbrirConWindows { get; init; }
    /// <summary>Abrir Xpadder al jugar (decisión del 21 nov 2026; se quita en la etapa 7).</summary>
    public bool AbrirXpadder { get; init; } = true;
    /// <summary>Se pone en sí cuando la preparación termina completa, permiso incluido (paso 4).</summary>
    public bool Preparado { get; init; }
    /// <summary>Idioma de la ventana (paso 9, pedido de Wilo del 23 nov 2026): el código de un archivo de interfaz/idiomas.</summary>
    public string Idioma { get; init; } = IdiomaPorOmision;
    /// <summary>El de la primera vez. Program.cs lo pone según el idioma de Windows.</summary>
    public static string IdiomaPorOmision { get; set; } = "es";
    /// <summary>Ventana para elegir fácil, normal o difícil al entrar a una instancia (pedido de Wilo, 6 dic 2026). Ver VentanaDificultad.</summary>
    public bool VentanaDificultad { get; init; } = true;

    public static readonly int[] MinutosPermitidos = [0, 5, 10, 30];

    /// <summary>Corrige valores fuera de lo permitido sin perder los demás.</summary>
    public Ajustes Normalizar() => this with
    {
        Version = 1,
        CarpetaJuego = (CarpetaJuego ?? "").Trim(),
        InstanciaSql = string.IsNullOrWhiteSpace(InstanciaSql) ? Permisos.InstanciasSql.PorOmision : InstanciaSql.Trim(),
        MinutosZonaVacia = MinutosPermitidos.Contains(MinutosZonaVacia) ? MinutosZonaVacia : 10,
        PersonajeDBID = PersonajeDBID is > 0 ? PersonajeDBID : null,
        // Que el archivo exista lo revisa Ordenes al guardar; aquí solo se descartan códigos mal formados.
        Idioma = Textos.CodigoValido(Idioma) ? Idioma : Textos.Base,
    };
}

/// <summary>Lee y guarda ajustes.json. Escribe primero a un archivo temporal para no dejarlo a medias.</summary>
public sealed class AlmacenAjustes(string archivo)
{
    public static readonly JsonSerializerOptions Formato = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public string Archivo { get; } = archivo;
    public bool Existe => File.Exists(Archivo);

    /// <summary>Devuelve null si no existe. Si está dañado, lo aparta como .danado y devuelve null.</summary>
    public Ajustes? Cargar()
    {
        if (!File.Exists(Archivo)) return null;
        try
        {
            var a = JsonSerializer.Deserialize<Ajustes>(File.ReadAllText(Archivo), Formato);
            return a?.Normalizar();
        }
        catch (JsonException)
        {
            var apartado = $"{Archivo}.{DateTime.Now:yyyyMMdd-HHmmss}.danado";
            File.Move(Archivo, apartado);
            return null;
        }
    }

    public Ajustes CargarOInicial() => Cargar() ?? new Ajustes { CarpetaJuego = DetectarJuego() };

    /// <summary>Si el programa está dentro de la carpeta del juego (juego\RunesOfMods\app), la usa; si no, queda vacía y se pregunta.</summary>
    private string DetectarJuego()
    {
        var raiz = Path.GetDirectoryName(Path.GetDirectoryName(Archivo));   // …\RunesOfMods (donde vive datos\)
        foreach (var d in new[] { raiz, raiz is null ? null : Path.GetDirectoryName(raiz) })
            if (!string.IsNullOrEmpty(d) && File.Exists(Path.Combine(d, "Resource", "Client.exe"))) return d;
        return "";
    }

    public void Guardar(Ajustes ajustes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Archivo)!);
        var temporal = Archivo + ".tmp";
        File.WriteAllText(temporal, JsonSerializer.Serialize(ajustes.Normalizar(), Formato));
        File.Move(temporal, Archivo, overwrite: true);
    }
}
