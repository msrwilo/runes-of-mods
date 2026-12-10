using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Datos;
using RunesOfMods.Nucleo.Juego;

namespace RunesOfMods.Pruebas;

/// <summary>Pestaña Personajes (6 dic 2026): borrar y recuperar con respaldo previo, servidor apagado y SQL de la lista cerrada.</summary>
public static class PersonajesPruebas
{
    private static (AdministrarPersonajes A, EscritorFalso E, Bitacora B) Armar(bool encendido = false)
    {
        var dir = Temporal.Carpeta();
        var e = new EscritorFalso();
        var b = new Bitacora(Path.Combine(dir, "bitacora"));
        return (new AdministrarPersonajes(e, b, Path.Combine(dir, "bd"), () => encendido, () => new DateTime(2026, 12, 6, 9, 0, 0)), e, b);
    }

    [Prueba]
    public static void LasSentenciasSonDeLaListaCerradaYSoloTocanUnaFila()
    {
        foreach (var s in SentenciasPersonajes.Todas) EscrituraSegura.Validar(s);
        Afirmar.Cierto(SentenciasPersonajes.Borrar.Sql.Contains("WHERE DBID = @dbid AND IsDelete = 0"), "Borrar: una fila activa");
        Afirmar.Cierto(!SentenciasPersonajes.Borrar.Sql.Contains("DELETE"), "Nunca DELETE");
        Afirmar.Cierto(SentenciasPersonajes.Recuperar.Sql.Contains("DestroyTime = -1"), "Recuperar quita la cuenta atrás de borrado");
        Afirmar.Cierto(SentenciasPersonajes.Recuperar.Sql.Contains("o.RoleName = r.RoleName"), "Recuperar revisa que el nombre esté libre");
        bool rechaza;
        try { EscrituraSegura.Validar(SentenciasPersonajes.Borrar with { Sql = SentenciasPersonajes.Borrar.Sql + " OR 1=1" }); rechaza = false; }
        catch (InvalidOperationException) { rechaza = true; }
        Afirmar.Cierto(rechaza, "Un pedazo de más se rechaza");
    }

    [Prueba]
    public static async Task BorrarRespaldaPrimeroYAnota()
    {
        var (a, e, _) = Armar();
        var r = await a.BorrarAsync(5, "Esamorra");
        Afirmar.Cierto(r.Ok, "Borra");
        Afirmar.Igual("respaldo,escritura", string.Join(",", e.Orden), "Primero el respaldo");
        Afirmar.Cierto(e.Respaldos.Single().Contains("ROM_World-"), "Respaldo de ROM_World");
        Afirmar.Igual(5, (int)e.Escritas.Single().Parametros.Single().Valor!, "DBID como parámetro");
    }

    [Prueba]
    public static async Task ConElServidorEncendidoNoEscribe()
    {
        var (a, e, _) = Armar(encendido: true);
        Afirmar.Cierto(!(await a.BorrarAsync(5, "Esamorra")).Ok, "No borra");
        Afirmar.Igual(0, e.Orden.Count, "Ni respaldo ni escritura");
    }

    [Prueba]
    public static async Task SinRespaldoNoSeEscribe()
    {
        var (a, e, _) = Armar();
        e.FallaRespaldo = new IOException("disco");
        Afirmar.Cierto(!(await a.RecuperarAsync(5, "Esamorra")).Ok, "No recupera");
        Afirmar.Igual("respaldo", string.Join(",", e.Orden), "No llegó a escribir");
    }

    [Prueba]
    public static async Task SinFilasEsQueNoCambioNada()
    {
        var (a, e, _) = Armar();
        e.Responder = _ => [];
        var r = await a.RecuperarAsync(5, "Esamorra");
        Afirmar.Cierto(!r.Ok, "Nombre ocupado o ya activo");
    }
}
