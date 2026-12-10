using System.Text.Json;
using RunesOfMods.Nucleo.Juego;

namespace RunesOfMods.Nucleo;

// Pestaña «Addons»: qué addons hay en el juego, qué hace cada uno y prenderlos o apagarlos.
public sealed partial class Ordenes
{
    /// <summary>Carpetas extra donde buscar copias de los .toc apagados a mano (para poder volver a encenderlos). Vacía por omisión; las que no existan se saltan.</summary>
    public static readonly IReadOnlyList<string> CopiasDeAddons = [];

    private AddonsDelJuego? _addons;
    private IdiomaDelJuego? _idiomaJuego;

    private AddonsDelJuego? AddonsActual() =>
        _rutas is null ? null : _addons ??= new AddonsDelJuego(() => Ajustes.CarpetaJuego, Path.Combine(_rutas.Respaldos, "addons"), _bitacora, CopiasDeAddons, _reloj);

    private IdiomaDelJuego? IdiomaJuegoActual() =>
        _rutas is null ? null : _idiomaJuego ??= new IdiomaDelJuego(() => Ajustes.CarpetaJuego, _rutas.RespaldosIni, _bitacora, _reloj);

    private object LeerAddons()
    {
        const string orden = "addons.leer";
        if (AddonsActual() is not { } a) return new { orden, ok = false, frase = Tx.T("addons.err.sinAddons") };
        if (!Directory.Exists(a.Carpeta)) return new { orden, ok = false, frase = Tx.T("addons.err.sinCarpeta") };
        const string d = "addons";
        var lista = a.Listar().Select(x => new
        {
            carpeta = x.Carpeta,
            titulo = x.Titulo,
            que = DatosInterfaz.T(d, "que." + x.Carpeta) ?? x.NotasToc,
            grupo = DatosInterfaz.T(d, "grupo." + x.Carpeta) ?? "otros",
            aviso = DatosInterfaz.T(d, "nota." + x.Carpeta),
            usadoPor = DatosInterfaz.T(d, "uso." + x.Carpeta),
            padre = DatosInterfaz.T(d, "padre." + x.Carpeta),
            autor = x.Autor,
            estado = x.Estado,
        });
        return new { orden, ok = true, addons = lista, juegoAbierto = _servidor?.Progreso.Estado is "jugando" };
    }

    private object CambiarAddon(JsonElement? datos)
    {
        const string orden = "addons.cambiar";
        if (AddonsActual() is not { } a) return new { orden, ok = false, frase = Tx.T("addons.err.sinAddons") };
        var carpeta = Propiedad(datos, "carpeta") is { ValueKind: JsonValueKind.String } c ? c.GetString() : null;
        var encender = Booleano(datos, "encendido");
        if (carpeta is null || encender is null) return new { orden, ok = false, frase = Tx.T("addons.err.nombre") };
        var r = a.Cambiar(carpeta, encender.Value);
        return new { orden, ok = r.Ok, frase = r.Frase, carpeta, estado = r.Estado };
    }

    private object AgregarAddon(JsonElement? datos)
    {
        const string orden = "addons.agregar";
        if (AddonsActual() is not { } a) return new { orden, ok = false, frase = Tx.T("addons.err.sinAddons") };
        var origen = Propiedad(datos, "origen") is { ValueKind: JsonValueKind.String } o ? o.GetString() : null;
        var r = a.Agregar(origen ?? "");
        return new { orden, ok = r.Ok, frase = r.Frase };
    }

    private object QuitarAddon(JsonElement? datos)
    {
        const string orden = "addons.quitar";
        if (AddonsActual() is not { } a) return new { orden, ok = false, frase = Tx.T("addons.err.sinAddons") };
        var carpeta = Propiedad(datos, "carpeta") is { ValueKind: JsonValueKind.String } c ? c.GetString() : null;
        var r = a.Quitar(carpeta ?? "");
        return new { orden, ok = r.Ok, frase = r.Frase };
    }
}
