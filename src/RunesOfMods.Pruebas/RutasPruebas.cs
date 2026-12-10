using RunesOfMods.Nucleo;

namespace RunesOfMods.Pruebas;

public static class RutasPruebas
{
    [Prueba]
    public static void EncuentraLaRaizSubiendoDesdeApp()
    {
        var raiz = Directory.CreateTempSubdirectory("rom-").FullName;
        File.WriteAllText(Path.Combine(raiz, Rutas.Marcador), "");
        var app = Directory.CreateDirectory(Path.Combine(raiz, "app", "sub")).FullName;

        var rutas = Rutas.Buscar(app);

        Afirmar.Igual(raiz, rutas.Raiz, "Raíz");
        Afirmar.Igual(Path.Combine(raiz, "datos"), rutas.Datos, "Datos");
    }

    [Prueba]
    public static void SinMarcadorUsaLaCarpetaDeInicio()
    {
        var inicio = Directory.CreateTempSubdirectory("rom-").FullName;
        Afirmar.Igual(inicio, Rutas.Buscar(inicio).Raiz, "Raíz");
    }
}
