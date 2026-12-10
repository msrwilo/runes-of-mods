using System.Text.Json;
using RunesOfMods.Nucleo;

namespace RunesOfMods.Pruebas;

/// <summary>Paso 9, tanda B: abrir con Windows (la llave Run se cambia por un registro falso).</summary>
public static class ArranquePruebas
{
    private sealed class RegistroFalso : IRegistroArranque
    {
        public string? Valor;
        public int Escrituras;
        public bool Negar;
        public string? Leer() => Valor;
        public void Poner(string comando) { if (Negar) throw new UnauthorizedAccessException("no"); Valor = comando; Escrituras++; }
        public void Quitar() { if (Negar) throw new UnauthorizedAccessException("no"); Valor = null; Escrituras++; }
    }

    private const string Exe = @"E:\Games\ROM\RunesOfMods\app\RunesOfMods.exe";

    [Prueba]
    public static void PoneElComandoConLaBandeja()
    {
        var r = new RegistroFalso();
        var a = new ArranqueConWindows(r, Exe);
        Afirmar.Igual(true, a.Sincronizar(true), "Cambió");
        Afirmar.Igual($"\"{Exe}\" --bandeja", r.Valor, "Comando entre comillas y con --bandeja");
        Afirmar.Igual(false, a.Sincronizar(true), "La segunda vez no escribe");
        Afirmar.Igual(1, r.Escrituras, "Una sola escritura");
    }

    [Prueba]
    public static void CorrigeSiLaCarpetaCambio()
    {
        var r = new RegistroFalso { Valor = "\"D:\\viejo\\RunesOfMods.exe\" --bandeja" };
        Afirmar.Igual(true, new ArranqueConWindows(r, Exe).Sincronizar(true), "Cambió");
        Afirmar.Cierto(r.Valor!.Contains(Exe), "Ruta nueva");
    }

    [Prueba]
    public static void QuitaSoloSiEstaba()
    {
        var r = new RegistroFalso();
        var a = new ArranqueConWindows(r, Exe);
        Afirmar.Igual(false, a.Sincronizar(false), "No estaba: nada que hacer");
        r.Valor = "algo";
        Afirmar.Igual(true, a.Sincronizar(false), "Estaba: se quita");
        Afirmar.Nulo(r.Valor, "Quitado");
    }

    private static (Ordenes, AlmacenAjustes, RegistroFalso, Bitacora) Crear(Ajustes inicial)
    {
        var carpeta = Temporal.Carpeta();
        var almacen = new AlmacenAjustes(Path.Combine(carpeta, "ajustes.json"));
        almacen.Guardar(inicial);
        var bitacora = new Bitacora(Path.Combine(carpeta, "bitacora"));
        var r = new RegistroFalso();
        return (new Ordenes(almacen, bitacora, _ => new BaseFalsa(), arranque: new ArranqueConWindows(r, Exe)), almacen, r, bitacora);
    }

    private static JsonElement Guardar(Ordenes o, string datos) =>
        JsonSerializer.SerializeToElement(o.AtenderAsync(Puente.Leer($$"""{"orden":"ajustes.guardar","datos":{{datos}}}""")!).GetAwaiter().GetResult());

    [Prueba]
    public static void GuardarAjustesEscribeElArranque()
    {
        var (o, almacen, r, _) = Crear(new Ajustes());
        Afirmar.Igual(true, Guardar(o, """{"abrirConWindows":true}""").GetProperty("ok").GetBoolean(), "ok");
        Afirmar.Igual(true, almacen.Cargar()!.AbrirConWindows, "Ajuste guardado");
        Afirmar.Cierto(r.Valor is not null, "Registro escrito");
        Guardar(o, """{"abrirConWindows":false}""");
        Afirmar.Nulo(r.Valor, "Registro quitado");
    }

    [Prueba]
    public static void SiWindowsNoDejaNoGuarda()
    {
        var (o, almacen, r, bitacora) = Crear(new Ajustes());
        r.Negar = true;
        Afirmar.Igual(false, Guardar(o, """{"abrirConWindows":true,"minutosZonaVacia":5}""").GetProperty("ok").GetBoolean(), "No ok");
        Afirmar.Igual(false, almacen.Cargar()!.AbrirConWindows, "No se guardó");
        Afirmar.Igual(10, almacen.Cargar()!.MinutosZonaVacia, "Tampoco lo demás");
        Afirmar.Igual("windows.arranque", bitacora.Leer()[0].Accion, "Quedó en la bitácora");
    }

    [Prueba]
    public static void AlAbrirLaAppCorrigeElRegistro()
    {
        var (o, _, r, bitacora) = Crear(new Ajustes { AbrirConWindows = true });
        r.Valor = "\"D:\\viejo\\RunesOfMods.exe\" --bandeja";
        o.SincronizarArranque();
        Afirmar.Cierto(r.Valor!.Contains(Exe), "Corregido");
        Afirmar.Igual("windows.arranque", bitacora.Leer()[0].Accion, "Anotado");
    }
}
