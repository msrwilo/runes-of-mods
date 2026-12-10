using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.Win32;
using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Permisos;

namespace RunesOfMods.App;

/// <summary>
/// Lo que la preparación hace en Windows, ya como administrador: lee el registro y usa sc.exe.
/// Solo toca los dos servicios de ServiciosDelJuego.
/// </summary>
internal sealed class SistemaWindows : ISistemaServicios
{
    private static RegistryKey? Clave(string servicio) =>
        Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{servicio}");

    private static void Comprobar(string servicio)
    {
        if (!ServiciosDelJuego.Todos.Contains(servicio)) throw new InvalidOperationException($"Servicio no permitido: {servicio}");
    }

    public bool Existe(string servicio) { Comprobar(servicio); using var k = Clave(servicio); return k is not null; }

    public TipoInicio LeerInicio(string servicio)
    {
        Comprobar(servicio);
        using var k = Clave(servicio) ?? throw new InvalidOperationException($"No existe {servicio}");
        return ServiciosDelJuego.DesdeRegistro(k.GetValue("Start") is int s ? s : -1, k.GetValue("DelayedAutostart") is int d ? d : 0);
    }

    public string LeerSddl(string servicio)
    {
        Comprobar(servicio);
        var salida = Sc("sdshow", servicio);
        var sddl = salida.Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x.StartsWith("D:") || x.StartsWith("O:"));
        return sddl ?? throw new InvalidOperationException($"sc sdshow no devolvió permisos para {servicio}: {salida}");
    }

    public void PonerInicio(string servicio, TipoInicio inicio)
    {
        Comprobar(servicio);
        Sc("config", servicio, "start=", ServiciosDelJuego.ParaSc(inicio));
    }

    public void PonerSddl(string servicio, string sddl)
    {
        Comprobar(servicio);
        Sc("sdset", servicio, sddl);
    }

    private static string Sc(params string[] argumentos)
    {
        var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "sc.exe"))
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (var a in argumentos) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        var salida = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
        p.WaitForExit();
        if (p.ExitCode != 0) throw new InvalidOperationException($"sc {string.Join(' ', argumentos)} terminó con {p.ExitCode}: {salida.Trim()}");
        return salida;
    }
}

/// <summary>
/// Permiso del lado de la ventana (sin ser administrador): consulta, y para dar o deshacer
/// se vuelve a abrir a sí mismo como administrador una sola vez (Windows pide confirmación).
/// </summary>
internal sealed class PermisoWindows(Rutas rutas) : IPermisoServicios
{
    public const string Argumento = "--permiso";

    public bool TienePermiso() => ServiciosDelJuego.Todos.All(PuedeManejar);

    public IReadOnlyList<(string Nombre, TipoInicio Inicio)> Estado()
    {
        var s = new SistemaWindows();
        return ServiciosDelJuego.Todos.Select(n => (n, s.Existe(n) ? s.LeerInicio(n) : TipoInicio.Otro)).ToList();
    }

    public Task<ResultadoPermiso> DarAsync(CancellationToken ct = default) =>
        ComoAdministradorAsync(["dar", WindowsIdentity.GetCurrent().User!.Value], ct);

    public Task<ResultadoPermiso> DeshacerAsync(string respaldo, CancellationToken ct = default) =>
        ComoAdministradorAsync(["deshacer", respaldo], ct);

    private async Task<ResultadoPermiso> ComoAdministradorAsync(string[] argumentos, CancellationToken ct)
    {
        Directory.CreateDirectory(rutas.Respaldos);
        var resultado = Path.Combine(rutas.Respaldos, "ultimo-resultado.json");
        if (File.Exists(resultado)) File.Move(resultado, resultado + ".anterior", overwrite: true);

        var psi = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
        psi.ArgumentList.Add(Argumento);
        foreach (var a in argumentos) psi.ArgumentList.Add(a);
        psi.ArgumentList.Add(resultado);
        try
        {
            using var p = Process.Start(psi)!;
            await p.WaitForExitAsync(ct);
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223)   // el usuario dijo que no
        {
            return new(false, true, Tx.T("perm.noSeDio"));
        }
        try
        {
            return JsonSerializer.Deserialize<ResultadoPermiso>(await File.ReadAllTextAsync(resultado, ct))
                   ?? new(false, false, Tx.T("perm.noLlego"));
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            return new(false, false, Tx.T("perm.noLlego"), e.ToString());
        }
    }

    /// <summary>
    /// Lo que corre en la copia abierta como administrador. Solo acepta rutas dentro de datos\respaldos.
    /// Devuelve el código de salida.
    /// </summary>
    public static int Ejecutar(Rutas rutas, string[] args)
    {
        // args: --permiso dar <sid> <resultado>  |  --permiso deshacer <respaldo> <resultado>
        if (args.Length != 4) return 2;
        var resultado = Path.GetFullPath(args[3]);
        var carpeta = Path.GetFullPath(rutas.Respaldos) + Path.DirectorySeparatorChar;
        if (!resultado.StartsWith(carpeta, StringComparison.OrdinalIgnoreCase)) return 3;

        var bitacora = new Bitacora(rutas.Bitacora);
        var prep = new PreparacionServicios(new SistemaWindows(), new AlmacenRespaldos(rutas.Respaldos));
        ResultadoPermiso r;
        try
        {
            if (args[1] == "dar") r = prep.Dar(args[2]);
            else if (args[1] == "deshacer")
            {
                var respaldo = Path.GetFullPath(args[2]);
                r = respaldo.StartsWith(carpeta, StringComparison.OrdinalIgnoreCase)
                    ? prep.Deshacer(respaldo)
                    : new(false, false, Tx.T("perm.respaldoFuera"));
            }
            else return 2;
        }
        catch (Exception e)
        {
            r = new(false, false, Tx.T("perm.algoFallo"), e.ToString());
        }
        bitacora.Escribir(r.Ok ? Nivel.Info : Nivel.Error, $"permiso.{args[1]}.administrador", r.Frase, r.Detalle);
        File.WriteAllText(resultado, JsonSerializer.Serialize(r));
        return r.Ok ? 0 : 1;
    }

    // --- ¿Puedo encender y apagar sin ser administrador? (solo pregunta, no enciende nada) ---
    private const uint SC_MANAGER_CONNECT = 0x0001;
    private const uint SERVICE_QUERY_STATUS = 0x0004, SERVICE_START = 0x0010, SERVICE_STOP = 0x0020;

    private static bool PuedeManejar(string servicio)
    {
        IntPtr scm = OpenSCManager(null, null, SC_MANAGER_CONNECT);
        if (scm == IntPtr.Zero) return false;
        try
        {
            IntPtr s = OpenService(scm, servicio, SERVICE_QUERY_STATUS | SERVICE_START | SERVICE_STOP);
            if (s == IntPtr.Zero) return false;
            CloseServiceHandle(s);
            return true;
        }
        finally { CloseServiceHandle(scm); }
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenSCManager(string? machine, string? database, uint access);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenService(IntPtr scm, string name, uint access);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool CloseServiceHandle(IntPtr handle);
}

/// <summary>
/// Encender y apagar los dos servicios sin ser administrador, con el permiso que dio la preparación
/// (consultar estado, encender y detener). Solo los dos de ServiciosDelJuego.
/// </summary>
internal sealed class ServiciosEnWindows : RunesOfMods.Nucleo.Servidor.IServiciosWindows
{
    private const uint SC_MANAGER_CONNECT = 0x0001;
    private const uint SERVICE_QUERY_STATUS = 0x0004, SERVICE_START = 0x0010, SERVICE_STOP = 0x0020;
    private const uint SERVICE_CONTROL_STOP = 0x1;
    private const int ERROR_ACCESS_DENIED = 5, ERROR_SERVICE_DOES_NOT_EXIST = 1060,
        ERROR_SERVICE_ALREADY_RUNNING = 1056, ERROR_SERVICE_NOT_ACTIVE = 1062;

    public RunesOfMods.Nucleo.Servidor.EstadoServicioWin Estado(string servicio)
    {
        using var s = Abrir(servicio, SERVICE_QUERY_STATUS, permitirFalta: true);
        if (s is null) return RunesOfMods.Nucleo.Servidor.EstadoServicioWin.NoExiste;
        if (!QueryServiceStatus(s.Handle, out var st)) throw Error($"consultar {servicio}");
        return st.dwCurrentState switch
        {
            1 => RunesOfMods.Nucleo.Servidor.EstadoServicioWin.Detenido,
            2 => RunesOfMods.Nucleo.Servidor.EstadoServicioWin.Arrancando,
            3 => RunesOfMods.Nucleo.Servidor.EstadoServicioWin.Deteniendose,
            4 => RunesOfMods.Nucleo.Servidor.EstadoServicioWin.Corriendo,
            _ => RunesOfMods.Nucleo.Servidor.EstadoServicioWin.Otro,
        };
    }

    public void Encender(string servicio)
    {
        using var s = Abrir(servicio, SERVICE_START, permitirFalta: false)!;
        if (!StartService(s.Handle, 0, IntPtr.Zero) && Marshal.GetLastWin32Error() != ERROR_SERVICE_ALREADY_RUNNING)
            throw Error($"encender {servicio}");
    }

    public void Apagar(string servicio)
    {
        using var s = Abrir(servicio, SERVICE_STOP, permitirFalta: false)!;
        if (!ControlService(s.Handle, SERVICE_CONTROL_STOP, out _) && Marshal.GetLastWin32Error() != ERROR_SERVICE_NOT_ACTIVE)
            throw Error($"apagar {servicio}");
    }

    private static Asa? Abrir(string servicio, uint acceso, bool permitirFalta)
    {
        if (!ServiciosDelJuego.Todos.Contains(servicio)) throw new InvalidOperationException($"Servicio no permitido: {servicio}");
        IntPtr scm = OpenSCManager(null, null, SC_MANAGER_CONNECT);
        if (scm == IntPtr.Zero) throw Error("abrir el administrador de servicios");
        try
        {
            IntPtr h = OpenService(scm, servicio, acceso);
            if (h != IntPtr.Zero) return new Asa(h);
            int e = Marshal.GetLastWin32Error();
            if (e == ERROR_SERVICE_DOES_NOT_EXIST && permitirFalta) return null;
            throw Error($"abrir {servicio}", e);
        }
        finally { CloseServiceHandle(scm); }
    }

    private static Exception Error(string que, int? codigo = null)
    {
        int e = codigo ?? Marshal.GetLastWin32Error();
        var w = new Win32Exception(e);
        return e == ERROR_ACCESS_DENIED
            ? new UnauthorizedAccessException($"Windows negó el permiso al {que}: {w.Message}", w)
            : new IOException($"Windows no pudo {que} (error {e}): {w.Message}", w);
    }

    private sealed class Asa(IntPtr h) : IDisposable
    {
        public IntPtr Handle { get; } = h;
        public void Dispose() => CloseServiceHandle(Handle);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SERVICE_STATUS
    {
        public uint dwServiceType, dwCurrentState, dwControlsAccepted, dwWin32ExitCode, dwServiceSpecificExitCode, dwCheckPoint, dwWaitHint;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenSCManager(string? machine, string? database, uint access);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenService(IntPtr scm, string name, uint access);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool CloseServiceHandle(IntPtr handle);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool QueryServiceStatus(IntPtr service, out SERVICE_STATUS status);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool StartService(IntPtr service, int argc, IntPtr argv);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool ControlService(IntPtr service, uint control, out SERVICE_STATUS status);
}
