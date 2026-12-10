using RunesOfMods.Nucleo;

namespace RunesOfMods.Pruebas;

public static class BitacoraPruebas
{
    [Prueba]
    public static void EscribeUnArchivoPorMesYLeeLoUltimoPrimero()
    {
        var carpeta = Temporal.Carpeta();
        var hora = new DateTime(2026, 11, 21, 17, 2, 10);
        var b = new Bitacora(carpeta, () => hora);
        b.Info("zona.encender", "Se encendió la zona 2", zona: 2);
        hora = hora.AddMinutes(1);
        b.Error("base.probar", "La base de datos no respondió.", "detalle técnico");

        Afirmar.Cierto(File.Exists(Path.Combine(carpeta, "2026-11.jsonl")), "Archivo del mes");
        var renglones = File.ReadAllLines(Path.Combine(carpeta, "2026-11.jsonl"));
        Afirmar.Igual(2, renglones.Length, "Renglones");
        Afirmar.Cierto(renglones[0].Contains("\"nivel\":\"info\""), "Nivel en minúsculas");
        Afirmar.Cierto(renglones[0].Contains("\"hora\":\"2026-11-21T17:02:10\""), "Hora sin milisegundos");

        var leidos = b.Leer();
        Afirmar.Igual("base.probar", leidos[0].Accion, "Más reciente primero");
        Afirmar.Igual(2, leidos[1].Zona, "Zona");
    }
}
