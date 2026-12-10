using System.Diagnostics;
using System.Runtime.InteropServices;
using RunesOfMods.Nucleo.Servidor;

namespace RunesOfMods.App;

/// <summary>
/// Memoria de las zonas y de la PC (paso 7, V4). La de cada zona es su conjunto de trabajo actual,
/// leído con el pid que da el controlador: el 1210 del controlador solo da el pico (protocolo, GSMemUsage).
/// </summary>
internal sealed class MemoriaEnWindows : IMemoria
{
    public long? MegasDelProceso(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            return p.WorkingSet64 / (1024 * 1024);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null;   // ya se cerró
        }
    }

    public long? MegasLibres()
    {
        var estado = new EstadoMemoria { Largo = (uint)Marshal.SizeOf<EstadoMemoria>() };
        return GlobalMemoryStatusEx(ref estado) ? (long)(estado.Disponible / (1024 * 1024)) : null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct EstadoMemoria
    {
        public uint Largo;
        public uint Carga;
        public ulong Total;
        public ulong Disponible;
        public ulong PaginacionTotal;
        public ulong PaginacionDisponible;
        public ulong VirtualTotal;
        public ulong VirtualDisponible;
        public ulong VirtualExtendida;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref EstadoMemoria estado);
}
