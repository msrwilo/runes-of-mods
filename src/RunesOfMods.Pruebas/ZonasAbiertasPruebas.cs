using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Datos;
using RunesOfMods.Nucleo.Permisos;
using RunesOfMods.Nucleo.Servidor;

namespace RunesOfMods.Pruebas;

public sealed class MemoriaFalsa : IMemoria
{
    public long? Libres { get; set; } = 8000;
    public long? MegasDelProceso(int pid) => pid > 0 ? 1200 : null;
    public long? MegasLibres() => Libres;
}

/// <summary>Paso 7: pantalla de zonas, abrir y cerrar a mano, cierre de zonas vacías y memoria (V4).</summary>
public static class ZonasAbiertasPruebas
{
    private static readonly Tiempos Rapido = new()
    {
        Servicio = TimeSpan.FromSeconds(2), BaseDeDatos = TimeSpan.FromSeconds(2), Puerto = TimeSpan.FromSeconds(2),
        Grupo = TimeSpan.FromSeconds(2), Zona = TimeSpan.FromSeconds(2), Apagar = TimeSpan.FromSeconds(2),
        Sondeo = TimeSpan.FromMilliseconds(10), SinDato = TimeSpan.FromMilliseconds(200),
        PrimerEstado = TimeSpan.FromMilliseconds(300),
        VigilarZonas = TimeSpan.FromHours(1),          // las pruebas llaman RevisarZonasAsync a mano
        Minuto = TimeSpan.FromMilliseconds(100), MedirZona = TimeSpan.Zero,
    };

    /// <summary>Servidor encendido: base del mundo y zona 17 (índice 10) en línea, con pid.</summary>
    private static (ControlServidor C, ControladorFalso F, Bitacora B, MemoriaFalsa M, List<(string, string)> Avisos) Armar(int minutos = 10)
    {
        var s = new ServiciosFalsos();
        s.Estados[ServiciosDelJuego.BaseDeDatos] = EstadoServicioWin.Corriendo;
        s.Estados[ServiciosDelJuego.Controlador] = EstadoServicioWin.Corriendo;
        var procesos = XmlDePrueba.ComoControlador();
        for (int i = 0; i < 9; i++) procesos[i] = procesos[i] with { Estado = EstadoProceso.EnLinea, Pid = 100 + i };
        procesos[10] = procesos[10] with { Estado = EstadoProceso.EnLinea, Pid = 1010 };
        var f = new ControladorFalso(procesos);
        var bit = new Bitacora(Temporal.Carpeta());
        var m = new MemoriaFalsa();
        var c = new ControlServidor(s, _ => Task.FromResult<IControlador>(f), XmlDePrueba.Lista,
            _ => Task.FromResult(new ZonaDeInicio(17, "Zona diecisiete", "Heroe")), bit, Rapido,
            memoria: m, minutosZonaVacia: () => minutos);
        var avisos = new List<(string, string)>();
        c.AlAvisarZona += (t, fr) => { lock (avisos) avisos.Add((t, fr)); };
        return (c, f, bit, m, avisos);
    }

    private static async Task Hasta(Func<bool> condicion, string que)
    {
        var limite = DateTime.UtcNow.AddSeconds(5);
        while (!condicion())
        {
            if (DateTime.UtcNow > limite) throw new FalloDePrueba($"No pasó a tiempo: {que}");
            await Task.Delay(10);
        }
    }

    [Prueba]
    public static async Task LeeLasZonasAbiertasYLasDemas()
    {
        var (c, f, _, _, _) = Armar();
        f.PonerJugadores[10] = 1;
        var v = await c.ZonasAsync();
        Afirmar.Igual("encendido", v.Servidor, "Servidor encendido");
        Afirmar.Igual(1, v.Abiertas.Count, "Una zona abierta");
        var z = v.Abiertas[0];
        Afirmar.Igual(17, z.Numero, "Es la 17");
        Afirmar.Igual("Zona diecisiete", z.Nombre, "Nombre del XML, en español");
        Afirmar.Igual(EstadoZona.Abierta, z.Estado, "Abierta");
        Afirmar.Igual(1, z.Jugadores, "Un jugador");
        Afirmar.Igual(1200L, z.Megas, "Memoria por su pid");
        Afirmar.Igual("Candara/Zona", $"{z.Region}/{z.Grupo}", "Región y grupo del XML");
        // Todas: 1, 17, 111 y 162 (la 109 apunta a otro .ini y la 402 es del segundo mundo)
        Afirmar.Igual("1,17,111,162", string.Join(",", v.Todas.Select(x => x.Numero)), "Zonas para abrir");
    }

    [Prueba]
    public static async Task LasZonasTraenRegionYGrupoDelXmlEnElOrdenDelArchivo()
    {
        var s = new ServiciosFalsos();
        var c = new ControlServidor(s, _ => throw new ErrorControlador("no", "no", true), XmlDePrueba.Lista,
            _ => throw new ErrorBaseDeDatos("no", "no", true), new Bitacora(Temporal.Carpeta()), Rapido);
        var v = await c.ZonasAsync();
        // En el archivo: Inicio/Home (zona 1), Candara/Zona (17), Candara/Instancia Mundial (111), Gerador/Instancia (162). Los servicios y AtlasBG no son zonas del mundo.
        Afirmar.Igual("1,17,111,162", string.Join(",", v.Todas.Select(x => x.Numero)), "Zonas");
        Afirmar.Igual("Inicio/Home,Candara/Zona,Candara/Instancia Mundial,Gerador/Instancia",
            string.Join(",", v.Todas.Select(x => $"{x.Region}/{x.Grupo}")), "Región y grupo");
        Afirmar.Igual("0,1,2,3", string.Join(",", v.Todas.Select(x => x.OrdenGrupo)), "Orden del archivo");
    }

    [Prueba]
    public static async Task ConServidorApagadoNoHayZonas()
    {
        var s = new ServiciosFalsos();
        var c = new ControlServidor(s, _ => throw new ErrorControlador("no", "no", true), XmlDePrueba.Lista,
            _ => throw new ErrorBaseDeDatos("no", "no", true), new Bitacora(Temporal.Carpeta()), Rapido);
        var v = await c.ZonasAsync();
        Afirmar.Igual("apagado", v.Servidor, "Apagado");
        Afirmar.Igual(0, v.Abiertas.Count, "Sin zonas abiertas");
        Afirmar.Igual(4, v.Todas.Count, "Se puede buscar igual");
        var r = await c.AbrirZonaAsync(1);
        Afirmar.Cierto(!r.Ok && r.Frase.Contains("apagado"), r.Frase);
    }

    [Prueba]
    public static async Task AbreUnaSegundaZona()
    {
        var (c, f, _, _, avisos) = Armar();
        f.TardaListo = 150;
        var r = await c.AbrirZonaAsync(1);
        Afirmar.Cierto(r.Ok, r.Frase);
        Afirmar.Cierto(f.Ordenes.Contains("1200 9"), "1200 a la zona 1 (índice 9)");
        var v = await c.ZonasAsync();
        Afirmar.Igual(EstadoZona.Abriendo, v.Abiertas.Single(z => z.Numero == 1).Estado, "Se ve abriendo");
        await Hasta(() => avisos.Any(a => a.Item1 == "exito"), "aviso de zona abierta");
        v = await c.ZonasAsync();
        Afirmar.Igual(EstadoZona.Abierta, v.Abiertas.Single(z => z.Numero == 1).Estado, "Luego abierta");
        var otra = await c.AbrirZonaAsync(1);
        Afirmar.Cierto(otra.Ok && otra.Frase.Contains("ya está abierta"), otra.Frase);
        Afirmar.Igual(1, f.Ordenes.Count(o => o == "1200 9"), "No manda 1200 dos veces");
    }

    [Prueba]
    public static async Task SinMemoriaNoAbre()
    {
        var (c, f, _, m, _) = Armar();
        m.Libres = 500;
        var r = await c.AbrirZonaAsync(1);
        Afirmar.Cierto(!r.Ok && r.Frase.Contains("memoria"), r.Frase);
        Afirmar.Igual(0, f.Ordenes.Count, "Ninguna orden");
    }

    [Prueba]
    public static async Task ZonaQueNoEnciendeQuedaConSuFrase()
    {
        var (c, f, _, _, avisos) = Armar();
        f.Fallan.Add(9);
        await c.AbrirZonaAsync(1);
        await Hasta(() => avisos.Any(a => a.Item1 == "peligro"), "aviso de fallo");
        var z = (await c.ZonasAsync()).Abiertas.Single(x => x.Numero == 1);
        Afirmar.Igual(EstadoZona.Fallo, z.Estado, "Queda como fallo");
        Afirmar.Cierto(z.Frase!.Contains("no encendió"), z.Frase);
    }

    [Prueba]
    public static async Task CerrarConJugadoresPideConfirmar()
    {
        var (c, f, _, _, _) = Armar();
        f.PonerJugadores[10] = 2;
        var r = await c.CerrarZonaAsync(17, confirmado: false);
        Afirmar.Cierto(!r.Ok && r.PideConfirmar, "Pide confirmar");
        Afirmar.Cierto(r.Frase.Contains("2 jugadores"), r.Frase);
        Afirmar.Igual(0, f.Ordenes.Count, "No cerró");
        r = await c.CerrarZonaAsync(17, confirmado: true);
        Afirmar.Cierto(r.Ok, r.Frase);
        Afirmar.Cierto(f.Ordenes.Contains("1201 10"), "1201 a la 17");
    }

    [Prueba]
    public static async Task CerrarVaciaNoPregunta()
    {
        var (c, f, _, _, _) = Armar();
        f.PonerJugadores[10] = 0;
        var r = await c.CerrarZonaAsync(17, confirmado: false);
        Afirmar.Cierto(r.Ok && !r.PideConfirmar, r.Frase);
        Afirmar.Cierto(f.Ordenes.Contains("1201 10"), "Cerró");
    }

    /// <summary>La comprobación del plan: abrir otra zona, ir y volver; la vacía se cierra al cumplir su tiempo.</summary>
    [Prueba]
    public static async Task LaZonaVaciaSeCierraASuTiempo()
    {
        var (c, f, bit, _, avisos) = Armar(minutos: 3);   // 3 «minutos» de 100 ms
        f.TardaListo = 10;
        await c.AbrirZonaAsync(1);
        await Hasta(() => avisos.Any(a => a.Item1 == "exito"), "zona 1 abierta");
        f.PonerJugadores[9] = 1;  f.PonerJugadores[10] = 0;     // el jugador fue a la zona 1
        await c.RevisarZonasAsync();
        f.PonerJugadores[9] = 0;  f.PonerJugadores[10] = 1;     // y volvió a la 17
        await c.RevisarZonasAsync();
        var v = await c.ZonasAsync();
        Afirmar.Cierto(v.Abiertas.Single(z => z.Numero == 1).CierraEn is >= 1 and <= 3, "Dice en cuánto se cierra");
        Afirmar.Nulo(v.Abiertas.Single(z => z.Numero == 17).CierraEn, "La que tiene jugador no se cierra");
        await Task.Delay(150);
        await c.RevisarZonasAsync();
        Afirmar.Cierto(!f.Ordenes.Contains("1201 9"), "Todavía no (pasó la mitad)");
        await Task.Delay(200);
        await c.RevisarZonasAsync();
        Afirmar.Cierto(f.Ordenes.Contains("1201 9"), "Se cerró la zona 1");
        Afirmar.Cierto(!f.Ordenes.Contains("1201 10"), "La 17 sigue");
        Afirmar.Cierto(avisos.Any(a => a.Item2.Contains("sin jugadores")), "Avisó");
        Afirmar.Cierto(bit.Leer().Any(e => e.Accion == "zona.cerrar" && e.Frase.Contains("sin jugadores")), "Quedó en la bitácora");
    }

    [Prueba]
    public static async Task SiVuelveAlguienSeReiniciaLaCuenta()
    {
        var (c, f, _, _, _) = Armar(minutos: 3);
        f.TardaListo = 10;
        await c.AbrirZonaAsync(1);
        await Task.Delay(100);
        f.PonerJugadores[9] = 0; f.PonerJugadores[10] = 1;
        await c.RevisarZonasAsync();
        await Task.Delay(200);
        f.PonerJugadores[9] = 1;                 // alguien entra
        await c.RevisarZonasAsync();
        f.PonerJugadores[9] = 0;                 // y sale: la cuenta empieza otra vez
        await c.RevisarZonasAsync();
        await Task.Delay(200);
        await c.RevisarZonasAsync();
        Afirmar.Cierto(!f.Ordenes.Contains("1201 9"), "No se cerró: la cuenta volvió a empezar");
    }

    [Prueba]
    public static async Task LaUnicaZonaNoSeCierra()
    {
        var (c, f, _, _, _) = Armar(minutos: 1);
        f.PonerJugadores[10] = 0;
        await c.RevisarZonasAsync();
        await Task.Delay(150);
        await c.RevisarZonasAsync();
        Afirmar.Igual(0, f.Ordenes.Count, "La 17 es la única abierta: se queda");
    }

    [Prueba]
    public static async Task SinDatoDeJugadoresNoSeCierra()
    {
        var (c, f, _, _, _) = Armar(minutos: 1);
        f.TardaListo = 10;
        await c.AbrirZonaAsync(1);
        await Task.Delay(100);
        f.PonerJugadores[10] = 1;   // la 1 nunca dice cuántos tiene
        await c.RevisarZonasAsync();
        await Task.Delay(150);
        await c.RevisarZonasAsync();
        Afirmar.Cierto(!f.Ordenes.Contains("1201 9"), "Sin dato no se cuenta como vacía");
    }

    [Prueba]
    public static async Task ConCeroMinutosNuncaCierra()
    {
        var (c, f, _, _, _) = Armar(minutos: 0);
        f.TardaListo = 10;
        await c.AbrirZonaAsync(1);
        await Task.Delay(100);
        f.PonerJugadores[9] = 0; f.PonerJugadores[10] = 0;
        await c.RevisarZonasAsync();
        await Task.Delay(150);
        await c.RevisarZonasAsync();
        Afirmar.Cierto(!f.Ordenes.Any(o => o.StartsWith("1201")), "Nunca");
    }

    [Prueba]
    public static async Task AnotaMemoriaYJugadoresEnLaBitacora()
    {
        var (c, f, bit, _, _) = Armar();
        f.PonerJugadores[10] = 1;
        await c.RevisarZonasAsync();
        await c.RevisarZonasAsync();
        var ev = bit.Leer();
        Afirmar.Cierto(ev.Any(e => e.Accion == "zona.memoria" && e.Frase.Contains("1200 MB")), "V4: memoria de la zona");
        Afirmar.Igual(1, ev.Count(e => e.Accion == "zona.memoria"), "Una sola vez");
        Afirmar.Igual(1, ev.Count(e => e.Accion == "zona.jugadores"), "Jugadores solo cuando cambian");
    }

    [Prueba]
    public static async Task EncendidoConOtraZonaCuentaComoListo()
    {
        var (c, f, _, _, _) = Armar();
        f.TardaListo = 10;
        await c.AbrirZonaAsync(1);
        await Task.Delay(100);
        await c.CerrarZonaAsync(17, confirmado: true);
        await Task.Delay(100);
        var p = await c.ConsultarAsync();
        Afirmar.Igual("listo", p.Estado, $"Sigue encendido con la zona 1 ({p.Frase})");
    }
}

public static class ReintentoBasePruebas
{
    private sealed class BaseQueFalla(int veces, bool pasajero) : IBaseDeDatos
    {
        public int Llamadas;
        public Task<IReadOnlyList<Fila>> ConsultarAsync(string b, string sql, IReadOnlyList<Parametro> p, CancellationToken ct = default)
        {
            if (++Llamadas <= veces) throw new ErrorBaseDeDatos("La base de datos respondió con un error.", "SqlException 596: kill state", false, pasajero);
            return Task.FromResult<IReadOnlyList<Fila>>([]);
        }
    }

    [Prueba]
    public static async Task ReintentaElErrorPasajero()
    {
        var b = new BaseQueFalla(2, pasajero: true);
        var bit = new Bitacora(Temporal.Carpeta());
        await new BaseConReintento(b, bit, espera: TimeSpan.FromMilliseconds(5)).ConsultarAsync("ROM_World", "SELECT 1", []);
        Afirmar.Igual(3, b.Llamadas, "Al tercer intento contesta");
        Afirmar.Cierto(bit.Leer().Any(e => e.Accion == "base.reintento"), "Queda en la bitácora");
    }

    [Prueba]
    public static async Task NoReintentaMasDeTresVeces()
    {
        var b = new BaseQueFalla(5, pasajero: true);
        try
        {
            await new BaseConReintento(b, espera: TimeSpan.FromMilliseconds(5)).ConsultarAsync("ROM_World", "SELECT 1", []);
            throw new FalloDePrueba("Debió fallar");
        }
        catch (ErrorBaseDeDatos) { }
        Afirmar.Igual(3, b.Llamadas, "Tres intentos y se rinde");
    }

    [Prueba]
    public static async Task OtrosErroresNoSeReintentan()
    {
        var b = new BaseQueFalla(1, pasajero: false);
        try { await new BaseConReintento(b, espera: TimeSpan.FromMilliseconds(5)).ConsultarAsync("ROM_World", "SELECT 1", []); }
        catch (ErrorBaseDeDatos) { }
        Afirmar.Igual(1, b.Llamadas, "Un solo intento");
    }
}
