using System.Text.Json;
using RunesOfMods.Nucleo.Juego;

namespace RunesOfMods.Nucleo;

// Pestaña «Personajes» (6 dic 2026): ver todos, elegir con cuál se juega, borrar y recuperar.
public sealed partial class Ordenes
{
    private (string Instancia, AdministrarPersonajes Admin)? _adminPersonajes;

    private bool ServidorEncendido() => _servidor?.Progreso.Estado is { } e && e != "apagado";

    private AdministrarPersonajes? AdminPersonajes()
    {
        if (_rutas is null) return null;
        var instancia = Ajustes.InstanciaSql;
        if (_adminPersonajes is not { } a || a.Instancia != instancia)
            _adminPersonajes = a = (instancia, new AdministrarPersonajes(_crearEscritor?.Invoke(instancia), _bitacora, _rutas.RespaldosBd, ServidorEncendido, _reloj));
        return a.Admin;
    }

    private async Task<object> PersonajesListaAsync(CancellationToken ct)
    {
        const string orden = "personajes.lista";
        try
        {
            var (_, _, zonas) = Conexion();
            var lector = Lector();
            var vigentes = await lector.PersonajesAsync(ct);
            var borrados = await lector.PersonajesAsync(ct, borrados: true);
            var nombres = new Dictionary<int, string>(await NombresSeguros(zonas, ct));
            foreach (var (z, n) in NombresDelServidor()) nombres[z] = n;
            object Ficha(Personaje x) => new
            {
                dbid = x.DBID,
                nombre = x.Nombre,
                cuenta = x.Cuenta,
                nivel = x.Nivel,
                nivelSub = x.NivelSub,
                clase = Nombres.Clase(x.Clase),
                claseSub = x.ClaseSub > 0 ? Nombres.Clase(x.ClaseSub) : null,
                raza = Nombres.Raza(x.Raza),
                zona = x.Zona,
                zonaNombre = nombres.TryGetValue(x.Zona, out var n) ? n : CatalogoZonas.Generico(x.Zona),
                esGM = x.EsGM,
                ultimaSalida = x.UltimaSalida?.ToLocalTime().ToString("yyyy-MM-ddTHH:mm:ss"),
            };
            var elegido = Ajustes.PersonajeDBID;
            return new
            {
                orden,
                ok = true,
                elegido = vigentes.Any(x => x.DBID == elegido) ? elegido : null,
                servidorEncendido = ServidorEncendido(),
                vigentes = vigentes.Select(Ficha),
                borrados = borrados.Select(Ficha),
            };
        }
        catch (Datos.ErrorBaseDeDatos e)
        {
            _bitacora.Error(orden, e.Frase, e.Detalle);
            return new { orden, ok = false, frase = e.Frase, apagada = e.Apagada };
        }
    }

    private async Task<object> PersonajeCambiarAsync(string orden, JsonElement? datos, CancellationToken ct)
    {
        if (AdminPersonajes() is not { } admin) return new { orden, ok = false, frase = Tx.T("tienda.err.sinTienda") };
        int dbid = Entero(datos, "dbid");
        var nombre = Propiedad(datos, "nombre") is { ValueKind: JsonValueKind.String } s ? s.GetString() ?? "" : "";
        if (nombre.Length is 0 or > 64) nombre = $"#{dbid}";
        if (orden == "personaje.borrar" && dbid == Ajustes.PersonajeDBID)
            return new { orden, ok = false, frase = Tx.T("personajes.err.elegido", ("nombre", nombre)) };
        var r = orden == "personaje.borrar" ? await admin.BorrarAsync(dbid, nombre, ct) : await admin.RecuperarAsync(dbid, nombre, ct);
        return new { orden, ok = r.Ok, frase = r.Frase };
    }
}
