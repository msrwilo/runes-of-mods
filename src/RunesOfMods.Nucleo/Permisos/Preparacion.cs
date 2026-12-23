namespace RunesOfMods.Nucleo.Permisos;

/// <summary>Lo mínimo de Windows que toca la preparación. En la aplicación lo hacen el registro y sc.exe.</summary>
public interface ISistemaServicios
{
    bool Existe(string servicio);
    TipoInicio LeerInicio(string servicio);
    string LeerSddl(string servicio);
    void PonerInicio(string servicio, TipoInicio inicio);
    void PonerSddl(string servicio, string sddl);
}

/// <summary>
/// La preparación del paso 3 (TRD, Permisos), ya con permisos de administrador:
/// 1) anota cómo estaban los dos servicios y comprueba el respaldo; 2) los pasa a inicio manual;
/// 3) le da a la cuenta de Wilo permiso de encenderlos y apagarlos. Si algo falla a medias, deja todo como estaba.
/// </summary>
public sealed class PreparacionServicios(ISistemaServicios sistema, AlmacenRespaldos respaldos, Func<DateTime>? reloj = null)
{
    private readonly Func<DateTime> _reloj = reloj ?? (() => DateTime.Now);

    public ResultadoPermiso Dar(string sid)
    {
        if (!Sddl.EsSidValido(sid)) return new(false, false, Tx.T("perm.sinCuenta"), $"SID: {sid}");

        foreach (var s in ServiciosDelJuego.Todos)
            if (!sistema.Existe(s))
                return new(false, false, Tx.T("srv.servicioNoExiste", ("nombre", ServiciosDelJuego.Nombre(s).ToLowerInvariant())), $"Missing service {s}");

        // 1. Respaldo, antes de tocar nada
        RespaldoServicios respaldo;
        string ruta;
        try
        {
            respaldo = new RespaldoServicios(1, _reloj(), sid,
                ServiciosDelJuego.Todos.Select(s => new EstadoServicio(s, sistema.LeerInicio(s), sistema.LeerSddl(s))).ToList());
            ruta = respaldos.Guardar(respaldo);
        }
        catch (Exception e)
        {
            return new(false, false, Tx.T("perm.noGuardoEquipo"), e.ToString());
        }

        // 2 y 3. Inicio manual y permiso
        try
        {
            foreach (var s in respaldo.Servicios)
            {
                sistema.PonerInicio(s.Nombre, TipoInicio.Manual);
                sistema.PonerSddl(s.Nombre, Sddl.AgregarPermiso(s.Sddl, sid));
            }
            return new(true, false, Tx.T("perm.listoDado"), Respaldo: ruta);
        }
        catch (Exception e)
        {
            var vuelta = Restaurar(respaldo);
            return new(false, false,
                Tx.T(vuelta is null ? "perm.noDio" : "perm.noDioNoVolvio"),
                e + (vuelta is null ? "" : "\n\nWhile restoring: " + vuelta), ruta);
        }
    }

    public ResultadoPermiso Deshacer(string rutaRespaldo)
    {
        var r = AlmacenRespaldos.Leer(rutaRespaldo);
        if (r is null || r.Servicios.Count == 0)
            return new(false, false, Tx.T("ord.sinRespaldo"), rutaRespaldo);
        var error = Restaurar(r);
        return error is null
            ? new(true, false, Tx.T("perm.listoDeshecho"), Respaldo: rutaRespaldo)
            : new(false, false, Tx.T("perm.noTodoVolvio"), error, rutaRespaldo);
    }

    /// <summary>Devuelve null si todo se restauró; si no, el detalle de lo que falló. Intenta todos aunque uno falle.</summary>
    private string? Restaurar(RespaldoServicios r)
    {
        var errores = new List<string>();
        foreach (var s in r.Servicios)
        {
            try { sistema.PonerSddl(s.Nombre, s.Sddl); } catch (Exception e) { errores.Add($"{s.Nombre} (permissions): {e.Message}"); }
            try { sistema.PonerInicio(s.Nombre, s.Inicio); } catch (Exception e) { errores.Add($"{s.Nombre} (startup): {e.Message}"); }
        }
        return errores.Count == 0 ? null : string.Join("\n", errores);
    }
}
