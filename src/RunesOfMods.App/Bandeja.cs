using System.Text.Json;
using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Servidor;

namespace RunesOfMods.App;

/// <summary>
/// Icono en la bandeja (flujo, «Bandeja»). Clic izquierdo abre la ventana en Inicio. Clic derecho: Jugar,
/// Encender sin jugar, Apagar todo, Abrir y Salir; solo se ven las que tocan al estado (paso 9, tanda B).
/// Todos los textos salen de interfaz\idiomas (Textos) y cambian al cambiar el idioma.
/// </summary>
internal sealed class Bandeja : IDisposable
{
    private readonly NotifyIcon _icono;
    private readonly VentanaPrincipal _ventana;
    private readonly Ordenes _ordenes;
    private readonly Textos _textos;
    private readonly ToolStripMenuItem _jugar, _encender, _apagar, _abrir, _salir;
    private string _estado = "apagado";
    private Progreso? _anterior;

    public Bandeja(VentanaPrincipal ventana, Ordenes ordenes, Textos textos)
    {
        _ventana = ventana;
        _ordenes = ordenes;
        _textos = textos;
        // Punto del icono según el estado (flujo, «Estados del juego»): gris, verde o ámbar.
        if (ordenes.Servidor is { } servidor)
        {
            servidor.AlCambiar += p => EnLaVentana(() => AlCambiar(p));
            // Paso 8: la zona que pide el juego al cruzar se avisa aunque la ventana esté escondida (se está jugando).
            servidor.AlAvisarPedido += (tipo, frase) => EnLaVentana(() => Notificar(T("bandeja.cambioZona"), frase,
                tipo is "aviso" or "peligro" ? ToolTipIcon.Warning : ToolTipIcon.Info));
        }

        _jugar = new ToolStripMenuItem("", null, async (_, _) => await PedirAsync("servidor.jugar"));
        _encender = new ToolStripMenuItem("", null, async (_, _) => await PedirAsync("servidor.encender"));
        // «Apagar todo» no apaga directo: abre la ventana con la hoja de confirmación.
        _apagar = new ToolStripMenuItem("", null, (_, _) => { _ventana.Mostrar(); _ventana.EnviarALaInterfaz(new { orden = "bandeja.apagar" }); });
        _abrir = new ToolStripMenuItem("", null, (_, _) => AbrirEnInicio());
        _salir = new ToolStripMenuItem("", null, (_, _) => Salir());
        _abrir.Font = new Font(_abrir.Font, FontStyle.Bold);   // lo que hace el clic izquierdo

        var menu = new ContextMenuStrip();
        menu.Items.AddRange(new ToolStripItem[] { _jugar, _encender, _apagar, new ToolStripSeparator(), _abrir, new ToolStripSeparator(), _salir });
        menu.Opening += (_, _) => AjustarMenu();

        _icono = new NotifyIcon
        {
            Icon = IconoBandeja.Dibujar(Colores.Apagado),
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icono.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) AbrirEnInicio(); };
        _icono.BalloonTipClicked += (_, _) => AbrirEnInicio();

        Rotular();
        _textos.AlCambiar += () => EnLaVentana(Rotular);
    }

    private string T(string clave, params (string, object?)[] valores) => _textos.T(clave, valores);

    private void EnLaVentana(Action a)
    {
        if (_ventana.IsHandleCreated && !_ventana.IsDisposed) _ventana.BeginInvoke(a);
    }

    /// <summary>Pone los textos del idioma elegido (al abrir y al cambiar de idioma).</summary>
    private void Rotular()
    {
        _jugar.Text = T("bandeja.jugar");
        _encender.Text = T("bandeja.encender");
        _apagar.Text = T("bandeja.apagar");
        _abrir.Text = T("bandeja.abrir");
        _salir.Text = T("bandeja.salir");
        _icono.Text = Recortar(T($"bandeja.estado.{_estado}"));
    }

    /// <summary>Solo se ven las acciones que tocan al estado (las mismas reglas que los botones de Inicio).</summary>
    private void AjustarMenu()
    {
        bool preparado = _ordenes.Ajustes.Preparado && _ordenes.Servidor is not null;
        _jugar.Visible = preparado && _estado is "apagado" or "listo";
        _encender.Visible = preparado && _estado is "apagado";
        _apagar.Visible = _ordenes.Servidor is not null && _estado is "listo" or "jugando" or "aviso";
        // Separador de arriba: solo si hay alguna acción del juego visible.
        _icono.ContextMenuStrip!.Items[3].Visible = _jugar.Visible || _encender.Visible || _apagar.Visible;
    }

    /// <summary>Jugar o encender desde la bandeja sin abrir la ventana. Si no se puede, lo dice en una notificación.</summary>
    private async Task PedirAsync(string orden)
    {
        try
        {
            var r = await _ordenes.AtenderAsync(new Puente.Peticion(orden, null));
            if (r is null) return;
            var json = JsonSerializer.SerializeToElement(r);
            if (json.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.False)
            {
                var frase = json.TryGetProperty("frase", out var f) ? f.GetString() : null;
                Notificar(T("bandeja.noSePudo"), frase ?? T("bandeja.revisar.frase"), ToolTipIcon.Warning);
            }
        }
        catch (Exception ex)
        {
            Notificar(T("bandeja.noSePudo"), T("bandeja.revisar.frase"), ToolTipIcon.Warning);
            _ordenes.Bitacora.Error(orden, Tx.T("app.log.falloBandeja"), ex.ToString());
        }
    }

    /// <summary>
    /// Al cerrar el juego la ventana suele estar escondida: la cuenta atrás y su resultado se avisan
    /// también con una notificación de Windows. Clic en ella abre Runes Of Mods (para «Dejar encendido»).
    /// Si algo falla con la ventana escondida (por ejemplo, al jugar desde la bandeja), también se avisa.
    /// </summary>
    private void AlCambiar(Progreso p)
    {
        PonerEstado(p.Estado);
        var antes = _anterior;
        _anterior = p;
        if (p.Cuenta is int s && antes?.Cuenta is null)
            Notificar(T("bandeja.cerroJuego.titulo"), T("bandeja.cerroJuego.frase", ("segundos", s)));
        else if (antes?.Cuenta is not null && p.Cuenta is null && p.Estado is "listo" or "aviso" && p.Frase is { } f)
            Notificar(T("bandeja.sigueEncendido"), f);
        else if (p.Estado == "aviso" && antes?.Estado != "aviso" && !_ventana.Visible)
            Notificar(T("bandeja.revisar.titulo"), p.Frase ?? T("bandeja.revisar.frase"), ToolTipIcon.Warning);
    }

    /// <summary>Festividades que cambiaron solas por fecha (M7). Con el servidor encendido, entran al apagarlo y volver a encenderlo.</summary>
    public void AvisarFestividades(IReadOnlyList<(int Etiqueta, bool Encendida)> cambios, bool servidorEncendido)
    {
        foreach (var (etiqueta, encendida) in cambios)
            Notificar(T("bandeja.festividad.titulo"), T(encendida
                ? (servidorEncendido ? "bandeja.festividad.enciendeReinicio" : "bandeja.festividad.enciende")
                : (servidorEncendido ? "bandeja.festividad.apagaReinicio" : "bandeja.festividad.apaga"),
                ("nombre", T("festi.n" + etiqueta))));
    }

    private void Notificar(string titulo, string texto, ToolTipIcon icono = ToolTipIcon.Info)
    {
        _icono.BalloonTipTitle = titulo;
        _icono.BalloonTipText = texto;
        _icono.BalloonTipIcon = icono;
        _icono.ShowBalloonTip(8000);
    }

    private void PonerEstado(string estado)
    {
        _estado = estado is "encendiendo" or "listo" or "jugando" or "apagando" or "aviso" ? estado : "apagado";
        var color = _estado switch { "listo" or "jugando" => Colores.Exito, "aviso" => Colores.Aviso, _ => Colores.Apagado };
        var anterior = _icono.Icon;
        _icono.Icon = IconoBandeja.Dibujar(color);
        _icono.Text = Recortar(T($"bandeja.estado.{_estado}"));
        anterior?.Dispose();
    }

    /// <summary>Windows no acepta más de 127 letras en el texto del icono.</summary>
    private static string Recortar(string s) => s.Length <= 127 ? s : s[..127];

    private void AbrirEnInicio()
    {
        _ventana.Mostrar();
        _ventana.EnviarALaInterfaz(new { orden = "bandeja.inicio" });
    }

    /// <summary>
    /// Con todo apagado, cierra. Con algo encendido, abre la ventana con la hoja «¿Apagar todo y salir?»;
    /// la interfaz contesta con app.salir cuando toca.
    /// </summary>
    private void Salir()
    {
        if (_estado == "apagado" || _ordenes.Servidor is null)
        {
            _ordenes.Bitacora.Info("app.salir", Tx.T("app.log.cerro"));
            _icono.Visible = false;
            _ventana.CerrarDeVerdad();
            Application.Exit();
            return;
        }
        _ventana.Mostrar();
        _ventana.EnviarALaInterfaz(new { orden = "bandeja.salir" });
    }

    public void Dispose()
    {
        _icono.Visible = false;
        _icono.Dispose();
    }
}
