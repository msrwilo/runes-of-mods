namespace RunesOfMods.Nucleo.Permisos;

/// <summary>
/// La instancia de SQL Server puede llamarse de cualquier forma: «.\SQLEXPRESS», la de por omisión («.»,
/// servicio MSSQLSERVER) u otra con nombre. De aquí sale qué servicio de Windows hay que encender.
/// </summary>
public static class InstanciasSql
{
    /// <summary>Nombre de la instancia por omisión, como lo anota Windows.</summary>
    public const string SinNombre = "MSSQLSERVER";
    public const string Express = "SQLEXPRESS";

    /// <summary>La que se usa cuando los ajustes no dicen otra. Program.cs la pone según lo instalado.</summary>
    public static string PorOmision { get; set; } = @".\SQLEXPRESS";

    /// <summary>«.\SQLEXPRESS» → SQLEXPRESS; «.», «localhost» o «(local)» → MSSQLSERVER. El puerto («,1433») no cuenta.</summary>
    public static string Nombre(string instancia)
    {
        var texto = (instancia ?? "").Split(',')[0].Trim().TrimEnd('\\');
        int corte = texto.LastIndexOf('\\');
        return corte < 0 ? SinNombre : texto[(corte + 1)..].ToUpperInvariant();
    }

    public static string Servicio(string instancia)
    {
        var nombre = Nombre(instancia);
        return nombre == SinNombre ? SinNombre : "MSSQL$" + nombre;
    }

    /// <summary>Cómo se escribe para conectarse a una instancia instalada en esta PC.</summary>
    public static string Cadena(string nombre) =>
        nombre.Equals(SinNombre, StringComparison.OrdinalIgnoreCase) ? "." : @".\" + nombre.ToUpperInvariant();

    /// <summary>
    /// La configurada, si está instalada. Si no, la primera que haya: Express, la de por omisión o cualquiera.
    /// Sin ninguna instalada se deja la configurada (la preparación dirá que falta el servicio).
    /// </summary>
    public static string Elegir(string configurada, IReadOnlyList<string> instaladas)
    {
        bool Hay(string n) => instaladas.Any(i => i.Equals(n, StringComparison.OrdinalIgnoreCase));
        if (instaladas.Count == 0 || Hay(Nombre(configurada))) return configurada;
        return Cadena(Hay(Express) ? Express : Hay(SinNombre) ? SinNombre : instaladas[0]);
    }
}
