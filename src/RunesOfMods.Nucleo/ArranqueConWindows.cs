namespace RunesOfMods.Nucleo;

/// <summary>Dónde se anota que Runes Of Mods abra con Windows. En la app es la llave Run del usuario (sin administrador).</summary>
public interface IRegistroArranque
{
    /// <summary>El comando anotado, o null si no está.</summary>
    string? Leer();
    void Poner(string comando);
    void Quitar();
}

/// <summary>
/// Abrir Runes Of Mods al encender la PC, escondido en la bandeja (decisión de Wilo del 23 nov 2026).
/// Se sincroniza al guardar Ajustes y al abrir la app: si la carpeta cambió de lugar, el comando se corrige solo.
/// </summary>
public sealed class ArranqueConWindows(IRegistroArranque registro, string ejecutable)
{
    /// <summary>Argumento con el que Windows abre la app: sin ventana, solo el icono de la bandeja.</summary>
    public const string ArgumentoBandeja = "--bandeja";

    public string Comando => $"\"{ejecutable}\" {ArgumentoBandeja}";

    /// <summary>Deja el registro como pide el ajuste. Devuelve true si cambió algo.</summary>
    public bool Sincronizar(bool abrirConWindows)
    {
        var actual = registro.Leer();
        if (abrirConWindows)
        {
            if (string.Equals(actual, Comando, StringComparison.OrdinalIgnoreCase)) return false;
            registro.Poner(Comando);
            return true;
        }
        if (actual is null) return false;
        registro.Quitar();
        return true;
    }
}
