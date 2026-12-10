namespace RunesOfMods.Nucleo.Juego;

/// <summary>Un renglón de la pantalla Conexiones.</summary>
public sealed record Conectado(string Cuenta, string? Personaje, int? Zona, DateTime Desde, bool Aproximado, bool Tuya);

/// <summary>
/// Arma la lista de Conexiones (paso 9, tanda B) a partir de lo que dice la base. Sin acceso a nada:
/// todo llega por parámetro, para poder probarlo.
/// </summary>
public static class Conectados
{
    /// <param name="conexiones">Cuentas con IsLogin = 1 y su personaje, si ya entró al mundo.</param>
    /// <param name="entradas">Última entrada de cada cuenta (PlayerAccount.LastLoginTime).</param>
    /// <param name="propia">Cuenta del personaje elegido en Ajustes (la de Wilo), si se sabe.</param>
    /// <param name="vistas">Cuándo vio Runes Of Mods conectada cada cuenta por primera vez. Se actualiza aquí.</param>
    /// <param name="ahora">Hora actual (hora local de la PC).</param>
    public static IReadOnlyList<Conectado> Armar(IReadOnlyList<Conexion> conexiones, IReadOnlyDictionary<string, DateTime> entradas,
        string? propia, Dictionary<string, DateTime> vistas, DateTime ahora)
    {
        // Las que ya no están conectadas se olvidan: si vuelven a entrar, cuentan desde la nueva vez.
        foreach (var cuenta in vistas.Keys.Where(k => !conexiones.Any(c => Igual(c.Cuenta, k))).ToList())
            vistas.Remove(cuenta);

        var lista = new List<Conectado>();
        foreach (var c in conexiones)
        {
            if (!vistas.TryGetValue(c.Cuenta, out var vista)) vistas[c.Cuenta] = vista = ahora;
            // La base manda si su hora es creíble (no está en el futuro). Si no, la hora en que se vio, marcada.
            bool deLaBase = entradas.TryGetValue(c.Cuenta, out var entro) && entro <= ahora.AddMinutes(1);
            lista.Add(new(c.Cuenta, c.Personaje, c.Zona, deLaBase ? entro : vista, !deLaBase, propia is not null && Igual(c.Cuenta, propia)));
        }
        // Tú primero; luego quien ya está en el mundo, por nombre; al final quien sigue eligiendo personaje.
        return lista.OrderByDescending(x => x.Tuya)
                    .ThenBy(x => x.Personaje is null)
                    .ThenBy(x => x.Personaje ?? x.Cuenta, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
    }

    private static bool Igual(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
