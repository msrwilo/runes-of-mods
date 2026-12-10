using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace RunesOfMods.Nucleo.Juego;

/// <summary>Una festividad de cajón: su etiqueta en disabletag_es.ini y, si se puede activar por fecha, su ventana por omisión.</summary>
public sealed record FestividadDeCajon(int Etiqueta, Ventana? PorOmision);

/// <summary>Desde y hasta, por mes y día (los dos días cuentan). Puede cruzar el fin de año (1 dic a 6 ene).</summary>
public sealed record Ventana(int MesDesde, int DiaDesde, int MesHasta, int DiaHasta)
{
    public bool Contiene(DateTime fecha)
    {
        int hoy = fecha.Month * 100 + fecha.Day, a = MesDesde * 100 + DiaDesde, b = MesHasta * 100 + DiaHasta;
        return a <= b ? hoy >= a && hoy <= b : hoy >= a || hoy <= b;
    }

    public bool EsValida => MesDesde is >= 1 and <= 12 && MesHasta is >= 1 and <= 12
        && DiaDesde >= 1 && DiaDesde <= DateTime.DaysInMonth(2024, MesDesde)
        && DiaHasta >= 1 && DiaHasta <= DateTime.DaysInMonth(2024, MesHasta);
}

public enum ModoFestividad { Apagada, Encendida, PorFecha }

public static class CatalogoFestividades
{
    /// <summary>Las 12 de cajón (nota «Festividades», 4 dic 2026). El nombre de fiesta de cada etiqueta es lectura del nombre en el archivo, sin verificar en el juego.</summary>
    public static readonly IReadOnlyList<FestividadDeCajon> Todas =
    [
        new(2, new Ventana(12, 1, 1, 6)),     // Copo de nieve / Navidad
        new(3, new Ventana(12, 26, 1, 7)),     // Año Nuevo
        new(12, new Ventana(10, 20, 11, 2)),    // Calabaza / Día de Brujas
        new(4, null), new(5, null), new(6, null), new(7, null),
        new(9, null), new(10, null), new(11, null), new(13, null), new(60, null),
    ];

    public static FestividadDeCajon? Buscar(int etiqueta) => Todas.FirstOrDefault(f => f.Etiqueta == etiqueta);
}

/// <summary>
/// disabletag_es.ini: una línea «; Nombre» y debajo el número de la etiqueta. Sin «;» delante del número = apagada;
/// con «;» = encendida. Se edita solo ese «;» y se respeta todo lo demás byte por byte (se lee y escribe en Latin-1,
/// que no cambia ningún byte; el archivo del juego es ISO-8859 con CRLF).
/// </summary>
public static partial class ArchivoDeEtiquetas
{
    [GeneratedRegex(@"^(;?)([ \t]*)(\d+)[ \t]*$")]
    private static partial Regex LineaDeEtiqueta();

    public static readonly Encoding Codificacion = Encoding.Latin1;

    /// <summary>Parte el texto en líneas conservando su salto (CRLF, LF o nada en la última).</summary>
    private static List<(string Texto, string Salto)> Lineas(string texto)
    {
        var r = new List<(string, string)>();
        int i = 0;
        while (i < texto.Length)
        {
            int j = texto.IndexOfAny(['\r', '\n'], i);
            if (j < 0) { r.Add((texto[i..], "")); break; }
            int fin = j + (texto[j] == '\r' && j + 1 < texto.Length && texto[j + 1] == '\n' ? 2 : 1);
            r.Add((texto[i..j], texto[j..fin]));
            i = fin;
        }
        return r;
    }

    /// <summary>Etiqueta → encendida (true) o apagada (false), solo la primera vez que sale en el archivo. Los renglones de ayuda («;==  2  ==») no cuentan.</summary>
    public static Dictionary<int, bool> Leer(string texto)
    {
        var r = new Dictionary<int, bool>();
        foreach (var (linea, _) in Lineas(texto))
            if (LineaDeEtiqueta().Match(linea) is { Success: true } m && int.TryParse(m.Groups[3].Value, out var n))
                r.TryAdd(n, m.Groups[1].Value == ";");
        return r;
    }

    /// <summary>Pone la etiqueta encendida o apagada. Devuelve el texto nuevo y si cambió algo; false si la etiqueta no está.</summary>
    public static (string Texto, bool Cambio, bool Existe) Poner(string texto, int etiqueta, bool encendida)
    {
        var lineas = Lineas(texto);
        for (int i = 0; i < lineas.Count; i++)
        {
            if (LineaDeEtiqueta().Match(lineas[i].Texto) is not { Success: true } m || !int.TryParse(m.Groups[3].Value, out var n) || n != etiqueta) continue;
            bool ya = m.Groups[1].Value == ";";
            if (ya == encendida) return (texto, false, true);
            lineas[i] = ((encendida ? ";" : "") + lineas[i].Texto[m.Groups[1].Length..], lineas[i].Salto);
            return (string.Concat(lineas.Select(l => l.Texto + l.Salto)), true, true);
        }
        return (texto, false, false);
    }
}

/// <summary>Lo que Wilo eligió (datos\festividades.json). Los modos que faltan se toman de «Apagada».</summary>
public sealed class PreferenciasFestividades
{
    private static readonly JsonSerializerOptions Formato = new() { WriteIndented = true };

    public int Version { get; set; } = 1;
    public Dictionary<string, string> Modos { get; set; } = [];
    public Dictionary<string, Ventana> Ventanas { get; set; } = [];
    /// <summary>Se cambió el archivo con el servidor encendido: los cambios entran al apagarlo y encenderlo otra vez.</summary>
    public bool PendienteReinicio { get; set; }

    public ModoFestividad Modo(int etiqueta)
    {
        var admite = VentanaDe(etiqueta) is not null;
        if (Modos.TryGetValue(etiqueta.ToString(), out var m) && Enum.TryParse<ModoFestividad>(m, true, out var modo))
            return modo != ModoFestividad.PorFecha || admite ? modo : ModoFestividad.Apagada;
        // Sin elección guardada: las que traen fechas siguen el reloj (5 dic 2026, Wilo: la Navidad tenía que encenderse sola).
        return CatalogoFestividades.Buscar(etiqueta)?.PorOmision is not null ? ModoFestividad.PorFecha : ModoFestividad.Apagada;
    }

    public Ventana? VentanaDe(int etiqueta)
    {
        if (CatalogoFestividades.Buscar(etiqueta) is not { } f) return null;
        return Ventanas.TryGetValue(etiqueta.ToString(), out var v) && v.EsValida ? v : f.PorOmision;
    }

    public static PreferenciasFestividades Cargar(string archivo)
    {
        try { return File.Exists(archivo) ? JsonSerializer.Deserialize<PreferenciasFestividades>(File.ReadAllText(archivo)) ?? new() : new(); }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { return new(); }
    }

    public void Guardar(string archivo)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(archivo)!);
        var tmp = archivo + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Formato));
        File.Move(tmp, archivo, overwrite: true);
    }
}

public sealed record EstadoFestividad(int Etiqueta, ModoFestividad Modo, bool? Encendida, bool PorFechaDisponible, Ventana? Ventana, bool DentroDeLaVentana, bool Coincide, bool FechasPropias = false, Ventana? FechasDeCajon = null);
public sealed record VistaFestividades(bool HayArchivo, string Archivo, bool PendienteReinicio, IReadOnlyList<EstadoFestividad> Festividades);
public sealed record ResultadoFestividad(bool Ok, string Frase, bool Cambio = false);

/// <summary>
/// Pestaña «Festividades» (M7). El efecto real está en disabletag_es.ini; las preferencias dicen cómo lo quiere Wilo.
/// «Por fecha» sigue al reloj de la PC (entra por parámetro, para poder probarlo). Antes de cada cambio del archivo
/// se guarda una copia; el servidor solo lee el archivo al arrancar, así que cada cambio pide apagar y volver a encender.
/// </summary>
public sealed class Festividades(Func<string> archivoIni, string archivoPreferencias, string carpetaRespaldos, Bitacora bitacora, Func<bool> servidorEncendido)
{
    private readonly object _cerrojo = new();

    public static string NombreDelArchivo => "disabletag_es.ini";

    /// <summary>Ruta del .ini a partir de la carpeta del juego (E:\Games\ROM).</summary>
    public static string RutaIni(string carpetaJuego) => Path.Combine(carpetaJuego, "Resource", "Data", NombreDelArchivo);

    public VistaFestividades Leer(DateTime ahora)
    {
        lock (_cerrojo)
        {
            var ruta = archivoIni();
            var prefs = PreferenciasFestividades.Cargar(archivoPreferencias);
            if (!servidorEncendido() && prefs.PendienteReinicio) { prefs.PendienteReinicio = false; prefs.Guardar(archivoPreferencias); }
            Dictionary<int, bool>? estado = null;
            if (File.Exists(ruta))
                try { estado = ArchivoDeEtiquetas.Leer(ArchivoDeEtiquetas.Codificacion.GetString(File.ReadAllBytes(ruta))); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            var lista = CatalogoFestividades.Todas.Select(f =>
            {
                var modo = prefs.Modo(f.Etiqueta);
                bool? enc = estado is not null && estado.TryGetValue(f.Etiqueta, out var v) ? v : null;
                var ventana = prefs.VentanaDe(f.Etiqueta);
                bool dentro = ventana?.Contiene(ahora) ?? false;
                bool? debe = modo switch { ModoFestividad.Encendida => true, ModoFestividad.PorFecha => dentro, _ => false };
                return new EstadoFestividad(f.Etiqueta, modo, enc, ventana is not null, ventana, dentro, enc is not null && enc == debe,
                    prefs.Ventanas.TryGetValue(f.Etiqueta.ToString(), out var propia) && propia.EsValida, f.PorOmision);
            }).ToList();
            return new VistaFestividades(estado is not null, ruta, prefs.PendienteReinicio, lista);
        }
    }

    /// <summary>Wilo elige el modo de una festividad: se guarda y se aplica al archivo en el acto.</summary>
    public ResultadoFestividad Elegir(int etiqueta, ModoFestividad modo, DateTime ahora)
    {
        lock (_cerrojo)
        {
            if (CatalogoFestividades.Buscar(etiqueta) is not { } f) return new(false, Tx.T("festi.err.noEs"));
            var prefs = PreferenciasFestividades.Cargar(archivoPreferencias);
            if (modo == ModoFestividad.PorFecha && prefs.VentanaDe(etiqueta) is null) return new(false, Tx.T("festi.err.sinFecha"));
            bool debe = Debe(prefs, f, modo, ahora);
            var r = Aplicar(prefs, f, debe, "festividades.cambiar", modo);
            if (!r.Ok) return r;
            prefs.Modos[etiqueta.ToString()] = modo.ToString();
            prefs.Guardar(archivoPreferencias);
            return r;
        }
    }

    /// <summary>
    /// Wilo cambia las fechas de una festividad (5 dic 2026). Con «nueva» en null vuelve a las de cajón (y una que no
    /// tiene de cajón queda sin fechas y deja de poder ir «Por fecha»). Si ya estaba «Por fecha», se vuelve a ajustar al reloj.
    /// </summary>
    public ResultadoFestividad CambiarFechas(int etiqueta, Ventana? nueva, DateTime ahora)
    {
        lock (_cerrojo)
        {
            if (CatalogoFestividades.Buscar(etiqueta) is not { } f) return new(false, Tx.T("festi.err.noEs"));
            if (nueva is { EsValida: false }) return new(false, Tx.T("festi.err.fechas"));
            var prefs = PreferenciasFestividades.Cargar(archivoPreferencias);
            var antes = prefs.Modo(etiqueta);
            if (nueva is null) prefs.Ventanas.Remove(etiqueta.ToString()); else prefs.Ventanas[etiqueta.ToString()] = nueva;
            bool sinFechas = prefs.VentanaDe(etiqueta) is null;
            if (antes == ModoFestividad.PorFecha && sinFechas) prefs.Modos[etiqueta.ToString()] = ModoFestividad.Apagada.ToString();
            else if (prefs.Modos.ContainsKey(etiqueta.ToString()) || antes == ModoFestividad.PorFecha) prefs.Modos[etiqueta.ToString()] = prefs.Modo(etiqueta).ToString();
            var modoFinal = prefs.Modo(etiqueta);
            bitacora.Info("festividades.fechas", Tx.T("festi.log.fechas", ("etiqueta", etiqueta)),
                $"etiqueta {etiqueta}; ventana {(nueva is null ? "de cajón" : $"{nueva.DiaDesde}/{nueva.MesDesde} a {nueva.DiaHasta}/{nueva.MesHasta}")}");
            if (modoFinal == ModoFestividad.PorFecha || (antes == ModoFestividad.PorFecha && sinFechas))
            {
                var r = Aplicar(prefs, f, Debe(prefs, f, modoFinal, ahora), "festividades.fecha", modoFinal);
                if (!r.Ok) return r;
                prefs.Guardar(archivoPreferencias);
                return new(true, Tx.T(r.Cambio ? (servidorEncendido() ? "festi.ok.cambioConReinicio" : "festi.ok.cambio") : "festi.ok.fechas"), r.Cambio);
            }
            prefs.Guardar(archivoPreferencias);
            return new(true, Tx.T("festi.ok.fechas"));
        }
    }

    /// <summary>
    /// Al abrir la app y cada hora: las que están en «Por fecha» se ajustan al reloj. Devuelve las que cambiaron
    /// (para avisar). Las de modo fijo no se tocan.
    /// </summary>
    public IReadOnlyList<(FestividadDeCajon Festividad, bool Encendida)> RevisarFechas(DateTime ahora)
    {
        var cambios = new List<(FestividadDeCajon, bool)>();
        lock (_cerrojo)
        {
            var prefs = PreferenciasFestividades.Cargar(archivoPreferencias);
            if (!servidorEncendido() && prefs.PendienteReinicio) { prefs.PendienteReinicio = false; prefs.Guardar(archivoPreferencias); }
            foreach (var f in CatalogoFestividades.Todas.Where(x => prefs.Modo(x.Etiqueta) == ModoFestividad.PorFecha))
            {
                bool debe = Debe(prefs, f, ModoFestividad.PorFecha, ahora);
                var r = Aplicar(prefs, f, debe, "festividades.fecha", ModoFestividad.PorFecha);
                if (r is { Ok: true, Cambio: true }) cambios.Add((f, debe));
            }
        }
        return cambios;
    }

    private static bool Debe(PreferenciasFestividades prefs, FestividadDeCajon f, ModoFestividad modo, DateTime ahora) => modo switch
    {
        ModoFestividad.Encendida => true,
        ModoFestividad.PorFecha => prefs.VentanaDe(f.Etiqueta)?.Contiene(ahora) ?? false,
        _ => false,
    };

    /// <summary>Pone la etiqueta como debe estar. Copia del archivo antes de cambiarlo; se escribe a un temporal y se reemplaza.</summary>
    private ResultadoFestividad Aplicar(PreferenciasFestividades prefs, FestividadDeCajon f, bool encendida, string accion, ModoFestividad modo)
    {
        var ruta = archivoIni();
        if (!File.Exists(ruta)) return new(false, Tx.T("festi.err.sinArchivo"));
        try
        {
            var original = File.ReadAllBytes(ruta);
            var (texto, cambio, existe) = ArchivoDeEtiquetas.Poner(ArchivoDeEtiquetas.Codificacion.GetString(original), f.Etiqueta, encendida);
            if (!existe) return new(false, Tx.T("festi.err.sinEtiqueta", ("etiqueta", f.Etiqueta)));
            if (!cambio) return new(true, Tx.T("festi.ok.igual"));

            Directory.CreateDirectory(carpetaRespaldos);
            var copia = Path.Combine(carpetaRespaldos, $"disabletag_es-{DateTime.Now:yyyyMMdd-HHmmss}.ini");
            for (int i = 2; File.Exists(copia); i++) copia = Path.Combine(carpetaRespaldos, $"disabletag_es-{DateTime.Now:yyyyMMdd-HHmmss}-{i}.ini");
            File.WriteAllBytes(copia, original);

            var tmp = ruta + ".rom.tmp";
            File.WriteAllBytes(tmp, ArchivoDeEtiquetas.Codificacion.GetBytes(texto));
            File.Move(tmp, ruta, overwrite: true);

            bool reinicio = servidorEncendido();
            if (reinicio) { prefs.PendienteReinicio = true; prefs.Guardar(archivoPreferencias); }
            bitacora.Info(accion, Tx.T(encendida ? "festi.log.encendida" : "festi.log.apagada", ("etiqueta", f.Etiqueta)),
                $"etiqueta {f.Etiqueta}; modo {modo}; copia {copia}");
            return new(true, Tx.T(reinicio ? "festi.ok.cambioConReinicio" : "festi.ok.cambio"), true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            bitacora.Error(accion, Tx.T("festi.err.noEscribi"), e.ToString());
            return new(false, Tx.T("festi.err.noEscribi"));
        }
    }
}
