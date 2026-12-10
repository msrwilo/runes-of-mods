using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using RunesOfMods.Nucleo.Servidor;

namespace RunesOfMods.App;

/// <summary>
/// El juego y Xpadder como procesos de Windows (paso 6). La carpeta del juego se lee de Ajustes cada vez.
/// </summary>
internal sealed class JuegoEnWindows(Func<string> carpetaJuego) : IJuego
{
    /// <summary>
    /// Ejecutables del juego en Resource: Client.exe, el lanzador y el actualizador. Se cuentan todos por si
    /// Client.exe abre otro proceso y se cierra (V6, sin verificar). Solo cuentan si están en la carpeta Resource:
    /// otro programa que se llame «Client» no confunde al lanzador.
    /// </summary>
    private static readonly string[] Nombres = ["Client", "launcher", "Runes of Magic", "ClientUpdate"];
    private static readonly string[] NombresXpadder = ["Xpadder [5.7]", "Xpadder"];
    private readonly Lock _cerrojo = new();
    private Process? _xpadder;

    private string Resource => Path.GetFullPath(Path.Combine(carpetaJuego(), "Resource"));

    public IReadOnlyList<string> Procesos() =>
        DelJuego().Select(x => { var t = $"{Path.GetFileName(x.Ruta)} (pid {x.P.Id})"; x.P.Dispose(); return t; }).ToList();

    private List<(Process P, string Ruta)> DelJuego()
    {
        var carpeta = Resource.TrimEnd('\\') + "\\";
        var lista = new List<(Process, string)>();
        foreach (var nombre in Nombres)
            foreach (var p in Process.GetProcessesByName(nombre))
            {
                var ruta = Ruta(p.Id);
                if (ruta is not null && ruta.StartsWith(carpeta, StringComparison.OrdinalIgnoreCase)) lista.Add((p, ruta));
                else p.Dispose();
            }
        return lista;
    }

    public void Abrir()
    {
        var exe = Path.Combine(Resource, "Client.exe");
        if (!File.Exists(exe)) throw new FileNotFoundException("No está Client.exe en la carpeta del juego.", exe);
        // Como lo abre el actualizador original al terminar (VC_PlayGame): Client.exe con NoCheckVersion y la carpeta
        // Resource como carpeta de trabajo. Así no relanza launcher.exe, no pide version.txt a 127.0.0.1 y no hace
        // falta XAMPP. Client.exe sigue leyendo RuneDev.ini de su carpeta (servidor 127.0.0.1:21002).
        using var _ = Process.Start(new ProcessStartInfo(exe, ClienteDelJuego.Argumentos) { WorkingDirectory = Resource, UseShellExecute = true });
    }

    public void Cerrar()
    {
        foreach (var (p, _) in DelJuego())
            using (p) p.CloseMainWindow();
    }

    public bool AbrirXpadder()
    {
        foreach (var n in NombresXpadder)
        {
            var abiertos = Process.GetProcessesByName(n);
            bool hay = abiertos.Length > 0;
            foreach (var p in abiertos) p.Dispose();
            if (hay) return false;
        }
        var carpeta = Path.Combine(Resource, "Xpadder_v5.6");
        var exe = Path.Combine(carpeta, "Xpadder [5.7].exe");
        if (!File.Exists(exe)) throw new FileNotFoundException("No está Xpadder en la carpeta del juego.", exe);
        var nuevo = Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = carpeta, UseShellExecute = true });
        lock (_cerrojo) { _xpadder?.Dispose(); _xpadder = nuevo; }
        return nuevo is not null;
    }

    public void CerrarXpadder()
    {
        Process? p;
        lock (_cerrojo) { p = _xpadder; _xpadder = null; }
        if (p is null) return;
        using (p)
        {
            if (p.HasExited) return;
            p.CloseMainWindow();
            if (!p.WaitForExit(3000)) p.Kill();
        }
    }

    /// <summary>Ruta completa del ejecutable. Sirve con procesos de 32 y 64 bits sin pedir permisos de administrador.</summary>
    private static string? Ruta(int pid)
    {
        var h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            var texto = new StringBuilder(1024);
            int largo = texto.Capacity;
            return QueryFullProcessImageName(h, 0, texto, ref largo) ? texto.ToString(0, largo) : null;
        }
        finally { CloseHandle(h); }
    }

    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint acceso, bool heredar, int pid);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(IntPtr proceso, int banderas, StringBuilder nombre, ref int largo);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
}
