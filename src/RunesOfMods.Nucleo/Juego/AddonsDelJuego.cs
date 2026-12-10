using System.Text;

namespace RunesOfMods.Nucleo.Juego;

/// <summary>Un addon del juego (una carpeta de Resource\interface\addons con su archivo .toc).</summary>
/// <param name="Estado">«encendido»; «apagado» (lo apagó este programa: el .toc se llama .toc.apagado); «apagadoAMano» (alguien dejó el .toc vacío, con la copia original en otra parte).</param>
public sealed record AddonDelJuego(string Carpeta, string Titulo, string? NotasToc, string? Autor, string Estado, int Archivos);

public sealed record ResultadoAddon(bool Ok, string Frase, string? Estado = null);

/// <summary>
/// Addons del juego (pestaña «Addons»). El cliente carga todo .toc que encuentre dentro de interface\addons (revisado en
/// su código fuente: <c>LoadXmlFolders</c>, sin lista aparte). Apagar un addon es cambiarle el nombre a su .toc a
/// «.toc.apagado»; encenderlo, devolverlo. No se borra nada y antes de cada cambio queda una copia en respaldos\addons.
/// El juego lee los addons al abrirse: el cambio se ve la próxima vez que se abra.
/// </summary>
public sealed class AddonsDelJuego(Func<string> carpetaJuego, string carpetaRespaldos, Bitacora bitacora,
                                   IReadOnlyList<string>? raicesDeCopias = null, Func<DateTime>? reloj = null)
{
    public const string Apagado = ".apagado";
    private readonly Func<DateTime> _reloj = reloj ?? (() => DateTime.Now);

    public string Carpeta => Path.Combine(carpetaJuego(), "Resource", "interface", "addons");

    // ───────────────────────── Lectura ─────────────────────────

    public IReadOnlyList<AddonDelJuego> Listar()
    {
        if (!Directory.Exists(Carpeta)) return [];
        var lista = new List<AddonDelJuego>();
        foreach (var dir in Directory.EnumerateDirectories(Carpeta).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            var nombre = Path.GetFileName(dir);
            var tocs = Directory.EnumerateFiles(dir, "*.toc", SearchOption.AllDirectories).ToList();
            var apagados = Directory.EnumerateFiles(dir, "*.toc" + Apagado, SearchOption.AllDirectories).ToList();
            if (tocs.Count == 0 && apagados.Count == 0) continue;
            var activos = tocs.Where(TieneArchivos).ToList();
            var estado = activos.Count > 0 ? "encendido" : apagados.Count > 0 ? "apagado" : "apagadoAMano";
            var principal = activos.Concat(apagados).Concat(tocs).First();
            var (titulo, notas, autor) = Encabezado(principal);
            lista.Add(new AddonDelJuego(nombre, titulo ?? nombre, notas, autor, estado, activos.Count + apagados.Count));
        }
        return lista;
    }

    /// <summary>Un .toc está «prendido» si lista al menos un archivo (renglón que no sea vacío ni empiece con #).</summary>
    public static bool TieneArchivos(string toc)
    {
        try
        {
            foreach (var linea in File.ReadLines(toc, Encoding.Latin1))
            {
                var l = linea.Trim();
                if (l.Length > 0 && l[0] != '#') return true;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return false;
    }

    private static (string? Titulo, string? Notas, string? Autor) Encabezado(string toc)
    {
        string? t = null, n = null, a = null;
        try
        {
            foreach (var linea in File.ReadLines(toc, Encoding.UTF8).Take(40))
            {
                if (!linea.StartsWith("## ", StringComparison.Ordinal)) continue;
                var cuerpo = linea[3..];
                int i = cuerpo.IndexOf(':');
                if (i <= 0) continue;
                var clave = cuerpo[..i].Trim();
                var valor = cuerpo[(i + 1)..].Trim();
                if (valor.Length == 0) continue;
                if (clave.Equals("Title", StringComparison.OrdinalIgnoreCase)) t ??= Limpio(valor);
                else if (clave.Equals("Notes", StringComparison.OrdinalIgnoreCase) || clave.Equals("Description", StringComparison.OrdinalIgnoreCase)) n ??= Limpio(valor);
                else if (clave.Equals("Author", StringComparison.OrdinalIgnoreCase)) a ??= Limpio(valor);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return (t, n, a);
    }

    private static string Limpio(string s) => s.Length > 200 ? s[..200] : s;

    // ───────────────────────── Cambios ─────────────────────────

    /// <summary>Prende o apaga un addon por el nombre de su carpeta (sin rutas: solo una carpeta directa de addons).</summary>
    public ResultadoAddon Cambiar(string carpeta, bool encender)
    {
        if (string.IsNullOrWhiteSpace(carpeta) || carpeta != Path.GetFileName(carpeta) || carpeta is "." or "..")
            return new(false, Tx.T("addons.err.nombre"));
        var dir = Path.Combine(Carpeta, carpeta);
        if (!Directory.Exists(dir)) return new(false, Tx.T("addons.err.noExiste", ("nombre", carpeta)));
        var actual = Listar().FirstOrDefault(a => a.Carpeta == carpeta);
        if (actual is null) return new(false, Tx.T("addons.err.noExiste", ("nombre", carpeta)));
        if (encender && actual.Estado == "encendido") return new(true, Tx.T("addons.ya.encendido", ("nombre", carpeta)), "encendido");
        if (!encender && actual.Estado != "encendido") return new(true, Tx.T("addons.ya.apagado", ("nombre", carpeta)), actual.Estado);

        try
        {
            var respaldo = RespaldarTocs(dir, carpeta);
            int cambiados = encender ? Encender(dir, carpeta, respaldo) : ApagarTocs(dir);
            if (cambiados < 0) return new(false, Tx.T("addons.err.sinCopia", ("nombre", carpeta)));
            if (cambiados == 0) return new(false, Tx.T("addons.err.nadaQueCambiar", ("nombre", carpeta)));
            bitacora.Info(encender ? "addons.encender" : "addons.apagar",
                Tx.T(encender ? "addons.log.encendido" : "addons.log.apagado", ("nombre", carpeta)),
                $"{cambiados} archivo(s) .toc; copia en {respaldo}");
            return new(true, Tx.T(encender ? "addons.ok.encendido" : "addons.ok.apagado", ("nombre", carpeta)), encender ? "encendido" : "apagado");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            bitacora.Error("addons.cambiar", Tx.T("addons.err.escritura", ("nombre", carpeta)), e.ToString());
            return new(false, Tx.T("addons.err.escritura", ("nombre", carpeta)));
        }
    }

    private int ApagarTocs(string dir)
    {
        int n = 0;
        foreach (var toc in Directory.EnumerateFiles(dir, "*.toc", SearchOption.AllDirectories).Where(TieneArchivos).ToList())
        {
            var destino = toc + Apagado;
            if (File.Exists(destino)) File.Delete(destino);
            File.Move(toc, destino);
            n++;
        }
        return n;
    }

    /// <summary>Devuelve cuántos .toc se prendieron, o -1 si el addon se apagó a mano y no hay copia de su .toc original.</summary>
    private int Encender(string dir, string carpeta, string respaldo)
    {
        int n = 0;
        foreach (var apagado in Directory.EnumerateFiles(dir, "*.toc" + Apagado, SearchOption.AllDirectories).ToList())
        {
            var toc = apagado[..^Apagado.Length];
            if (File.Exists(toc) && !TieneArchivos(toc)) File.Delete(toc);   // un .toc vacío estorba
            if (File.Exists(toc)) continue;
            File.Move(apagado, toc);
            n++;
        }
        if (n > 0) return n;

        // Apagado a mano: el .toc quedó solo con comentarios. Se busca la copia original en las carpetas de respaldo de Claude.
        foreach (var toc in Directory.EnumerateFiles(dir, "*.toc", SearchOption.AllDirectories).Where(t => !TieneArchivos(t)).ToList())
        {
            var original = BuscarCopia(carpeta, Path.GetRelativePath(dir, toc));
            if (original is null) continue;
            File.Copy(original, toc, overwrite: true);
            n++;
        }
        return n == 0 ? -1 : n;
    }

    /// <summary>La copia más reciente del .toc, con archivos listados, dentro de las carpetas de copias conocidas.</summary>
    public string? BuscarCopia(string carpeta, string tocRelativo)
    {
        var sufijo = Path.Combine("interface", "addons", carpeta, tocRelativo);
        string? mejor = null;
        DateTime mejorHora = DateTime.MinValue;
        foreach (var raiz in raicesDeCopias ?? [])
        {
            if (!Directory.Exists(raiz)) continue;
            IEnumerable<string> candidatos;
            try { candidatos = Directory.EnumerateFiles(raiz, Path.GetFileName(tocRelativo), SearchOption.AllDirectories); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
            foreach (var c in candidatos)
            {
                if (!c.EndsWith(sufijo, StringComparison.OrdinalIgnoreCase) || !TieneArchivos(c)) continue;
                var hora = File.GetLastWriteTime(c);
                if (hora > mejorHora) { mejor = c; mejorHora = hora; }
            }
        }
        return mejor;
    }

    // ───────────────────────── Agregar y quitar ─────────────────────────

    /// <summary>Copia la carpeta de un addon (la que trae sus .toc) a interface\addons. No pisa uno que ya exista.</summary>
    public ResultadoAddon Agregar(string origen)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(origen) || !Directory.Exists(origen)) return new(false, Tx.T("addons.err.origen"));
            origen = Path.GetFullPath(origen).TrimEnd('\\', '/');
            var nombre = Path.GetFileName(origen);
            if (nombre.Length == 0 || nombre.StartsWith('.')) return new(false, Tx.T("addons.err.origen"));
            if (origen.StartsWith(Path.GetFullPath(Carpeta), StringComparison.OrdinalIgnoreCase)) return new(false, Tx.T("addons.err.yaEstaAhi", ("nombre", nombre)));
            if (!Directory.EnumerateFiles(origen, "*.toc", SearchOption.AllDirectories).Any()) return new(false, Tx.T("addons.err.sinToc"));
            var destino = Path.Combine(Carpeta, nombre);
            if (Directory.Exists(destino)) return new(false, Tx.T("addons.err.yaExiste", ("nombre", nombre)));
            Directory.CreateDirectory(Carpeta);
            CopiarCarpeta(origen, destino);
            bitacora.Info("addons.agregar", Tx.T("addons.log.agregado", ("nombre", nombre)), $"desde {origen}");
            return new(true, Tx.T("addons.ok.agregado", ("nombre", nombre)), "encendido");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            bitacora.Error("addons.agregar", Tx.T("addons.err.copia"), e.ToString());
            return new(false, Tx.T("addons.err.copia"));
        }
    }

    /// <summary>«Eliminar» un addon: la carpeta se mueve a respaldos\addons\papelera\&lt;día&gt;; no se borra. Wilo decide qué se elimina de verdad.</summary>
    public ResultadoAddon Quitar(string carpeta)
    {
        if (string.IsNullOrWhiteSpace(carpeta) || carpeta != Path.GetFileName(carpeta) || carpeta is "." or "..")
            return new(false, Tx.T("addons.err.nombre"));
        var dir = Path.Combine(Carpeta, carpeta);
        if (!Directory.Exists(dir) || Listar().All(a => a.Carpeta != carpeta)) return new(false, Tx.T("addons.err.noExiste", ("nombre", carpeta)));
        try
        {
            var papelera = Path.Combine(carpetaRespaldos, "papelera", _reloj().ToString("yyyy-MM-dd"));
            Directory.CreateDirectory(papelera);
            var destino = Path.Combine(papelera, carpeta);
            if (Directory.Exists(destino)) destino += "-" + _reloj().ToString("HHmmss");
            try { Directory.Move(dir, destino); }
            catch (IOException) when (!Directory.Exists(destino) || Directory.GetFileSystemEntries(destino).Length == 0)
            {
                CopiarCarpeta(dir, destino);   // otro disco: se copia y luego se retira el original
                Directory.Delete(dir, recursive: true);
            }
            bitacora.Info("addons.quitar", Tx.T("addons.log.quitado", ("nombre", carpeta)), $"movido a {destino}");
            return new(true, Tx.T("addons.ok.quitado", ("nombre", carpeta)), "quitado");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            bitacora.Error("addons.quitar", Tx.T("addons.err.escritura", ("nombre", carpeta)), e.ToString());
            return new(false, Tx.T("addons.err.escritura", ("nombre", carpeta)));
        }
    }

    private static void CopiarCarpeta(string origen, string destino)
    {
        Directory.CreateDirectory(destino);
        foreach (var f in Directory.EnumerateFiles(origen)) File.Copy(f, Path.Combine(destino, Path.GetFileName(f)), overwrite: false);
        foreach (var d in Directory.EnumerateDirectories(origen)) CopiarCarpeta(d, Path.Combine(destino, Path.GetFileName(d)));
    }

    private string RespaldarTocs(string dir, string carpeta)
    {
        var destino = Path.Combine(carpetaRespaldos, _reloj().ToString("yyyy-MM-dd"), carpeta);
        foreach (var toc in Directory.EnumerateFiles(dir, "*.toc*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(dir, toc);
            var copia = Path.Combine(destino, rel + "." + _reloj().ToString("HHmmss"));
            Directory.CreateDirectory(Path.GetDirectoryName(copia)!);
            File.Copy(toc, copia, overwrite: true);
        }
        return destino;
    }
}
