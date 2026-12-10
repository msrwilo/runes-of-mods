using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text.Json;

namespace RunesOfMods.Nucleo;

/// <summary>Resultado de preguntarle a GitHub si hay una versión más nueva.</summary>
public sealed record NovedadDeVersion(bool Ok, bool HayNueva, string Version, string Notas, string? UrlZip, string? Error);

/// <summary>
/// Actualización de la aplicación desde GitHub (publicar, paso 11). Mira el último release del repositorio,
/// y si su versión es mayor que la instalada, baja <see cref="NombreZip"/> (el contenido de la carpeta app\)
/// y deja un guion que, cuando la app se cierra, lo descomprime encima y la vuelve a abrir.
/// Solo toca la carpeta app\: ajustes, bitácora y respaldos viven en datos\ y no se tocan.
/// </summary>
public sealed class Actualizador
{
    public const string RepositorioPorOmision = "msrwilo/runes-of-mods";
    public const string NombreZip = "RunesOfMods-app.zip";

    private readonly string _repositorio;
    private readonly HttpClient _http;
    private readonly string _versionActual;

    public Actualizador(string versionActual, string repositorio = RepositorioPorOmision, HttpMessageHandler? manejador = null)
    {
        _versionActual = versionActual;
        _repositorio = repositorio;
        _http = manejador is null ? new HttpClient() : new HttpClient(manejador);
        _http.Timeout = TimeSpan.FromSeconds(30);
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("RunesOfMods", versionActual));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
    }

    /// <summary>«v0.16.0» o «0.16.0» → versión comparable. Null si no se entiende.</summary>
    public static Version? LeerVersion(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        var t = texto.Trim().TrimStart('v', 'V');
        var corte = t.IndexOfAny(['-', '+', ' ']);
        if (corte >= 0) t = t[..corte];
        return Version.TryParse(t, out var v) ? v : null;
    }

    public async Task<NovedadDeVersion> RevisarAsync(CancellationToken ct = default)
    {
        try
        {
            using var r = await _http.GetAsync($"https://api.github.com/repos/{_repositorio}/releases/latest", ct);
            if (!r.IsSuccessStatusCode)
                return new(false, false, "", "", null, $"GitHub contestó {(int)r.StatusCode}.");
            using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync(ct));
            var raiz = doc.RootElement;
            var etiqueta = raiz.GetProperty("tag_name").GetString();
            var notas = raiz.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";
            string? url = null;
            if (raiz.TryGetProperty("assets", out var assets))
                foreach (var a in assets.EnumerateArray())
                    if (a.GetProperty("name").GetString() == NombreZip)
                        url = a.GetProperty("browser_download_url").GetString();
            var nueva = LeerVersion(etiqueta);
            var actual = LeerVersion(_versionActual);
            if (nueva is null || actual is null)
                return new(false, false, etiqueta ?? "", notas, url, "No entendí el número de versión.");
            return new(true, nueva > actual && url is not null, nueva.ToString(), notas, url, null);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return new(false, false, "", "", null, e.Message);
        }
    }

    /// <summary>Baja el zip, comprueba que se pueda abrir y deja el guion listo. Devuelve la ruta del guion.</summary>
    public async Task<string> PrepararAsync(string urlZip, string carpetaDatos, string carpetaApp, CancellationToken ct = default)
    {
        var carpeta = Path.Combine(carpetaDatos, "actualizacion");
        Directory.CreateDirectory(carpeta);
        var zip = Path.Combine(carpeta, NombreZip);
        using (var r = await _http.GetAsync(urlZip, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            r.EnsureSuccessStatusCode();
            await using var f = File.Create(zip);
            await r.Content.CopyToAsync(f, ct);
        }
        using (var comprobar = ZipFile.OpenRead(zip))
            if (!comprobar.Entries.Any(e => e.Name.Equals("RunesOfMods.exe", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("El zip no trae RunesOfMods.exe.");

        var guion = Path.Combine(carpeta, "aplicar.ps1");
        File.WriteAllText(guion,
            "param([int]$PidApp,[string]$Zip,[string]$App)\r\n" +
            "$ErrorActionPreference = 'Stop'\r\n" +
            "try { Wait-Process -Id $PidApp -Timeout 60 -ErrorAction SilentlyContinue } catch {}\r\n" +
            "Start-Sleep -Seconds 1\r\n" +
            "Expand-Archive -LiteralPath $Zip -DestinationPath $App -Force\r\n" +
            "Start-Process -FilePath (Join-Path $App 'RunesOfMods.exe')\r\n",
            new System.Text.UTF8Encoding(true));
        return guion;
    }

    /// <summary>Lanza el guion sin ventana. La app tiene que cerrarse justo después.</summary>
    public static void Lanzar(string guion, string zip, string carpetaApp)
    {
        var info = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", guion,
                                  "-PidApp", Environment.ProcessId.ToString(), "-Zip", zip, "-App", carpetaApp })
            info.ArgumentList.Add(a);
        Process.Start(info);
    }
}
