using RunesOfMods.Nucleo.Permisos;

namespace RunesOfMods.Pruebas;

public sealed class SistemaFalso : ISistemaServicios
{
    public Dictionary<string, (TipoInicio Inicio, string Sddl)> Servicios { get; } = new()
    {
        [ServiciosDelJuego.BaseDeDatos] = (TipoInicio.Automatico, "D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCLCSWLOCRRC;;;IU)S:(AU;FA;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;WD)"),
        [ServiciosDelJuego.Controlador] = (TipoInicio.AutomaticoRetrasado, "D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)"),
    };
    public string? FallarAlPonerSddlDe { get; set; }
    public List<string> Cambios { get; } = [];

    public bool Existe(string s) => Servicios.ContainsKey(s);
    public TipoInicio LeerInicio(string s) => Servicios[s].Inicio;
    public string LeerSddl(string s) => Servicios[s].Sddl;
    public void PonerInicio(string s, TipoInicio i) { Cambios.Add($"inicio {s} {i}"); Servicios[s] = (i, Servicios[s].Sddl); }
    public void PonerSddl(string s, string sddl)
    {
        if (s == FallarAlPonerSddlDe && sddl.Contains("S-1-5-21")) throw new InvalidOperationException("Acceso denegado");
        Cambios.Add($"sddl {s}");
        Servicios[s] = (Servicios[s].Inicio, sddl);
    }
}

public static class PermisoPruebas
{
    private const string Sid = "S-1-5-21-111-222-333-1001";

    [Prueba]
    public static void AgregaElPermisoAntesDeLaAuditoria()
    {
        var antes = "D:(A;;CCLCSWLOCRRC;;;IU)S:(AU;FA;RPWP;;;WD)";
        var despues = Sddl.AgregarPermiso(antes, Sid);
        Afirmar.Igual($"D:(A;;CCLCSWLOCRRC;;;IU)(A;;CCLCSWRPWPLOCRRC;;;{Sid})S:(AU;FA;RPWP;;;WD)", despues, "SDDL");
        Afirmar.Igual(despues, Sddl.AgregarPermiso(despues, Sid), "No lo repite");
        Afirmar.Cierto(Sddl.TienePermiso(despues, Sid), "Lo encuentra");
        Afirmar.Cierto(!Sddl.TienePermiso(antes, Sid), "No estaba");
        Afirmar.Cierto(!Sddl.TienePermiso(antes, "WD"), "La auditoría no cuenta como permiso");
    }

    [Prueba]
    public static void SinAuditoriaAgregaAlFinal() =>
        Afirmar.Igual($"D:P(A;;GA;;;SY)(A;;CCLCSWRPWPLOCRRC;;;{Sid})", Sddl.AgregarPermiso("D:P(A;;GA;;;SY)", Sid), "SDDL");

    [Prueba]
    public static void RechazaSidRaro()
    {
        bool rechazado = false;
        try { Sddl.AgregarPermiso("D:(A;;GA;;;SY)", "S-1-5-21)(A;;GA;;;WD"); } catch (ArgumentException) { rechazado = true; }
        Afirmar.Cierto(rechazado, "SID con paréntesis");
    }

    [Prueba]
    public static void DarRespaldaYLuegoCambia()
    {
        var sis = new SistemaFalso();
        var carpeta = Temporal.Carpeta();
        var r = new PreparacionServicios(sis, new AlmacenRespaldos(carpeta), () => new DateTime(2026, 11, 21)).Dar(Sid);

        Afirmar.Cierto(r.Ok, r.Frase + r.Detalle);
        Afirmar.Igual(Path.Combine(carpeta, "servicios-2026-11-21.json"), r.Respaldo, "Ruta del respaldo");
        var respaldo = AlmacenRespaldos.Leer(r.Respaldo!)!;
        Afirmar.Igual(TipoInicio.Automatico, respaldo.Servicios[0].Inicio, "Respaldo con el inicio original");
        Afirmar.Igual(TipoInicio.AutomaticoRetrasado, respaldo.Servicios[1].Inicio, "Retrasado se conserva");
        foreach (var s in ServiciosDelJuego.Todos)
        {
            Afirmar.Igual(TipoInicio.Manual, sis.Servicios[s].Inicio, $"{s} manual");
            Afirmar.Cierto(Sddl.TienePermiso(sis.Servicios[s].Sddl, Sid), $"{s} con permiso");
        }
    }

    [Prueba]
    public static void UnSegundoRespaldoNoPisaAlPrimero()
    {
        var carpeta = Temporal.Carpeta();
        var almacen = new AlmacenRespaldos(carpeta);
        new PreparacionServicios(new SistemaFalso(), almacen, () => new DateTime(2026, 11, 21)).Dar(Sid);
        var r2 = new PreparacionServicios(new SistemaFalso(), almacen, () => new DateTime(2026, 11, 21)).Dar(Sid);
        Afirmar.Igual(Path.Combine(carpeta, "servicios-2026-11-21-2.json"), r2.Respaldo, "Segundo");
        Afirmar.Igual(2, Directory.GetFiles(carpeta).Length, "Los dos quedan");
    }

    [Prueba]
    public static void SiFallaAMediasDejaTodoComoEstaba()
    {
        var sis = new SistemaFalso { FallarAlPonerSddlDe = ServiciosDelJuego.Controlador };
        var original = sis.Servicios.ToDictionary(x => x.Key, x => x.Value);
        var r = new PreparacionServicios(sis, new AlmacenRespaldos(Temporal.Carpeta())).Dar(Sid);
        Afirmar.Cierto(!r.Ok, "Falló");
        Afirmar.Cierto(r.Frase.Contains("como estaba"), r.Frase);
        foreach (var (s, v) in original) Afirmar.Igual(v, sis.Servicios[s], $"{s} restaurado");
    }

    [Prueba]
    public static void DeshacerVuelveAlRespaldo()
    {
        var sis = new SistemaFalso();
        var original = sis.Servicios.ToDictionary(x => x.Key, x => x.Value);
        var almacen = new AlmacenRespaldos(Temporal.Carpeta());
        var prep = new PreparacionServicios(sis, almacen);
        var dar = prep.Dar(Sid);
        var deshacer = prep.Deshacer(dar.Respaldo!);
        Afirmar.Cierto(deshacer.Ok, deshacer.Frase);
        foreach (var (s, v) in original) Afirmar.Igual(v, sis.Servicios[s], $"{s} como antes");
        Afirmar.Igual(almacen.MasAntiguo(), dar.Respaldo, "Más antiguo");
    }

    [Prueba]
    public static void SinServicioNoTocaNada()
    {
        var sis = new SistemaFalso();
        sis.Servicios.Remove(ServiciosDelJuego.Controlador);
        var carpeta = Temporal.Carpeta();
        var r = new PreparacionServicios(sis, new AlmacenRespaldos(carpeta)).Dar(Sid);
        Afirmar.Cierto(!r.Ok, "Falló");
        Afirmar.Igual(0, sis.Cambios.Count, "Sin cambios");
        Afirmar.Igual(0, Directory.GetFiles(carpeta).Length, "Sin respaldo");
    }

    [Prueba]
    public static void TiposDeInicio()
    {
        Afirmar.Igual(TipoInicio.Automatico, ServiciosDelJuego.DesdeRegistro(2, 0), "2");
        Afirmar.Igual(TipoInicio.AutomaticoRetrasado, ServiciosDelJuego.DesdeRegistro(2, 1), "2 retrasado");
        Afirmar.Igual(TipoInicio.Manual, ServiciosDelJuego.DesdeRegistro(3, 0), "3");
        Afirmar.Igual("delayed-auto", ServiciosDelJuego.ParaSc(TipoInicio.AutomaticoRetrasado), "sc");
    }
}

public sealed class PermisoFalso(ResultadoPermiso resultado) : IPermisoServicios
{
    public bool Dado { get; private set; }
    public bool TienePermiso() => Dado;
    public IReadOnlyList<(string Nombre, TipoInicio Inicio)> Estado() => [(ServiciosDelJuego.BaseDeDatos, TipoInicio.Automatico)];
    public Task<ResultadoPermiso> DarAsync(CancellationToken ct = default) { Dado = resultado.Ok; return Task.FromResult(resultado); }
    public Task<ResultadoPermiso> DeshacerAsync(string respaldo, CancellationToken ct = default) { Dado = false; return Task.FromResult(resultado); }
}

public static class OrdenesPermisoPruebas
{
    private static (RunesOfMods.Nucleo.Ordenes, RunesOfMods.Nucleo.AlmacenAjustes, string) Armar(ResultadoPermiso r)
    {
        var c = Temporal.Carpeta();
        var almacen = new RunesOfMods.Nucleo.AlmacenAjustes(Path.Combine(c, "ajustes.json"));
        var o = new RunesOfMods.Nucleo.Ordenes(almacen, new RunesOfMods.Nucleo.Bitacora(Path.Combine(c, "b")), _ => new BaseFalsa(), null,
            new PermisoFalso(r), new AlmacenRespaldos(Path.Combine(c, "respaldos")));
        return (o, almacen, c);
    }

    private static System.Text.Json.JsonElement J(object? o) => System.Text.Json.JsonSerializer.SerializeToElement(o);

    [Prueba]
    public static async Task DarMarcaPreparado()
    {
        var (o, almacen, _) = Armar(new ResultadoPermiso(true, false, "Listo"));
        var r = J(await o.AtenderAsync(RunesOfMods.Nucleo.Puente.Leer("""{"orden":"permiso.dar"}""")!));
        Afirmar.Igual(true, r.GetProperty("ok").GetBoolean(), "ok");
        Afirmar.Igual(true, almacen.Cargar()!.Preparado, "Preparado");
    }

    [Prueba]
    public static async Task CanceladoNoMarca()
    {
        var (o, almacen, _) = Armar(new ResultadoPermiso(false, true, "Cancelado"));
        var r = J(await o.AtenderAsync(RunesOfMods.Nucleo.Puente.Leer("""{"orden":"permiso.dar"}""")!));
        Afirmar.Igual(true, r.GetProperty("cancelado").GetBoolean(), "cancelado");
        Afirmar.Cierto(almacen.Cargar()?.Preparado != true, "No preparado");
    }

    [Prueba]
    public static async Task DeshacerSinRespaldoNoHaceNada()
    {
        var (o, _, _) = Armar(new ResultadoPermiso(true, false, "Listo"));
        var r = J(await o.AtenderAsync(RunesOfMods.Nucleo.Puente.Leer("""{"orden":"permiso.deshacer"}""")!));
        Afirmar.Igual(false, r.GetProperty("ok").GetBoolean(), "Sin respaldo");
    }
}
