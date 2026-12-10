using Microsoft.Win32;
using RunesOfMods.Nucleo;

namespace RunesOfMods.App;

/// <summary>
/// Arranque con Windows en HKCU\Software\Microsoft\Windows\CurrentVersion\Run (solo este usuario; no pide
/// permiso de administrador). Windows también lo muestra en Administrador de tareas → Aplicaciones de inicio.
/// </summary>
internal sealed class RegistroArranque : IRegistroArranque
{
    private const string Llave = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Valor = "RunesOfMods";

    public string? Leer()
    {
        using var llave = Registry.CurrentUser.OpenSubKey(Llave);
        return llave?.GetValue(Valor) as string;
    }

    public void Poner(string comando)
    {
        using var llave = Registry.CurrentUser.CreateSubKey(Llave);
        llave.SetValue(Valor, comando, RegistryValueKind.String);
    }

    public void Quitar()
    {
        using var llave = Registry.CurrentUser.OpenSubKey(Llave, writable: true);
        llave?.DeleteValue(Valor, throwOnMissingValue: false);
    }
}
