using System.Reflection;

namespace RunesOfMods.Nucleo;

/// <summary>Nombre y versión de la aplicación, para la ventana y la bitácora.</summary>
public static class InfoAplicacion
{
    public const string Nombre = "Runes Of Mods";

    public static string Version =>
        typeof(InfoAplicacion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion.Split('+')[0] ?? "0.0.0";
}
