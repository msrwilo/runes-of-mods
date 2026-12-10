using System.Text.RegularExpressions;

namespace RunesOfMods.Nucleo.Permisos;

/// <summary>
/// Cambios al descriptor de permisos de un servicio (texto SDDL, el de «sc sdshow»).
/// Solo se agrega un renglón: la cuenta de Wilo puede consultar, encender y apagar ese servicio.
/// </summary>
public static partial class Sddl
{
    /// <summary>
    /// CC consultar configuración · LC consultar estado · SW ver dependientes · RP encender ·
    /// WP apagar · LO interrogar · CR control propio · RC leer permisos. Es el permiso que Windows
    /// da a los usuarios interactivos (CCLCSWLOCRRC) más encender y apagar (RPWP).
    /// </summary>
    public const string Derechos = "CCLCSWRPWPLOCRRC";

    public static string Renglon(string sid) => $"(A;;{Derechos};;;{sid})";

    public static bool EsSidValido(string sid) => SidValido().IsMatch(sid);

    /// <summary>Agrega el renglón al final de la lista de permisos (D:), antes de la auditoría (S:). Si ya está, no cambia nada.</summary>
    public static string AgregarPermiso(string sddl, string sid)
    {
        if (!EsSidValido(sid)) throw new ArgumentException($"SID no válido: {sid}");
        var texto = sddl.Trim();
        int d = texto.IndexOf("D:", StringComparison.Ordinal);
        if (d < 0) throw new FormatException("El descriptor no trae lista de permisos (D:).");
        if (TienePermiso(texto, sid)) return texto;

        int s = texto.IndexOf("S:", d, StringComparison.Ordinal);
        int fin = s < 0 ? texto.Length : s;
        return texto[..fin] + Renglon(sid) + texto[fin..];
    }

    /// <summary>¿Hay un renglón «permitir» para ese SID con encender y apagar?</summary>
    public static bool TienePermiso(string sddl, string sid)
    {
        int d = sddl.IndexOf("D:", StringComparison.Ordinal);
        if (d < 0) return false;
        int s = sddl.IndexOf("S:", d, StringComparison.Ordinal);
        var dacl = s < 0 ? sddl[d..] : sddl[d..s];
        foreach (Match m in Ace().Matches(dacl))
        {
            var partes = m.Groups[1].Value.Split(';');
            if (partes.Length >= 6 && partes[0] == "A" && string.Equals(partes[5], sid, StringComparison.OrdinalIgnoreCase)
                && partes[2].Contains("RP") && partes[2].Contains("WP"))
                return true;
        }
        return false;
    }

    [GeneratedRegex(@"^S-1-\d+(-\d+)+$")]
    private static partial Regex SidValido();

    [GeneratedRegex(@"\(([^()]*)\)")]
    private static partial Regex Ace();
}
