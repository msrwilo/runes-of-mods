namespace RunesOfMods.Nucleo;

/// <summary>Actualización de la app desde GitHub (publicar, paso 11). Ver <see cref="Actualizador"/>.</summary>
public sealed partial class Ordenes
{
    private async Task<object> RevisarActualizacionAsync(CancellationToken ct)
    {
        var n = await _actualizador.RevisarAsync(ct);
        if (n.HayNueva)
            _bitacora.Info("app.actualizacion", $"Hay una versión nueva: {n.Version} (la instalada es {InfoAplicacion.Version}).");
        return new
        {
            orden = "actualizacion.revisar",
            ok = n.Ok,
            hayNueva = n.HayNueva,
            version = n.Version,
            actual = InfoAplicacion.Version,
            notas = n.Notas,
            error = n.Error,
        };
    }

    /// <summary>Baja la versión nueva y deja el guion corriendo. La interfaz tiene que pedir app.salir enseguida.</summary>
    private async Task<object> InstalarActualizacionAsync(CancellationToken ct)
    {
        if (_rutas is null)
            return new { orden = "actualizacion.instalar", ok = false, error = "No sé dónde está la carpeta de la app." };
        var n = await _actualizador.RevisarAsync(ct);
        if (!n.HayNueva || n.UrlZip is null)
            return new { orden = "actualizacion.instalar", ok = false, error = n.Error ?? "No hay versión nueva." };
        try
        {
            var app = Path.Combine(_rutas.Raiz, "app");
            var guion = await _actualizador.PrepararAsync(n.UrlZip, _rutas.Datos, app, ct);
            _bitacora.Info("app.actualizacion", $"Actualizando a la versión {n.Version}: la app se cierra y vuelve a abrir sola.");
            Actualizador.Lanzar(guion, Path.Combine(_rutas.Datos, "actualizacion", Actualizador.NombreZip), app);
            return new { orden = "actualizacion.instalar", ok = true, version = n.Version };
        }
        catch (Exception e) when (e is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException or TaskCanceledException)
        {
            _bitacora.Aviso("app.actualizacion", "No se pudo bajar la versión nueva.", e.ToString());
            return new { orden = "actualizacion.instalar", ok = false, error = e.Message };
        }
    }
}
