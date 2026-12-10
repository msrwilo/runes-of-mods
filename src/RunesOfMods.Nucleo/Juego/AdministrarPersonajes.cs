using RunesOfMods.Nucleo.Datos;

namespace RunesOfMods.Nucleo.Juego;

public sealed record ResultadoPersonaje(bool Ok, string Frase);

/// <summary>
/// Pestaña «Personajes» (6 dic 2026): borrar y recuperar. Reglas: solo con el servidor apagado (el servidor guarda a los
/// personajes en memoria mientras corre), nunca el personaje con el que se juega, respaldo .bak de ROM_World antes de cada cambio
/// (si no se puede respaldar, no se escribe) y anotado en la bitácora. Crear cuentas y personajes es del chat 5 del plan.
/// </summary>
public sealed class AdministrarPersonajes(IEscritorBase? escritor, Bitacora bitacora, string carpetaRespaldos,
                                          Func<bool> servidorEncendido, Func<DateTime>? reloj = null)
{
    private readonly Func<DateTime> _reloj = reloj ?? (() => DateTime.Now);
    private readonly SemaphoreSlim _uno = new(1, 1);

    public Task<ResultadoPersonaje> BorrarAsync(int dbid, string nombre, CancellationToken ct = default) =>
        CambiarAsync(SentenciasPersonajes.Borrar, dbid, nombre, "personajes.ok.borrado", "personajes.log.borrado", "personajes.err.yaBorrado", ct);

    public Task<ResultadoPersonaje> RecuperarAsync(int dbid, string nombre, CancellationToken ct = default) =>
        CambiarAsync(SentenciasPersonajes.Recuperar, dbid, nombre, "personajes.ok.recuperado", "personajes.log.recuperado", "personajes.err.nombreOcupado", ct);

    private async Task<ResultadoPersonaje> CambiarAsync(SentenciaEscritura sentencia, int dbid, string nombre, string ok, string log, string sinCambio, CancellationToken ct)
    {
        if (dbid <= 0) return new(false, Tx.T("personajes.err.noEsta"));
        if (escritor is null) return new(false, Tx.T("tienda.err.sinEscritura"));
        if (servidorEncendido()) return new(false, Tx.T("personajes.err.servidorEncendido"));
        await _uno.WaitAsync(ct);
        try
        {
            var archivo = Path.Combine(carpetaRespaldos, $"{SentenciasPersonajes.Base}-{_reloj():yyyyMMdd-HHmmss}.bak");
            try
            {
                Directory.CreateDirectory(carpetaRespaldos);
                await escritor.RespaldarAsync(SentenciasPersonajes.Base, archivo, ct);
            }
            catch (Exception e) when (e is ErrorBaseDeDatos or IOException or UnauthorizedAccessException)
            {
                bitacora.Error(sentencia.Nombre, Tx.T("tienda.log.respaldoFallo"), $"{archivo}\n{(e is ErrorBaseDeDatos b ? b.Detalle : e.ToString())}");
                return new(false, Tx.T("tienda.err.respaldo"));
            }
            try
            {
                var filas = await escritor.EjecutarAsync(sentencia, [new("@dbid", dbid)], ct);
                if (filas.Count == 0) return new(false, Tx.T(sinCambio, ("nombre", nombre)));
                bitacora.Info(sentencia.Nombre, Tx.T(log, ("nombre", nombre)), $"DBID {dbid}; respaldo {archivo}");
                return new(true, Tx.T(ok, ("nombre", nombre)));
            }
            catch (ErrorBaseDeDatos e)
            {
                bitacora.Error(sentencia.Nombre, e.Frase, $"{e.Detalle}\nrespaldo {archivo}");
                return new(false, e.Apagada ? Tx.T("tienda.err.apagada") : e.Frase);
            }
        }
        finally { _uno.Release(); }
    }
}
