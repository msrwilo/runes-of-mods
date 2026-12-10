using System.IO.Compression;
using System.Net;
using System.Text;
using RunesOfMods.Nucleo;

namespace RunesOfMods.Pruebas;

/// <summary>Publicar, paso 11: la app mira el último release de GitHub y se actualiza sola.</summary>
public static class ActualizadorPruebas
{
    private sealed class GitHubFalso(string json, byte[]? zip = null) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            if (json == "") return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            var esApi = r.RequestUri!.Host == "api.github.com";
            HttpContent c = esApi ? new StringContent(json, Encoding.UTF8, "application/json") : new ByteArrayContent(zip ?? []);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = c });
        }
    }

    private static string Release(string etiqueta, bool conZip = true) =>
        "{\"tag_name\":\"" + etiqueta + "\",\"body\":\"Cambios de prueba\",\"assets\":[" +
        (conZip ? "{\"name\":\"" + Actualizador.NombreZip + "\",\"browser_download_url\":\"https://github.com/x/y/releases/download/z/" + Actualizador.NombreZip + "\"}" : "") + "]}";

    [Prueba]
    public static void LasVersionesSeEntienden()
    {
        Afirmar.Igual(new Version(0, 16, 0), Actualizador.LeerVersion("v0.16.0"), "con v");
        Afirmar.Igual(new Version(0, 15, 1), Actualizador.LeerVersion("0.15.1+abc123"), "con commit");
        Afirmar.Igual(new Version(1, 0, 0), Actualizador.LeerVersion("v1.0.0-beta"), "con sufijo");
        Afirmar.Nulo(Actualizador.LeerVersion("hola"), "texto cualquiera");
        Afirmar.Nulo(Actualizador.LeerVersion(null), "nulo");
    }

    [Prueba]
    public static void AvisaSoloSiLaVersionEsMayor()
    {
        var nueva = new Actualizador("0.15.1", manejador: new GitHubFalso(Release("v0.16.0")));
        var r = nueva.RevisarAsync().GetAwaiter().GetResult();
        Afirmar.Cierto(r.Ok && r.HayNueva, "0.16.0 es mayor que 0.15.1");
        Afirmar.Igual("0.16.0", r.Version, "versión");
        Afirmar.Igual("Cambios de prueba", r.Notas, "notas del release");

        var igual = new Actualizador("0.16.0", manejador: new GitHubFalso(Release("v0.16.0")));
        Afirmar.Cierto(!igual.RevisarAsync().GetAwaiter().GetResult().HayNueva, "misma versión: nada que hacer");

        var vieja = new Actualizador("0.17.0", manejador: new GitHubFalso(Release("v0.16.0")));
        Afirmar.Cierto(!vieja.RevisarAsync().GetAwaiter().GetResult().HayNueva, "una versión más vieja no se instala");
    }

    [Prueba]
    public static void SinZipOSinInternetNoHaceNada()
    {
        var sinZip = new Actualizador("0.15.1", manejador: new GitHubFalso(Release("v0.16.0", conZip: false)));
        Afirmar.Cierto(!sinZip.RevisarAsync().GetAwaiter().GetResult().HayNueva, "sin RunesOfMods-app.zip en el release no se ofrece");

        var caido = new Actualizador("0.15.1", manejador: new GitHubFalso(""));
        var r = caido.RevisarAsync().GetAwaiter().GetResult();
        Afirmar.Cierto(!r.Ok && !r.HayNueva && r.Error is not null, "GitHub sin contestar: error claro, sin romper");
    }

    [Prueba]
    public static void BajaElZipYDejaElGuion()
    {
        using var temporal = new MemoryStream();
        using (var z = new ZipArchive(temporal, ZipArchiveMode.Create, true))
            using (var w = new StreamWriter(z.CreateEntry("RunesOfMods.exe").Open())) w.Write("exe falso");
        var a = new Actualizador("0.15.1", manejador: new GitHubFalso(Release("v0.16.0"), temporal.ToArray()));
        var datos = Path.Combine(Path.GetTempPath(), "rom-act-" + Guid.NewGuid().ToString("N"));
        try
        {
            var guion = a.PrepararAsync("https://github.com/x/y/releases/download/z/" + Actualizador.NombreZip, datos, Path.Combine(datos, "app")).GetAwaiter().GetResult();
            Afirmar.Cierto(File.Exists(guion), "el guion quedó escrito");
            Afirmar.Cierto(File.Exists(Path.Combine(datos, "actualizacion", Actualizador.NombreZip)), "el zip quedó bajado");
            Afirmar.Cierto(File.ReadAllText(guion).Contains("Expand-Archive"), "el guion descomprime encima de app");
        }
        finally { try { Directory.Delete(datos, true); } catch (IOException) { } }

        var malo = new Actualizador("0.15.1", manejador: new GitHubFalso(Release("v0.16.0"), [1, 2, 3]));
        var datos2 = Path.Combine(Path.GetTempPath(), "rom-act-" + Guid.NewGuid().ToString("N"));
        try
        {
            bool fallo = false;
            try { malo.PrepararAsync("https://github.com/x/y/z.zip", datos2, datos2).GetAwaiter().GetResult(); }
            catch (InvalidDataException) { fallo = true; }
            Afirmar.Cierto(fallo, "un zip dañado no se instala");
        }
        finally { try { Directory.Delete(datos2, true); } catch (IOException) { } }
    }
}
