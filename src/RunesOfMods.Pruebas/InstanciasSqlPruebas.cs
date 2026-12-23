using RunesOfMods.Nucleo.Permisos;

namespace RunesOfMods.Pruebas;

/// <summary>Cualquier nombre de instancia de SQL Server (23 dic 2026: a otra persona se le llamaba MSSQLSERVER).</summary>
public static class InstanciasSqlPruebas
{
    [Prueba]
    public static void ElServicioSaleDelNombreDeLaInstancia()
    {
        Afirmar.Igual("MSSQL$SQLEXPRESS", InstanciasSql.Servicio(@".\SQLEXPRESS"));
        Afirmar.Igual("MSSQLSERVER", InstanciasSql.Servicio("."));
        Afirmar.Igual("MSSQLSERVER", InstanciasSql.Servicio("localhost,1433"));
        Afirmar.Igual("MSSQLSERVER", InstanciasSql.Servicio(@".\MSSQLSERVER"));
        Afirmar.Igual("MSSQL$JUEGO", InstanciasSql.Servicio(@"127.0.0.1\juego,1433"));
    }

    [Prueba]
    public static void SeEligeUnaInstanciaQueSiEsteInstalada()
    {
        Afirmar.Igual(@".\SQLEXPRESS", InstanciasSql.Elegir(@".\SQLEXPRESS", ["MSSQLSERVER", "SQLEXPRESS"]));
        Afirmar.Igual(".", InstanciasSql.Elegir(@".\SQLEXPRESS", ["MSSQLSERVER"]));
        Afirmar.Igual(@".\ROM", InstanciasSql.Elegir(@".\SQLEXPRESS", ["ROM"]));
        Afirmar.Igual(@".\SQLEXPRESS", InstanciasSql.Elegir(@".\SQLEXPRESS", []), "Sin ninguna, se deja la configurada");
    }
}
