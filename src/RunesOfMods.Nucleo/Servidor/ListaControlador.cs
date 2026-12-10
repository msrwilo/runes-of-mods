using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace RunesOfMods.Nucleo.Servidor;

/// <summary>Una entrada de RAServerController.xml. Index = posición en el archivo, desde 0.</summary>
public sealed record EntradaControlador(int Index, string Region, string Grupo, string Nombre, string Ejecutable, string Argumento, bool Deshabilitada)
{
    public string NombreEjecutable => Path.GetFileNameWithoutExtension(Ejecutable.Replace('\\', '/').Split('/')[^1]);
    public bool EsZona => NombreEjecutable.Equals("Zone", StringComparison.OrdinalIgnoreCase);
    /// <summary>Número de zona sacado de «Zone_N.ini». Null si no es zona o el argumento no tiene esa forma.</summary>
    public int? Zona => EsZona && ListaControlador.ArgumentoZona().Match(Argumento) is { Success: true } m ? int.Parse(m.Groups[1].Value) : null;
    /// <summary>Grupo de arranque según el nombre del ejecutable (Arranque del servidor, tabla «Orden de arranque»). -1 si no se conoce.</summary>
    public int OrdenArranque => ListaControlador.OrdenPorEjecutable(NombreEjecutable);
}

/// <summary>
/// Lee RAServerController.xml (formato SerializableClass) y responde qué índice tiene cada proceso.
/// Ojo con dos detalles del archivo real (21 nov 2026): hay dos mundos (Server\ y ServerBG\), y hay
/// entradas repetidas o que apuntan a otro .ini (la 109 usa Zone_111.INI; la 162 está dos veces).
/// </summary>
public sealed partial class ListaControlador
{
    public IReadOnlyList<EntradaControlador> Entradas { get; }
    /// <summary>Carpeta de los ejecutables del mundo principal (…\Server).</summary>
    public string CarpetaMundo { get; }

    public ListaControlador(IReadOnlyList<EntradaControlador> entradas, string carpetaMundo)
    {
        Entradas = entradas;
        CarpetaMundo = Normalizar(carpetaMundo);
    }

    public static ListaControlador Leer(string archivoXml, string carpetaJuego)
    {
        // StreamReader detecta la marca UTF-8 o UTF-16 si la hay; sin marca, UTF-8 (el archivo real lo es).
        using var lector = new StreamReader(archivoXml, detectEncodingFromByteOrderMarks: true);
        return DesdeTexto(lector.ReadToEnd(), Path.Combine(carpetaJuego, "Server"));
    }

    public static ListaControlador DesdeTexto(string xml, string carpetaMundo)
    {
        var doc = XDocument.Parse(xml);
        var entradas = doc.Descendants("Class")
            .Where(c => (string?)c.Attribute("Type") == "ServerXML")
            .Select((c, i) =>
            {
                string M(string nombre) => c.Elements("Member").FirstOrDefault(m => (string?)m.Attribute("Name") == nombre)?.Value.Trim() ?? "";
                return new EntradaControlador(i, M("RegionName"), M("GroupName"), M("ServerName"), M("ExePath"), M("CmdLine"),
                    M("Disabled").Equals("true", StringComparison.OrdinalIgnoreCase));
            })
            .ToList();
        return new ListaControlador(entradas, carpetaMundo);
    }

    /// <summary>¿La entrada es del mundo principal? (su ejecutable está directamente en …\Server).</summary>
    public bool EsDelMundo(EntradaControlador e) =>
        Normalizar(Path.GetDirectoryName(e.Ejecutable.Replace('/', '\\').Replace('\\', Path.DirectorySeparatorChar)) ?? "") == CarpetaMundo;

    /// <summary>Servidores base del mundo principal (todo lo que no es zona), en orden de arranque.</summary>
    public IReadOnlyList<EntradaControlador> Base() =>
        Entradas.Where(e => !e.EsZona && EsDelMundo(e)).OrderBy(e => e.OrdenArranque).ThenBy(e => e.Index).ToList();

    /// <summary>
    /// La entrada de la zona N del mundo principal. Si hay varias con «Zone_N.ini», gana la que además se llama «ZONE_N …».
    /// Null si no existe (por ejemplo la 109, que en el XML apunta a Zone_111.INI).
    /// </summary>
    public EntradaControlador? Zona(int zona)
    {
        var candidatas = Entradas.Where(e => e.Zona == zona && EsDelMundo(e)).ToList();
        return candidatas.FirstOrDefault(e => NombreDeZona(e.Nombre) == zona) ?? candidatas.FirstOrDefault();
    }

    /// <summary>Texto que pone el XML entre corchetes («ZONE_1 [Montañas Aulladoras]» → «Montañas Aulladoras»).</summary>
    public static string? NombreLegible(string nombre) => Corchetes().Match(nombre) is { Success: true } m ? m.Groups[1].Value.Trim() : null;

    public static int OrdenPorEjecutable(string exe) => exe.ToLowerInvariant() switch
    {
        "account" or "serverlist" => 0,
        "switch" => 1,
        "proxy" => 2,
        "master" => 3,
        "datacenter" or "playercenter" => 4,
        "chat" or "partition" => 6,
        "gateway" => 7,
        "zone" => 8,
        _ => -1,
    };

    /// <summary>
    /// Compara la lista del controlador (1100) con el XML. Devuelve las diferencias en palabras; vacía = coinciden.
    /// Es la primera comprobación en vivo (plan, paso 5): si no coinciden, no se manda ninguna orden.
    /// </summary>
    public IReadOnlyList<string> Comparar(IReadOnlyCollection<InfoProceso> controlador)
    {
        var dif = new List<string>();
        if (controlador.Count != Entradas.Count)
            dif.Add(Tx.T("lista.cuenta", ("controlador", controlador.Count), ("xml", Entradas.Count)));
        var porIndex = controlador.GroupBy(x => x.Index).ToDictionary(g => g.Key, g => g.First());
        foreach (var e in Entradas)
        {
            if (!porIndex.TryGetValue(e.Index, out var c)) { dif.Add(Tx.T("lista.noTiene", ("index", e.Index), ("nombre", e.Nombre))); continue; }
            if (!string.Equals(c.Nombre, e.Nombre, StringComparison.Ordinal))
                dif.Add(Tx.T("lista.nombreDistinto", ("index", e.Index), ("xml", e.Nombre), ("controlador", c.Nombre)));
            if (e.OrdenArranque >= 0 && c.OrdenArranque != e.OrdenArranque)
                dif.Add(Tx.T("lista.grupo", ("index", e.Index), ("nombre", e.Nombre), ("controlador", c.OrdenArranque), ("esperado", e.OrdenArranque)));
        }
        foreach (var c in controlador.Where(c => c.Index < 0 || c.Index >= Entradas.Count))
            dif.Add(Tx.T("lista.sobra", ("index", c.Index), ("nombre", c.Nombre)));
        return dif;
    }

    private static string Normalizar(string ruta) =>
        ruta.Replace('/', '\\').TrimEnd('\\').ToLowerInvariant();

    [GeneratedRegex(@"^Zone_(\d+)\.ini$", RegexOptions.IgnoreCase)]
    internal static partial Regex ArgumentoZona();

    [GeneratedRegex(@"^ZONE_(\d+)\b", RegexOptions.IgnoreCase)]
    private static partial Regex PrefijoZona();

    [GeneratedRegex(@"\[(.+)\]")]
    private static partial Regex Corchetes();

    private static int? NombreDeZona(string nombre) => PrefijoZona().Match(nombre) is { Success: true } m ? int.Parse(m.Groups[1].Value) : null;
}
