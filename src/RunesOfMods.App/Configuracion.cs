namespace RunesOfMods.App;

/// <summary>Valores fijos que no son ajustes del usuario.</summary>
internal static class Configuracion
{
    /// <summary>
    /// Columna de StringDB con los nombres en español. Null = se usan los nombres en inglés
    /// de ZoneObjectDB. Se fija con el resultado de 3_nombres_de_zona.bat (paso 2b-3).
    /// </summary>
    public const string? ColumnaEspanol = null;
}
