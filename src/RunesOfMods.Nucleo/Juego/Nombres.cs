namespace RunesOfMods.Nucleo.Juego;

/// <summary>
/// Nombres de clases y razas por su número en RoleData (las frases están en los archivos de idioma: clase.N y raza.N).
/// Sin verificar contra los textos del juego: se tomaron de la versión en español publicada
/// del juego. Si un número no está, se muestra «Clase N».
/// </summary>
public static class Nombres
{
    public static string Clase(int voc) => Buscar($"clase.{voc}", "clase.desconocida", voc);
    public static string Raza(int race) => Buscar($"raza.{race}", "raza.desconocida", race);

    // Si el número no tiene nombre en el idioma, Textos devuelve la clave tal cual: eso avisa que falta.
    private static string Buscar(string clave, string general, int numero)
    {
        var texto = Tx.T(clave);
        return texto == clave ? Tx.T(general, ("n", numero)) : texto;
    }
}
