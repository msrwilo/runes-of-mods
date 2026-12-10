using System.Text.Json;
using RunesOfMods.Nucleo.Juego;

namespace RunesOfMods.Nucleo;

// Ajustes de cada zona (pestaña Zonas, 5 dic 2026): se leen y se guardan en los .ini del servidor. Ver AjustesDeZona.
public sealed partial class Ordenes
{
    private AjustesDeZona? AjustesDeZonaActual() =>
        _rutas is null ? null : new AjustesDeZona(() => Path.Combine(Ajustes.CarpetaJuego, "Server"), _rutas.RespaldosIni, _bitacora,
            () => _servidor?.Progreso.Estado is { } e && e != "apagado");

    private object LeerAjustesDeZona(JsonElement? datos)
    {
        const string orden = "zonas.ajustes.leer";
        if (AjustesDeZonaActual() is not { } a) return new { orden, ok = false, frase = Tx.T("zonas.aj.err.sinAjustes") };
        var ficha = a.Leer(Entero(datos, "numero"));
        if (ficha is null) return new { orden, ok = false, frase = Tx.T("zonas.aj.err.noZona") };
        return new
        {
            orden,
            ok = true,
            numero = ficha.Zona,
            tipo = ficha.Tipo,
            archivoTipo = ficha.ArchivoTipo,
            zonasDelTipo = ficha.ZonasDelTipo,
            servidorEncendido = ficha.ServidorEncendido,
            valores = ficha.Valores.Select(v => new
            {
                id = v.Clave.Id,
                clave = v.Clave.Clave,
                max = v.Clave.Max,
                efectivo = v.Efectivo,
                origen = v.Origen.ToString().ToLowerInvariant(),
                propio = v.Propio,
                delTipo = v.DelTipo,
                propiasEnElTipo = v.PropiasEnElTipo,
            }),
        };
    }

    private object GuardarAjustesDeZona(JsonElement? datos)
    {
        const string orden = "zonas.ajustes.guardar";
        if (AjustesDeZonaActual() is not { } a) return new { orden, ok = false, frase = Tx.T("zonas.aj.err.sinAjustes") };
        var alcance = Propiedad(datos, "alcance") is { ValueKind: JsonValueKind.String } s ? s.GetString() ?? "" : "";
        var cambios = new Dictionary<string, int?>();
        if (Propiedad(datos, "valores") is { ValueKind: JsonValueKind.Object } obj)
            foreach (var p in obj.EnumerateObject())
            {
                if (p.Value.ValueKind == JsonValueKind.Null) cambios[p.Name] = null;
                else if (p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetInt32(out var n)) cambios[p.Name] = n;
                else return new { orden, ok = false, frase = Tx.T("zonas.aj.err.valor") };
            }
        var r = a.Guardar(Entero(datos, "numero"), alcance, cambios);
        return new { orden, ok = r.Ok, frase = r.Frase, cambio = r.Cambio };
    }
}
