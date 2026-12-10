using System.Text;
using System.Text.RegularExpressions;

namespace RunesOfMods.Nucleo.Juego;

/// <summary>Un idioma y región del cliente del juego: el código de <c>Language=</c> de RuneDev.ini («eneu», «es», «saes»…).</summary>
public sealed record IdiomaJuego(string Codigo, string Nombre);

/// <summary>
/// «Idioma y región» del juego, lo que en el lanzador original se elegía al empezar. El cliente lee <c>[Locale] Language=</c> de
/// RuneDev.ini y con él carga <c>Data\String_&lt;código&gt;.DB</c> y <c>.lua</c>; el código ya lleva la región (ENEU = inglés de Europa,
/// ENUS = inglés de EE. UU., ES = español de España, SAES = español de Latinoamérica…). Solo se ofrecen los que tienen sus dos archivos.
/// </summary>
public sealed partial class IdiomaDelJuego(Func<string> carpetaJuego, string carpetaRespaldos, Bitacora bitacora, Func<DateTime>? reloj = null)
{
    // Nombres en su propio idioma, para que Wilo los reconozca. El país o región de cada código es la lectura más probable del código; sin verificar en el juego.
    private static readonly Dictionary<string, string> Nombres = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AE"] = "العربية (Oriente Medio)", ["BR"] = "Português (Brasil)", ["CN"] = "中文 (China)", ["DE"] = "Deutsch",
        ["ENAR"] = "English (Arabia)", ["ENEU"] = "English (Europa)", ["ENUS"] = "English (EE. UU.)", ["ES"] = "Español (España)",
        ["FR"] = "Français", ["ID"] = "Bahasa Indonesia", ["IT"] = "Italiano", ["JP"] = "日本語", ["KR"] = "한국어",
        ["PH"] = "Filipino", ["PL"] = "Polski", ["PT"] = "Português (Portugal)", ["RU"] = "Русский",
        ["SAES"] = "Español (Latinoamérica)", ["SAPT"] = "Português (Latinoamérica)", ["TH"] = "ไทย", ["TR"] = "Türkçe", ["VN"] = "Tiếng Việt",
    };

    private readonly Func<DateTime> _reloj = reloj ?? (() => DateTime.Now);

    public string ArchivoIni => Path.Combine(carpetaJuego(), "Resource", "RuneDev.ini");
    private string CarpetaDatos => Path.Combine(carpetaJuego(), "Resource", "Data");

    /// <summary>El idioma que tiene RuneDev.ini (minúsculas), o null si no hay renglón.</summary>
    public string? Actual()
    {
        try
        {
            if (!File.Exists(ArchivoIni)) return null;
            bool enLocale = false;
            foreach (var linea in File.ReadLines(ArchivoIni, Encoding.Latin1))
            {
                var l = linea.Trim();
                if (l.StartsWith('[')) { enLocale = l.Equals("[Locale]", StringComparison.OrdinalIgnoreCase); continue; }
                if (!enLocale) continue;
                var m = RenglonIdioma().Match(l);
                if (m.Success) return m.Groups[1].Value.Trim().ToLowerInvariant();
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return null;
    }

    /// <summary>
    /// Los idiomas que el juego trae: String_XX.DB y String_XX.lua, sueltos en Resource\Data o dentro de Resource\fdb\data.fdb
    /// (el juego busca primero el suelto y si no está lo saca del paquete; desde el 6 dic 2026 Data ya no va suelta).
    /// Si el actual no está en la lista, se agrega para no ocultarlo.
    /// </summary>
    public IReadOnlyList<IdiomaJuego> Disponibles()
    {
        var nombres = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (Directory.Exists(CarpetaDatos))
                foreach (var f in Directory.EnumerateFiles(CarpetaDatos, "String_*.*")) nombres.Add(Path.GetFileName(f));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        foreach (var n in Fdb.Nombres(Path.Combine(carpetaJuego(), "Resource", "fdb", "data.fdb")))
            if (n.StartsWith(@"data\", StringComparison.OrdinalIgnoreCase)) nombres.Add(n[5..]);

        var r = new List<IdiomaJuego>();
        foreach (var db in nombres.Where(n => n.StartsWith("String_", StringComparison.OrdinalIgnoreCase) && n.EndsWith(".db", StringComparison.OrdinalIgnoreCase)))
        {
            var codigo = db["String_".Length..^3];
            if (!CodigoValido(codigo) || !nombres.Contains($"String_{codigo}.lua")) continue;
            var c = codigo.ToLowerInvariant();
            if (c is "sa" or "tw") continue;   // string_sa y string_tw: restos sin idioma propio en RuneDev.ini (sin verificar)
            if (r.All(i => i.Codigo != c)) r.Add(new(c, Nombre(c)));
        }
        if (Actual() is { } a && r.All(i => i.Codigo != a)) r.Add(new(a, Nombre(a)));
        return r.OrderBy(i => i.Nombre, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private string ArchivoServidor => Path.Combine(carpetaJuego(), "Server", "Global.ini");

    /// <summary>El idioma de la ventana de Runes Of Mods que corresponde a un código del juego: es, en, ru o zh (lo demás, en inglés).</summary>
    public static string IdiomaApp(string codigo)
    {
        var c = (codigo ?? "").ToLowerInvariant();
        if (c is "es" or "saes") return "es";
        if (c.StartsWith("en")) return "en";
        if (c == "ru") return "ru";
        if (c == "cn") return "zh";
        return "en";
    }

    public static bool CodigoValido(string? c) => c is { Length: >= 2 and <= 6 } && c.All(char.IsAsciiLetter);

    /// <summary>Cambia el renglón Language= de [Locale]. Copia previa de RuneDev.ini; solo toca ese renglón.</summary>
    public ResultadoAddon Guardar(string codigo)
    {
        codigo = (codigo ?? "").Trim().ToLowerInvariant();
        if (!CodigoValido(codigo) || Disponibles().All(i => i.Codigo != codigo)) return new(false, Tx.T("juego.idioma.err.noEsta"));
        var antes = Actual();
        if (antes == codigo) return new(true, Tx.T("juego.idioma.ok", ("idioma", Nombre(codigo))));
        try
        {
            if (!File.Exists(ArchivoIni)) return new(false, Tx.T("juego.idioma.err.sinIni"));
            Directory.CreateDirectory(carpetaRespaldos);
            var copia = Path.Combine(carpetaRespaldos, $"RuneDev.ini.{_reloj():yyyyMMdd-HHmmss}");
            File.Copy(ArchivoIni, copia, overwrite: true);

            var lineas = File.ReadAllLines(ArchivoIni, Encoding.Latin1).ToList();
            int locale = lineas.FindIndex(l => l.Trim().Equals("[Locale]", StringComparison.OrdinalIgnoreCase));
            if (locale < 0) { lineas.Insert(0, "[Locale]"); lineas.Insert(1, $"Language={codigo}"); lineas.Insert(2, ""); }
            else
            {
                int fin = lineas.FindIndex(locale + 1, l => l.TrimStart().StartsWith('['));
                if (fin < 0) fin = lineas.Count;
                int renglon = lineas.FindIndex(locale + 1, fin - locale - 1, l => RenglonIdioma().IsMatch(l.Trim()));
                if (renglon >= 0) lineas[renglon] = $"Language={codigo}";
                else lineas.Insert(locale + 1, $"Language={codigo}");
            }
            var temporal = ArchivoIni + ".tmp";
            File.WriteAllLines(temporal, lineas, Encoding.Latin1);
            File.Move(temporal, ArchivoIni, overwrite: true);
            bitacora.Info("juego.idioma", Tx.T("juego.idioma.log", ("idioma", Nombre(codigo))), $"Language {antes} → {codigo}; copia {copia}");
            return new(true, Tx.T("juego.idioma.ok", ("idioma", Nombre(codigo))));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            bitacora.Error("juego.idioma", Tx.T("juego.idioma.err.escritura"), e.ToString());
            return new(false, Tx.T("juego.idioma.err.escritura"));
        }
    }

    /// <summary>El idioma que tiene Server\Global.ini en LanguageType (minúsculas), o null si no hay renglón.</summary>
    public string? ActualServidor()
    {
        try
        {
            if (!File.Exists(ArchivoServidor)) return null;
            var m = RenglonServidor().Match(File.ReadAllText(ArchivoServidor, Encoding.Latin1));
            while (m.Success)
            {
                if (m.Groups[1].Value.Contains("LanguageType", StringComparison.OrdinalIgnoreCase)) return m.Groups[2].Value.Trim().ToLowerInvariant();
                m = m.NextMatch();
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return null;
    }

    /// <summary>
    /// Idioma y región del servidor: Server\Global.ini, LanguageType, Datalanguage y Stringlanguage al mismo código. Copia previa; solo esos
    /// tres renglones. El servidor lo lee al encenderse.
    /// </summary>
    public ResultadoAddon GuardarServidor(string codigo)
    {
        codigo = (codigo ?? "").Trim().ToLowerInvariant();
        if (!CodigoValido(codigo) || Disponibles().All(i => i.Codigo != codigo)) return new(false, Tx.T("juego.idioma.err.noEsta"));
        var archivo = ArchivoServidor;
        if (!File.Exists(archivo)) return new(false, Tx.T("juego.idioma.servidor.err.sinGlobal"));
        try
        {
            var texto = File.ReadAllText(archivo, Encoding.Latin1);
            int cambios = 0;
            var nuevo = RenglonServidor().Replace(texto, m => { cambios++; return $"{m.Groups[1].Value}\"{codigo}\""; });
            if (cambios == 0) return new(false, Tx.T("juego.idioma.servidor.err.sinRenglones"));
            if (nuevo == texto) return new(true, Tx.T("juego.idioma.servidor.ok", ("idioma", Nombre(codigo))));
            Directory.CreateDirectory(carpetaRespaldos);
            var copia = Path.Combine(carpetaRespaldos, $"Global.ini.{_reloj():yyyyMMdd-HHmmss}");
            File.Copy(archivo, copia, overwrite: true);
            var temporal = archivo + ".tmp";
            File.WriteAllText(temporal, nuevo, Encoding.Latin1);
            File.Move(temporal, archivo, overwrite: true);
            bitacora.Info("juego.idioma.servidor", Tx.T("juego.idioma.servidor.log", ("idioma", Nombre(codigo))), $"{cambios} renglón(es) de Global.ini; copia {copia}");
            return new(true, Tx.T("juego.idioma.servidor.ok", ("idioma", Nombre(codigo))));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            bitacora.Error("juego.idioma.servidor", Tx.T("juego.idioma.err.escritura"), e.ToString());
            return new(false, Tx.T("juego.idioma.err.escritura"));
        }
    }

    [GeneratedRegex("^([ \\t]*(?:LanguageType|Datalanguage|Stringlanguage)[ \\t]*=[ \\t]*)\"([^\"\\r\\n]*)\"", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex RenglonServidor();

    public static string Nombre(string codigo) => Nombres.TryGetValue(codigo, out var n) ? n : codigo.ToUpperInvariant();

    [GeneratedRegex(@"^Language\s*=\s*(\S*)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex RenglonIdioma();
}
