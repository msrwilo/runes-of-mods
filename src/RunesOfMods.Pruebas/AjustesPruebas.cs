using RunesOfMods.Nucleo;

namespace RunesOfMods.Pruebas;

public static class AjustesPruebas
{
    [Prueba]
    public static void SinArchivoDevuelveNulo() =>
        Afirmar.Nulo(new AlmacenAjustes(Path.Combine(Temporal.Carpeta(), "ajustes.json")).Cargar(), "Ajustes");

    [Prueba]
    public static void GuardaYLeeIgual()
    {
        var almacen = new AlmacenAjustes(Path.Combine(Temporal.Carpeta(), "datos", "ajustes.json"));
        var a = new Ajustes { PersonajeDBID = 42, MinutosZonaVacia = 30, ApagarAlCerrarJuego = false };
        almacen.Guardar(a);
        var leido = almacen.Cargar()!;
        Afirmar.Igual(42, leido.PersonajeDBID, "Personaje");
        Afirmar.Igual(30, leido.MinutosZonaVacia, "Minutos");
        Afirmar.Igual(false, leido.ApagarAlCerrarJuego, "Apagar");
        Afirmar.Igual("", leido.CarpetaJuego, "Carpeta (no se da por hecho ningún disco)");
        Afirmar.Cierto(File.ReadAllText(almacen.Archivo).Contains("\"personajeDBID\": 42"), "Nombres en camelCase como el esquema");
    }

    [Prueba]
    public static void CorrigeValoresRaros()
    {
        var a = new Ajustes { MinutosZonaVacia = 7, PersonajeDBID = -3, CarpetaJuego = "  " }.Normalizar();
        Afirmar.Igual(10, a.MinutosZonaVacia, "Minutos");
        Afirmar.Nulo(a.PersonajeDBID, "Personaje");
        Afirmar.Igual("", a.CarpetaJuego, "Carpeta");
    }

    [Prueba]
    public static void ArchivoDanadoSeApartaSinBorrar()
    {
        var carpeta = Temporal.Carpeta();
        var almacen = new AlmacenAjustes(Path.Combine(carpeta, "ajustes.json"));
        File.WriteAllText(almacen.Archivo, "{ esto no es json");
        Afirmar.Nulo(almacen.Cargar(), "Ajustes");
        Afirmar.Igual(1, Directory.GetFiles(carpeta, "*.danado").Length, "Archivo apartado");
    }
}
