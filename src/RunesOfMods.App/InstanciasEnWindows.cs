using Microsoft.Win32;
using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Permisos;

namespace RunesOfMods.App;

/// <summary>Las instancias de SQL Server instaladas (registro de Windows) y cuál usar.</summary>
internal static class InstanciasEnWindows
{
    public static IReadOnlyList<string> Instaladas()
    {
        var nombres = new List<string>();
        foreach (var vista in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            using var raiz = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, vista);
            using var clave = raiz.OpenSubKey(@"SOFTWARE\Microsoft\Microsoft SQL Server\Instance Names\SQL");
            if (clave is not null) nombres.AddRange(clave.GetValueNames());
        }
        return nombres.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Al abrir (también la copia de administrador): elige la instancia y el servicio que se van a manejar.</summary>
    public static void Aplicar(AlmacenAjustes almacen)
    {
        var instaladas = Instaladas();
        InstanciasSql.PorOmision = InstanciasSql.Elegir(InstanciasSql.PorOmision, instaladas);
        if (almacen.Existe && almacen.Cargar() is { } a)
        {
            var elegida = InstanciasSql.Elegir(a.InstanciaSql, instaladas);
            if (elegida != a.InstanciaSql) almacen.Guardar(a with { InstanciaSql = elegida });
            ServiciosDelJuego.Usar(elegida);
        }
        else ServiciosDelJuego.Usar(InstanciasSql.PorOmision);
    }
}
