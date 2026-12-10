using System.Text;
using System.Text.RegularExpressions;

namespace RunesOfMods.Nucleo.Juego;

/// <summary>Una clave de los .ini de zona que se puede editar desde la pestaña Zonas.</summary>
/// <param name="Id">Nombre corto que usa la interfaz.</param>
/// <param name="Clave">Nombre exacto en el .ini (con las faltas de ortografía del juego: «Bouns»).</param>
/// <param name="Max">Tope que aceptamos; el servidor solo exige que no sea negativo.</param>
public sealed record ClaveDeZona(string Id, string Clave, int Max);

/// <summary>De dónde sale el valor que de verdad usa una zona.</summary>
public enum OrigenDeValor { Zona, Tipo, Global, Defecto }

public sealed record ValorDeZona(ClaveDeZona Clave, int Efectivo, OrigenDeValor Origen, int? Propio, int? DelTipo, int PropiasEnElTipo);

/// <param name="Tipo">«base» (ZoneBase.ini), «mazmorra» (ZoneDungeon.ini) u «otro».</param>
public sealed record FichaDeZona(int Zona, string Tipo, string ArchivoTipo, int ZonasDelTipo, IReadOnlyList<ValorDeZona> Valores, bool ServidorEncendido);

public sealed record ResultadoAjuste(bool Ok, string Frase, bool Cambio = false);

/// <summary>
/// Ajustes de cada zona (Zonas, 5 dic 2026). Zone.exe arma su configuración con tres archivos y gana el primero que tenga la clave
/// (<c>GSrvIniFileClass::Init</c> + <c>IniFileClass::Str</c>): <c>Zone_N.ini</c> (solo esa zona), el que diga su <c>BaseIni</c>
/// (<c>ZoneBase.ini</c> o <c>ZoneDungeon.ini</c>, todas las zonas de ese tipo) y <c>Global.ini</c>. Si ninguno la trae, el valor es 0.
/// Aquí solo se tocan seis claves de una lista cerrada; el archivo se copia antes y se reemplaza entero (nunca se borra nada:
/// quitar un ajuste propio es ponerle «;» delante a su línea). Zone.exe lee estos archivos al arrancar la zona.
/// </summary>
public sealed partial class AjustesDeZona(Func<string> carpetaServidor, string carpetaRespaldos, Bitacora bitacora, Func<bool> servidorEncendido)
{
    public static readonly Encoding Codificacion = Encoding.Latin1;

    /// <summary>
    /// Lista cerrada. Experiencia, puntos de talento y botín son «% extra» (ExpRate = 1 + valor/100, <c>GSrvinifile.cpp</c>);
    /// las tres de muerte son porcentajes. Velocidad de carrera y dificultad no tienen clave en los .ini (se comprobó en el código del servidor).
    /// </summary>
    public static readonly IReadOnlyList<ClaveDeZona> Claves =
    [
        new("exp", "ZoneValue_EXPBouns", 10000),
        new("tp", "ZoneValue_TPBouns", 10000),
        new("botin", "ZoneValue_TreasureBouns", 10000),
        new("muerteExp", "DeadExpDownRate", 100),
        new("deudaExp", "DeadDebtExpRate", 100),
        new("deudaTp", "DeadDebtTpRate", 100),
    ];

    public const int ZonaMinima = 1, ZonaMaxima = 9999;

    private string Carpeta => carpetaServidor();
    private string RutaZona(int n) => Path.Combine(Carpeta, $"Zone_{n}.ini");

    // ───────────── Lectura ─────────────

    public FichaDeZona? Leer(int zona)
    {
        if (zona is < ZonaMinima or > ZonaMaxima || !File.Exists(RutaZona(zona))) return null;
        var propio = Texto(RutaZona(zona));
        var baseRelativa = ValorDe(propio, "BaseIni");
        var archivoTipo = NombreSeguro(baseRelativa);
        var rutaTipo = archivoTipo is null ? null : Path.Combine(Carpeta, archivoTipo);
        var tipo = rutaTipo is not null && File.Exists(rutaTipo) ? Texto(rutaTipo) : null;
        var global = File.Exists(Path.Combine(Carpeta, "Global.ini")) ? Texto(Path.Combine(Carpeta, "Global.ini")) : null;

        var delTipo = ZonasQueUsan(archivoTipo);
        var valores = new List<ValorDeZona>();
        foreach (var c in Claves)
        {
            int? p = Entero(propio, c.Clave), t = tipo is null ? null : Entero(tipo, c.Clave), g = global is null ? null : Entero(global, c.Clave);
            var (valor, origen) = p is not null ? (p.Value, OrigenDeValor.Zona)
                : t is not null ? (t.Value, OrigenDeValor.Tipo)
                : g is not null ? (g.Value, OrigenDeValor.Global)
                : (0, OrigenDeValor.Defecto);
            int propias = delTipo.Count(n => n != zona && Entero(Texto(RutaZona(n)), c.Clave) is not null);
            valores.Add(new(c, Math.Max(0, valor), origen, p, t, propias));
        }
        return new(zona, TipoDe(archivoTipo), archivoTipo ?? "", delTipo.Count, valores, servidorEncendido());
    }

    // ───────────── Escritura ─────────────

    /// <param name="alcance">«zona» (solo Zone_N.ini; un valor null quita el ajuste propio) o «tipo» (el archivo base; null = no tocar).</param>
    public ResultadoAjuste Guardar(int zona, string alcance, IReadOnlyDictionary<string, int?> cambios)
    {
        if (zona is < ZonaMinima or > ZonaMaxima || !File.Exists(RutaZona(zona))) return new(false, Tx.T("zonas.aj.err.noZona"));
        if (alcance is not ("zona" or "tipo")) return new(false, Tx.T("zonas.aj.err.alcance"));
        if (cambios.Count == 0) return new(true, Tx.T("zonas.aj.ok.igual"));

        foreach (var (id, valor) in cambios)
        {
            var c = Claves.FirstOrDefault(x => x.Id == id);
            if (c is null) return new(false, Tx.T("zonas.aj.err.clave"));
            if (valor is { } v && (v < 0 || v > c.Max)) return new(false, Tx.T("zonas.aj.err.rango", ("max", c.Max.ToString())));
        }

        string ruta;
        if (alcance == "zona") ruta = RutaZona(zona);
        else
        {
            var archivo = NombreSeguro(ValorDe(Texto(RutaZona(zona)), "BaseIni"));
            if (archivo is null) return new(false, Tx.T("zonas.aj.err.sinTipo"));
            ruta = Path.Combine(Carpeta, archivo);
            if (!File.Exists(ruta)) return new(false, Tx.T("zonas.aj.err.sinTipo"));
        }

        try
        {
            var original = File.ReadAllBytes(ruta);
            var texto = Codificacion.GetString(original);
            var cambio = false;
            foreach (var (id, valor) in cambios)
            {
                var clave = Claves.First(x => x.Id == id).Clave;
                if (valor is null && alcance == "tipo") continue;
                var nuevo = valor is { } v ? Poner(texto, clave, v) : Quitar(texto, clave);
                if (nuevo is null) return new(false, Tx.T("zonas.aj.err.noEsDeZona"));
                if (nuevo != texto) { texto = nuevo; cambio = true; }
            }
            if (!cambio) return new(true, Tx.T("zonas.aj.ok.igual"));

            Directory.CreateDirectory(carpetaRespaldos);
            var nombre = Path.GetFileNameWithoutExtension(ruta);
            var sello = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var copia = Path.Combine(carpetaRespaldos, $"{nombre}-{sello}.ini");
            for (int i = 2; File.Exists(copia); i++) copia = Path.Combine(carpetaRespaldos, $"{nombre}-{sello}-{i}.ini");
            File.WriteAllBytes(copia, original);

            var tmp = ruta + ".rom.tmp";
            File.WriteAllBytes(tmp, Codificacion.GetBytes(texto));
            File.Move(tmp, ruta, overwrite: true);

            var resumen = string.Join(", ", cambios.Where(c => !(c.Value is null && alcance == "tipo")).Select(c => $"{Claves.First(x => x.Id == c.Key).Clave}={(c.Value?.ToString() ?? "quitado")}"));
            bitacora.Info("zonas.ajustes", Tx.T(alcance == "zona" ? "zonas.aj.log.zona" : "zonas.aj.log.tipo", ("zona", zona.ToString()), ("archivo", Path.GetFileName(ruta))),
                $"{Path.GetFileName(ruta)}: {resumen}; copia {copia}");
            return new(true, Tx.T(servidorEncendido() ? "zonas.aj.ok.conServidor" : "zonas.aj.ok.cambio"), true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            bitacora.Error("zonas.ajustes", Tx.T("zonas.aj.err.noEscribi"), e.ToString());
            return new(false, Tx.T("zonas.aj.err.noEscribi"));
        }
    }

    // ───────────── El texto del .ini (público para las pruebas) ─────────────

    /// <summary>Valor activo (sin «;») de la clave dentro de [BOOT]. null si no está.</summary>
    public static string? ValorDe(string texto, string clave)
    {
        var lineas = texto.Split('\n');
        var (ini, fin) = Bloque(lineas);
        if (ini < 0) return null;
        var re = ReClave(clave);
        for (int i = ini + 1; i < fin; i++)
        {
            var m = re.Match(lineas[i].TrimEnd('\r'));
            if (m.Success) return m.Groups[1].Value.Trim();
        }
        return null;
    }

    /// <summary>Entero de la clave como lo lee <c>atoi</c>: dígitos del principio; sin dígitos vale 0. null si la clave no está.</summary>
    public static int? Entero(string texto, string clave)
    {
        var v = ValorDe(texto, clave);
        if (v is null || v.Length == 0) return null;   // «Clave =» vacío: GetPrivateProfileString devuelve 0 caracteres y el servidor sigue buscando
        var m = Digitos().Match(v);
        return m.Success ? int.Parse(m.Value) : 0;
    }

    /// <summary>Pone «Clave = valor» en [BOOT]. Cambia solo esa línea o agrega una al final del bloque. null si el archivo no tiene [BOOT].</summary>
    public static string? Poner(string texto, string clave, int valor)
    {
        var lineas = texto.Split('\n').ToList();
        var (ini, fin) = Bloque(lineas);
        if (ini < 0) return null;
        var cr = lineas.Any(l => l.EndsWith('\r')) ? "\r" : "";
        var re = ReClave(clave);
        for (int i = ini + 1; i < fin; i++)
        {
            var linea = lineas[i];
            var m = re.Match(linea.TrimEnd('\r'));
            if (!m.Success) continue;
            var corte = linea.IndexOf('=');
            lineas[i] = linea[..(corte + 1)] + " " + valor + (linea.EndsWith('\r') ? "\r" : "");
            return string.Join('\n', lineas);
        }
        int ultimo = ini;
        for (int i = ini + 1; i < fin; i++) if (lineas[i].Trim().Length > 0) ultimo = i;
        // Si la última línea del archivo no trae salto, se le pone el del archivo y la nueva queda al final sin salto.
        bool alFinal = ultimo == lineas.Count - 1;
        if (alFinal && cr.Length > 0) lineas[ultimo] += cr;
        lineas.Insert(ultimo + 1, $"{clave} = {valor}{(alFinal ? "" : cr)}");
        return string.Join('\n', lineas);
    }

    /// <summary>Quita el ajuste: le pone «;» a la línea activa. Si no había, no cambia nada. null si no hay [BOOT].</summary>
    public static string? Quitar(string texto, string clave)
    {
        var lineas = texto.Split('\n');
        var (ini, fin) = Bloque(lineas);
        if (ini < 0) return null;
        var re = ReClave(clave);
        for (int i = ini + 1; i < fin; i++)
            if (re.IsMatch(lineas[i].TrimEnd('\r'))) { lineas[i] = ";" + lineas[i]; break; }
        return string.Join('\n', lineas);
    }

    // ───────────── Utilidades ─────────────

    private static (int Ini, int Fin) Bloque(IReadOnlyList<string> lineas)
    {
        int ini = -1;
        for (int i = 0; i < lineas.Count; i++)
            if (lineas[i].Trim().Equals("[BOOT]", StringComparison.OrdinalIgnoreCase)) { ini = i; break; }
        if (ini < 0) return (-1, -1);
        int fin = lineas.Count;
        for (int i = ini + 1; i < lineas.Count; i++)
            if (lineas[i].TrimStart().StartsWith('[')) { fin = i; break; }
        return (ini, fin);
    }

    private static Regex ReClave(string clave) => new($@"^\s*{Regex.Escape(clave)}\s*=(.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static string Texto(string ruta) => Codificacion.GetString(File.ReadAllBytes(ruta));

    /// <summary>«.\ZoneBase.ini» → «ZoneBase.ini». Solo se aceptan archivos Zone*.ini de la propia carpeta del servidor.</summary>
    public static string? NombreSeguro(string? baseIni)
    {
        if (string.IsNullOrWhiteSpace(baseIni)) return null;
        var nombre = baseIni.Trim().Trim('"').Replace('/', '\\');
        if (nombre.StartsWith(@".\")) nombre = nombre[2..];
        return NombreValido().IsMatch(nombre) ? nombre : null;
    }

    public static string TipoDe(string? archivoTipo) => archivoTipo?.ToLowerInvariant() switch
    {
        "zonebase.ini" => "base",
        "zonedungeon.ini" => "mazmorra",
        _ => "otro",
    };

    /// <summary>Números de las zonas cuyo Zone_N.ini usa ese archivo base.</summary>
    private List<int> ZonasQueUsan(string? archivoTipo)
    {
        var r = new List<int>();
        if (archivoTipo is null || !Directory.Exists(Carpeta)) return r;
        foreach (var f in Directory.EnumerateFiles(Carpeta, "Zone_*.ini"))
        {
            var m = ArchivoDeZona().Match(Path.GetFileName(f));
            if (!m.Success) continue;
            var otro = NombreSeguro(ValorDe(Texto(f), "BaseIni"));
            if (string.Equals(otro, archivoTipo, StringComparison.OrdinalIgnoreCase)) r.Add(int.Parse(m.Groups[1].Value));
        }
        return r;
    }

    [GeneratedRegex(@"^Zone[A-Za-z]+\.ini$", RegexOptions.IgnoreCase)]
    private static partial Regex NombreValido();

    [GeneratedRegex(@"^Zone_(\d{1,4})\.ini$", RegexOptions.IgnoreCase)]
    private static partial Regex ArchivoDeZona();

    [GeneratedRegex(@"^\d+")]
    private static partial Regex Digitos();
}
