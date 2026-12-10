using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Datos;
using RunesOfMods.Nucleo.Juego;
using RunesOfMods.Nucleo.Permisos;
using RunesOfMods.Nucleo.Servidor;

namespace RunesOfMods.Pruebas;

/// <summary>Juego de mentira: «abrir» pone un proceso, «cerrar» lo quita (si se deja).</summary>
public sealed class JuegoFalso : IJuego
{
    private readonly List<string> _procesos = [];
    private int _pid = 1000;
    public int Abiertos, Cerrados, XpadderAbiertos, XpadderCerrados;
    public bool NoExiste { get; set; }
    /// <summary>false = imita un juego que no hace caso a «cerrar».</summary>
    public bool ObedeceCerrar { get; set; } = true;
    public bool XpadderYaAbierto { get; set; }

    public IReadOnlyList<string> Procesos() { lock (_procesos) return _procesos.ToList(); }
    public void Abrir()
    {
        if (NoExiste) throw new FileNotFoundException("No existe", @"E:\Games\ROM\Resource\Client.exe");
        Abiertos++;
        Poner();
    }
    public void Poner(string nombre = "Client.exe") { lock (_procesos) _procesos.Add($"{nombre} (pid {++_pid})"); }
    public void Quitar() { lock (_procesos) _procesos.Clear(); }
    public void Cerrar() { Cerrados++; if (ObedeceCerrar) Quitar(); }
    public bool AbrirXpadder() { if (XpadderYaAbierto) return false; XpadderAbiertos++; return true; }
    public void CerrarXpadder() => XpadderCerrados++;
}

public static class JuegoPruebas
{
    private static readonly Tiempos Rapido = new()
    {
        Servicio = TimeSpan.FromSeconds(2), BaseDeDatos = TimeSpan.FromSeconds(2), Puerto = TimeSpan.FromSeconds(2),
        Grupo = TimeSpan.FromSeconds(2), Zona = TimeSpan.FromSeconds(2), Apagar = TimeSpan.FromSeconds(2),
        Sondeo = TimeSpan.FromMilliseconds(10), SinDato = TimeSpan.FromMilliseconds(200),
        PrimerEstado = TimeSpan.FromMilliseconds(300),
        AbrirJuego = TimeSpan.FromSeconds(1), VigilarJuego = TimeSpan.FromMilliseconds(10),
        JuegoCerrado = TimeSpan.FromMilliseconds(150), Gracia = TimeSpan.FromMilliseconds(400),
        CerrarJuego = TimeSpan.FromMilliseconds(300),
    };

    private sealed class Banco
    {
        public required ControlServidor C;
        public required ServiciosFalsos S;
        public required ControladorFalso F;
        public required JuegoFalso J;
        public List<string> Invitados = [];
        public bool InvitadosFalla;
        public OpcionesJuego Opciones = new(true, true);
        public readonly List<Progreso> Vistos = [];
    }

    private static Banco Armar()
    {
        var s = new ServiciosFalsos();
        var f = new ControladorFalso(XmlDePrueba.ComoControlador()) { TardaListo = 5 };
        var j = new JuegoFalso();
        Banco? b = null;
        var c = new ControlServidor(s,
            _ => s.Estado(ServiciosDelJuego.Controlador) == EstadoServicioWin.Corriendo
                ? Task.FromResult<IControlador>(f)
                : throw new ErrorControlador("El servidor del juego no contesta.", "puerto cerrado", sinConexion: true),
            XmlDePrueba.Lista,
            _ => s.Estado(ServiciosDelJuego.BaseDeDatos) == EstadoServicioWin.Corriendo
                ? Task.FromResult(new ZonaDeInicio(17, "Zona 17", "Heroe"))
                : throw new ErrorBaseDeDatos("La base de datos no está encendida.", "sin conexión", true),
            new Bitacora(Temporal.Carpeta()), Rapido,
            j,
            _ => b!.InvitadosFalla
                ? throw new ErrorBaseDeDatos("La base de datos no contesta.", "x", false)
                : Task.FromResult<IReadOnlyList<string>>(b.Invitados.ToList()),
            () => b!.Opciones);
        b = new Banco { C = c, S = s, F = f, J = j };
        c.AlCambiar += p => { lock (b.Vistos) b.Vistos.Add(p); };
        return b;
    }

    private static async Task Hasta(Func<bool> condicion, string que, int ms = 5000)
    {
        var limite = DateTime.UtcNow.AddMilliseconds(ms);
        while (!condicion())
        {
            if (DateTime.UtcNow > limite) throw new FalloDePrueba($"No pasó a tiempo: {que}");
            await Task.Delay(10);
        }
    }

    private static async Task<Banco> Jugando()
    {
        var b = Armar();
        Afirmar.Cierto(b.C.Jugar(), "Jugar arranca");
        await b.C.Esperar().WaitAsync(TimeSpan.FromSeconds(10));
        Afirmar.Igual("jugando", b.C.Progreso.Estado, $"Queda jugando ({b.C.Progreso.Frase})");
        return b;
    }

    [Prueba]
    public static async Task JugarEnciendeYAbreElJuego()
    {
        var b = await Jugando();
        try
        {
            Afirmar.Igual(1, b.J.Abiertos, "Abre Client.exe una vez");
            Afirmar.Igual(1, b.J.XpadderAbiertos, "Abre Xpadder (Ajustes en sí)");
            Afirmar.Igual("base,servidor,zona,juego", string.Join(",", b.C.Progreso.Pasos.Select(p => p.Clave)), "Cuatro pasos");
            Afirmar.Cierto(b.C.Progreso.Pasos.All(p => p.Estado == EstadoPaso.Listo), "Todos listos");
            Afirmar.Cierto(b.F.Ordenes.Contains("1200 10"), "Encendió la zona 17");
        }
        finally { b.C.DejarDeVigilar(); }
    }

    [Prueba]
    public static void ElClienteSeAbreSinElLanzador()
    {
        // Sin NoCheckVersion, Client.exe relanza launcher.exe y este necesita XAMPP (error 15 de Estado actual).
        Afirmar.Igual("NoCheckVersion", ClienteDelJuego.Argumentos, "Client.exe se abre con NoCheckVersion");
    }

    [Prueba]
    public static async Task JugarConElJuegoYaAbiertoNoLoAbreOtraVez()
    {
        var b = Armar();
        b.J.Poner();
        b.C.Jugar();
        await b.C.Esperar().WaitAsync(TimeSpan.FromSeconds(10));
        b.C.DejarDeVigilar();
        Afirmar.Igual("jugando", b.C.Progreso.Estado, "Jugando");
        Afirmar.Igual(0, b.J.Abiertos, "No abre un segundo Client.exe");
    }

    [Prueba]
    public static async Task AlCerrarElJuegoCuentaYApagaTodo()
    {
        var b = await Jugando();
        try
        {
            b.J.Quitar();
            await Hasta(() => b.C.Progreso.Cuenta is not null, "empieza la cuenta atrás");
            Afirmar.Igual("listo", b.C.Progreso.Estado, "Durante la cuenta: encendido");
            Afirmar.Igual(1, b.J.XpadderCerrados, "Cierra el Xpadder que abrió");
            await Hasta(() => b.C.Progreso.Estado == "apagado", "se apaga solo");
            Afirmar.Igual(EstadoServicioWin.Detenido, b.S.Estado(ServiciosDelJuego.Controlador), "Controlador apagado");
            Afirmar.Igual(EstadoServicioWin.Detenido, b.S.Estado(ServiciosDelJuego.BaseDeDatos), "Base de datos apagada");
            Afirmar.Cierto(b.F.Ordenes.Contains("1201 10"), "Apagó la zona");
            Afirmar.Cierto(b.Vistos.Any(v => v.Frase?.StartsWith("Apagando en") == true), "Avisó «Apagando en … s»");
        }
        finally { b.C.DejarDeVigilar(); }
    }

    [Prueba]
    public static async Task ConInvitadoNoApaga()
    {
        var b = await Jugando();
        try
        {
            b.Invitados.Add("Ana");
            b.J.Quitar();
            await Hasta(() => b.C.Progreso.Frase?.Contains("Ana") == true, "nombra a Ana");
            await Task.Delay(300);
            Afirmar.Igual("listo", b.C.Progreso.Estado, "Se queda encendido");
            Afirmar.Igual("Ana sigue en el juego. El servidor se queda encendido.", b.C.Progreso.Frase, "Frase");
            Afirmar.Cierto(!b.F.Ordenes.Any(o => o.StartsWith("1201")), "No manda ningún 1201");
        }
        finally { b.C.DejarDeVigilar(); }
    }

    [Prueba]
    public static async Task SiNoSePuedeSaberQuienEstaNoApaga()
    {
        var b = await Jugando();
        try
        {
            b.InvitadosFalla = true;
            b.J.Quitar();
            await Hasta(() => b.C.Progreso.Estado == "aviso", "queda en «Revisar»");
            Afirmar.Cierto(!b.F.Ordenes.Any(o => o.StartsWith("1201")), "No apaga a ciegas");
        }
        finally { b.C.DejarDeVigilar(); }
    }

    [Prueba]
    public static async Task DejarEncendidoCancelaLaCuenta()
    {
        var b = await Jugando();
        try
        {
            Afirmar.Cierto(!b.C.DejarEncendido(), "Sin cuenta atrás no hace nada");
            b.J.Quitar();
            await Hasta(() => b.C.Progreso.Cuenta is not null, "empieza la cuenta atrás");
            Afirmar.Cierto(b.C.DejarEncendido(), "Deja encendido");
            await Task.Delay(600);
            Afirmar.Igual("listo", b.C.Progreso.Estado, "Sigue encendido");
            Afirmar.Nulo(b.C.Progreso.Cuenta, "Sin cuenta");
            Afirmar.Cierto(!b.F.Ordenes.Any(o => o.StartsWith("1201")), "No apaga");
        }
        finally { b.C.DejarDeVigilar(); }
    }

    [Prueba]
    public static async Task VolverAEntrarCancelaLaCuenta()
    {
        var b = await Jugando();
        try
        {
            b.J.Quitar();
            await Hasta(() => b.C.Progreso.Cuenta is not null, "empieza la cuenta atrás");
            b.J.Poner();
            await Hasta(() => b.C.Progreso.Estado == "jugando", "vuelve a jugando");
            await Task.Delay(600);
            Afirmar.Igual("jugando", b.C.Progreso.Estado, "No se apaga");
            Afirmar.Cierto(!b.F.Ordenes.Any(o => o.StartsWith("1201")), "Ningún 1201");
            // Y al cerrarlo otra vez, vuelve a contar
            b.J.Quitar();
            await Hasta(() => b.C.Progreso.Estado == "apagado", "se apaga la segunda vez");
        }
        finally { b.C.DejarDeVigilar(); }
    }

    [Prueba]
    public static async Task UnRelanceCortoDeClientNoEsCerrar()
    {
        var b = await Jugando();
        try
        {
            // Client.exe se cierra y abre otro proceso enseguida (V6): menos de JuegoCerrado sin procesos
            b.J.Quitar();
            await Task.Delay(40);
            b.J.Poner("Client.exe");
            await Task.Delay(400);
            Afirmar.Igual("jugando", b.C.Progreso.Estado, "Sigue jugando");
            Afirmar.Nulo(b.C.Progreso.Cuenta, "Sin cuenta atrás");
        }
        finally { b.C.DejarDeVigilar(); }
    }

    [Prueba]
    public static async Task EncenderSinJugarNoApagaAlCerrar()
    {
        var b = Armar();
        try
        {
            b.C.Encender();
            await b.C.Esperar().WaitAsync(TimeSpan.FromSeconds(10));
            Afirmar.Igual("listo", b.C.Progreso.Estado, "Encendido");
            Afirmar.Igual(0, b.J.Abiertos, "No abre el juego");
            b.C.Vigilar();
            b.J.Poner();   // Wilo abre el juego a mano
            await Hasta(() => b.C.Progreso.Estado == "jugando", "lo ve abierto");
            b.J.Quitar();
            await Hasta(() => b.C.Progreso.Frase?.Contains("sin jugar") == true, "dice por qué no apaga");
            await Task.Delay(600);
            Afirmar.Igual("listo", b.C.Progreso.Estado, "Se queda encendido");
            Afirmar.Nulo(b.C.Progreso.Cuenta, "Sin cuenta atrás");
            Afirmar.Cierto(!b.F.Ordenes.Any(o => o.StartsWith("1201")), "Ningún 1201");
        }
        finally { b.C.DejarDeVigilar(); }
    }

    [Prueba]
    public static async Task AjusteEnNoNoApaga()
    {
        var b = await Jugando();
        try
        {
            b.Opciones = new(false, true);
            b.J.Quitar();
            await Hasta(() => b.C.Progreso.Frase?.Contains("Ajustes") == true, "dice que es por Ajustes");
            await Task.Delay(600);
            Afirmar.Igual("listo", b.C.Progreso.Estado, "Encendido");
            Afirmar.Cierto(!b.F.Ordenes.Any(o => o.StartsWith("1201")), "Ningún 1201");
        }
        finally { b.C.DejarDeVigilar(); }
    }

    [Prueba]
    public static async Task ApagarTodoCierraElJuegoPrimero()
    {
        var b = await Jugando();
        try
        {
            var antes = await b.C.AntesDeApagarAsync();
            Afirmar.Cierto(antes.JuegoAbierto, "La hoja sabe que el juego está abierto");
            Afirmar.Cierto(antes.SeSabe, "Pudo preguntar quién está");
            Afirmar.Cierto(b.C.ApagarTodo(), "Apaga");
            await b.C.Esperar().WaitAsync(TimeSpan.FromSeconds(10));
            Afirmar.Igual("apagado", b.C.Progreso.Estado, $"Apagado ({b.C.Progreso.Frase})");
            Afirmar.Igual(1, b.J.Cerrados, "Pidió cerrar el juego");
            Afirmar.Igual(1, b.J.XpadderCerrados, "Cerró Xpadder");
            await Task.Delay(300);
            Afirmar.Igual("apagado", b.C.Progreso.Estado, "La vigilancia no lo cambia después");
        }
        finally { b.C.DejarDeVigilar(); }
    }

    [Prueba]
    public static async Task ApagarTodoSigueAunqueElJuegoNoSeCierre()
    {
        var b = await Jugando();
        try
        {
            b.J.ObedeceCerrar = false;
            b.C.ApagarTodo();
            await b.C.Esperar().WaitAsync(TimeSpan.FromSeconds(10));
            Afirmar.Igual("apagado", b.C.Progreso.Estado, $"Apaga el servidor de todos modos ({b.C.Progreso.Frase})");
        }
        finally { b.C.DejarDeVigilar(); }
    }

    [Prueba]
    public static async Task SinElJuegoEnLaCarpetaLoDiceLlano()
    {
        var b = Armar();
        try
        {
            b.J.NoExiste = true;
            b.C.Jugar();
            await b.C.Esperar().WaitAsync(TimeSpan.FromSeconds(10));
            Afirmar.Igual("aviso", b.C.Progreso.Estado, "Revisar");
            Afirmar.Igual("No encontré el juego en la carpeta. Revísala en Ajustes.", b.C.Progreso.Frase, "Frase del flujo");
            Afirmar.Igual(EstadoPaso.Fallo, b.C.Progreso.Pasos.Single(p => p.Clave == "juego").Estado, "Falla el paso del juego");
        }
        finally { b.C.DejarDeVigilar(); }
    }

    [Prueba]
    public static void JuntarNombres()
    {
        Afirmar.Igual("Ana", ControlServidor.Juntar(["Ana"]), "Uno");
        Afirmar.Igual("Ana y Beto", ControlServidor.Juntar(["Ana", "Beto"]), "Dos");
        Afirmar.Igual("Ana, Beto y Caro", ControlServidor.Juntar(["Ana", "Beto", "Caro"]), "Tres");
    }

    [Prueba]
    public static void PuenteAceptaLasOrdenesDelJuego()
    {
        foreach (var x in new[] { "servidor.jugar", "servidor.dejarEncendido", "servidor.antesDeApagar" })
            Afirmar.Igual(x, Puente.Leer($$"""{"orden":"{{x}}"}""")?.Orden, x);
    }

    [Prueba]
    public static async Task InvitadosNoCuentaLaCuentaPropia()
    {
        var dir = Temporal.Carpeta();
        var almacen = new AlmacenAjustes(Path.Combine(dir, "ajustes.json"));
        almacen.Guardar(new Ajustes { PersonajeDBID = 7, Preparado = true });
        var bd = new BaseFalsa
        {
            Responder = (_, sql) => sql switch
            {
                LectorJuego.SqlPersonajes => [BaseFalsa.F(("DBID", 7), ("RoleName", "Heroe"), ("Account_ID", "wilo"), ("ZoneID", 17),
                    ("LV", 62), ("LV_Sub", 40), ("Voc", 1), ("Voc_Sub", 2), ("Race", 0), ("IsGM", true), ("IsEnterWorld", false), ("LogoutTime", 0))],
                LectorJuego.SqlCuentasConectadas => [BaseFalsa.F(("Account_ID", "WILO")), BaseFalsa.F(("Account_ID", "ana"))],
                LectorJuego.SqlPersonajesDentro => [BaseFalsa.F(("Account_ID", "ana"), ("RoleName", "Anita"), ("ZoneID", 2017))],
                _ => [],
            },
        };
        var s = new ServiciosFalsos();
        s.Estados[ServiciosDelJuego.BaseDeDatos] = EstadoServicioWin.Corriendo;
        var o = new Ordenes(almacen, new Bitacora(dir), _ => bd, servicios: s,
            conectar: _ => throw new ErrorControlador("x", "x", true), juego: new JuegoFalso());
        var r = await o.AtenderAsync(Puente.Leer("""{"orden":"servidor.antesDeApagar"}""")!);
        var texto = System.Text.Json.JsonSerializer.Serialize(r);
        Afirmar.Cierto(texto.Contains("\"invitados\":[\"Anita\"]"), $"Solo Anita, no la cuenta de Wilo: {texto}");
    }
}
