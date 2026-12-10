namespace RunesOfMods.Nucleo.Servidor;

/// <summary>
/// El juego (Resource\Client.exe) y Xpadder, vistos desde el lanzador. La implementación vive en la
/// aplicación (procesos de Windows); las pruebas usan una de mentira.
/// </summary>
public interface IJuego
{
    /// <summary>
    /// Procesos del juego que corren ahora, como «Client.exe (pid 1234)». Cuenta cualquier ejecutable
    /// de la carpeta Resource que sea del juego (Client, launcher…), no solo el que se abrió: así no
    /// importa si Client.exe lanza otro proceso y se cierra (V6 del TRD, sin verificar).
    /// </summary>
    IReadOnlyList<string> Procesos();

    /// <summary>Abre Client.exe con <see cref="ClienteDelJuego.Argumentos"/>. Lanza FileNotFoundException si no está en la carpeta.</summary>
    void Abrir();

    /// <summary>Le pide al juego que se cierre (como pulsar la X de su ventana). No lo mata.</summary>
    void Cerrar();

    /// <summary>Abre Xpadder si no está abierto ya. Devuelve true si lo abrió esta vez.</summary>
    bool AbrirXpadder();

    /// <summary>Cierra Xpadder solo si lo abrió Runes Of Mods.</summary>
    void CerrarXpadder();
}

/// <summary>Cómo se abre Client.exe.</summary>
public static class ClienteDelJuego
{
    /// <summary>
    /// Argumento con que el actualizador original abre el cliente (IspaniaUpdate\VersionCenter\ReadUpdateIni.cpp,
    /// VC_PlayGame). Sin él, Client.exe relanza launcher.exe, que pide version.txt a http://127.0.0.1/Download/
    /// y, sin XAMPP encendido, falla y el juego no abre (0.6.1).
    /// </summary>
    public const string Argumentos = "NoCheckVersion";
}
