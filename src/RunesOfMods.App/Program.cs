using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Permisos;

namespace RunesOfMods.App;

internal static class Program
{
    private const string NombreUnica = @"Local\RunesOfMods.Unica";
    /// <summary>Señal con la que una segunda copia le pide a la primera que muestre su ventana.</summary>
    private const string NombreMostrar = @"Local\RunesOfMods.Mostrar";

    [STAThread]
    private static int Main(string[] args)
    {
        var rutas = Rutas.Buscar(AppContext.BaseDirectory);
        rutas.CrearCarpetas();

        // La primera vez, la ventana abre en el idioma de Windows.
        var idiomas = Path.Combine(AppContext.BaseDirectory, "interfaz", "idiomas");
        Ajustes.IdiomaPorOmision = Textos.DeWindows(idiomas, System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

        // Qué instancia de SQL hay en esta PC: de ella sale el nombre del servicio que se enciende.
        InstanciasEnWindows.Aplicar(new AlmacenAjustes(rutas.ArchivoAjustes));

        // Copia abierta como administrador solo para la preparación (paso 3): hace su trabajo y se cierra sin ventana.
        if (args.Length > 0 && args[0] == PermisoWindows.Argumento)
            return PermisoWindows.Ejecutar(rutas, args);

        // Abierta por Windows al encender la PC (paso 9, tanda B): solo el icono de la bandeja, sin ventana.
        bool escondida = args.Contains(ArranqueConWindows.ArgumentoBandeja, StringComparer.OrdinalIgnoreCase);

        // Una sola copia abierta a la vez. Si ya hay una y esta la abrió una persona (doble clic),
        // se le pide a la primera que muestre su ventana. Si la abrió Windows, no hace nada.
        using var unica = new Mutex(true, NombreUnica, out bool esLaPrimera);
        using var mostrar = new EventWaitHandle(false, EventResetMode.AutoReset, NombreMostrar);
        if (!esLaPrimera)
        {
            if (!escondida) mostrar.Set();
            return 0;
        }

        ApplicationConfiguration.Initialize();

        var bitacora = new Bitacora(rutas.Bitacora);
        var almacen = new AlmacenAjustes(rutas.ArchivoAjustes);
        // Textos por idioma: los mismos archivos que usa la ventana (interfaz\idiomas\*.json).
        var textos = new Textos(Path.Combine(AppContext.BaseDirectory, "interfaz", "idiomas"), almacen.CargarOInicial().Idioma);
        Textos.Actual = textos;
        var ordenes = new Ordenes(almacen, bitacora,
            instancia => new BaseSqlServer(instancia), Configuracion.ColumnaEspanol,
            new PermisoWindows(rutas), new AlmacenRespaldos(rutas.Respaldos),
            new ServiciosEnWindows(),
            juego: new JuegoEnWindows(() => almacen.CargarOInicial().CarpetaJuego),
            memoria: new MemoriaEnWindows(),
            archivoNovedades: Path.Combine(rutas.Raiz, "NOVEDADES.md"),
            textos: textos,
            arranque: new ArranqueConWindows(new RegistroArranque(), Application.ExecutablePath),
            crearEscritor: instancia => new EscritorSqlServer(instancia), rutas: rutas,
            instanciasSql: InstanciasEnWindows.Instaladas);
        bitacora.Info("app.abrir", escondida
            ? Tx.T("app.log.abrioConWindows", ("version", InfoAplicacion.Version))
            : Tx.T("app.log.abrio", ("version", InfoAplicacion.Version)));
        ordenes.SincronizarArranque();

        using var ventana = new VentanaPrincipal(rutas, ordenes, bitacora);
        using var bandeja = new Bandeja(ventana, ordenes, textos);
        // Sin ajustes (primera vez) se muestra aunque venga de Windows: la preparación necesita la ventana.
        if (escondida && almacen.Existe) ventana.ArrancarEscondida();
        else ventana.Show();

        // La segunda copia avisa con la señal; se atiende en el hilo de la ventana.
        var espera = ThreadPool.RegisterWaitForSingleObject(mostrar, (_, _) =>
        {
            if (ventana.IsHandleCreated && !ventana.IsDisposed) ventana.BeginInvoke(() => ventana.Mostrar());
        }, null, Timeout.Infinite, executeOnlyOnce: false);

        // M7: las festividades en «Por fecha» se ajustan al reloj de la PC al abrir y cada hora.
        using var relojFestividades = new System.Threading.Timer(_ =>
        {
            try
            {
                var (cambios, encendido) = ordenes.RevisarFestividades();
                if (cambios.Count > 0 && ventana.IsHandleCreated && !ventana.IsDisposed)
                    ventana.BeginInvoke(() => bandeja.AvisarFestividades(cambios, encendido));
            }
            catch (Exception e)
            {
                bitacora.Aviso("festividades.fecha", Tx.T("festi.err.revision"), e.ToString());
            }
        }, null, TimeSpan.FromSeconds(20), TimeSpan.FromHours(1));

        // Paso 6: mirar cada segundo si el juego está abierto (para apagar al cerrarlo).
        // Paso 7: cada 15 s, las zonas vacías y la memoria de cada zona.
        ordenes.Servidor?.Vigilar();
        Application.Run();
        espera.Unregister(null);
        ordenes.Servidor?.DejarDeVigilar();
        return 0;
    }
}
