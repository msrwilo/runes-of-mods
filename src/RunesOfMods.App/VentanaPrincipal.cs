using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using RunesOfMods.Nucleo;

namespace RunesOfMods.App;

/// <summary>
/// Ventana de Windows normal (con marco, sombra, acomodo en las orillas y animaciones)
/// a la que solo se le quita la barra de título: WM_NCCALCSIZE devuelve el área de la
/// barra como parte del contenido. La barra la dibuja la interfaz (guía §4.4); el arrastre,
/// los botones y el borde de arriba llegan por el puente (V7). Los bordes izquierdo,
/// derecho e inferior son los invisibles de Windows y cambian el tamaño solos.
/// </summary>
internal sealed class VentanaPrincipal : Form
{
    private const string Host = "runesofmods.local";
    private readonly Rutas _rutas;
    private readonly Ordenes _ordenes;
    private readonly Bitacora _bitacora;
    private readonly WebView2 _web;
    private bool _salir;

    public VentanaPrincipal(Rutas rutas, Ordenes ordenes, Bitacora bitacora)
    {
        _rutas = rutas;
        _ordenes = ordenes;
        _bitacora = bitacora;
        Text = InfoAplicacion.Nombre;
        Icon = IconoBandeja.Dibujar(Colores.Apagado);
        FormBorderStyle = FormBorderStyle.Sizable;
        ClientSize = new Size(1100, 720);
        MinimumSize = new Size(900, 600);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Colores.Fondo;
        DoubleBuffered = true;

        _web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Colores.Fondo };
        Controls.Add(_web);
        Load += async (_, _) => await IniciarWebAsync();
        // Progreso del encendido: llega de otro hilo; se reenvía a la interfaz desde el de la ventana.
        _ordenes.AlAvisar += m => { if (IsHandleCreated && !IsDisposed) BeginInvoke(() => Enviar(m)); };
        Resize += (_, _) => AvisarEstadoVentana();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Windows 11: esquinas redondeadas. En Windows 10 la llamada no hace nada.
        int redondo = 2; // DWMWCP_ROUND
        _ = DwmSetWindowAttribute(Handle, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref redondo, sizeof(int));
        // Que Windows vuelva a pedir WM_NCCALCSIZE ya con la barra quitada.
        SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_FRAMECHANGED);
    }

    private async Task IniciarWebAsync()
    {
        try
        {
            var entorno = await CoreWebView2Environment.CreateAsync(null, _rutas.WebView2);
            await _web.EnsureCoreWebView2Async(entorno);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            MessageBox.Show(this,
                Tx.T("app.sinWebView2"),
                InfoAplicacion.Nombre, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var core = _web.CoreWebView2;

        var interfaz = Path.Combine(AppContext.BaseDirectory, "interfaz");
        core.SetVirtualHostNameToFolderMapping(Host, interfaz, CoreWebView2HostResourceAccessKind.DenyCors);

        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.NewWindowRequested += (_, e) => e.Handled = true;
        core.NavigationStarting += (_, e) =>
        {
            if (!e.Uri.StartsWith($"https://{Host}/", StringComparison.OrdinalIgnoreCase)) e.Cancel = true;
        };
        core.WebMessageReceived += AlRecibirMensaje;
        core.NavigationCompleted += (_, _) => AvisarEstadoVentana();

        core.Navigate($"https://{Host}/index.html");
    }

    private async void AlRecibirMensaje(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        var peticion = Puente.Leer(e.WebMessageAsJson);
        if (peticion is null) return;

        switch (peticion.Orden)
        {
            case "hola":
                Enviar(new { orden = "hola", nombre = InfoAplicacion.Nombre, version = InfoAplicacion.Version });
                break;
            case "ventana.arrastrar":
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
                break;
            case "ventana.redimensionar":
                // Solo el borde de arriba: los demás los maneja Windows.
                string? lado = peticion.Datos is { ValueKind: JsonValueKind.String } d ? d.GetString() : null;
                int? zona = lado switch { "arriba" => HTTOP, "arriba-izq" => HTTOPLEFT, "arriba-der" => HTTOPRIGHT, _ => null };
                if (zona is int z && WindowState == FormWindowState.Normal)
                {
                    ReleaseCapture();
                    SendMessage(Handle, WM_NCLBUTTONDOWN, z, 0);
                }
                break;
            case "ventana.minimizar":
                WindowState = FormWindowState.Minimized;
                break;
            case "ventana.maximizar":
                WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
                break;
            case "ventana.cerrar":
                Hide();   // la X no apaga nada: queda en la bandeja
                break;
            case "app.salir":
                _bitacora.Info("app.salir", Tx.T("app.log.cerro"));
                CerrarDeVerdad();
                Application.Exit();
                break;
            case "preparacion.elegirCarpeta":
                ElegirCarpeta();
                break;
            case "addons.elegirOrigen":
                ElegirAddon();
                break;
            default:
                // Todo lo demás lo atiende el núcleo; la respuesta vuelve aquí (hilo de la ventana).
                try
                {
                    if (await _ordenes.AtenderAsync(peticion) is { } respuesta) Enviar(respuesta);
                }
                catch (Exception ex)
                {
                    _bitacora.Error(peticion.Orden, Tx.T("app.log.falloInterno"), ex.ToString());
                    Enviar(new { orden = peticion.Orden, ok = false, frase = Tx.T("srv.algoFallo") });
                }
                break;
        }
    }

    // «Agregar addon»: se elige la carpeta del addon; la copia la hace el núcleo (addons.agregar).
    private void ElegirAddon()
    {
        using var dialogo = new FolderBrowserDialog
        {
            Description = Tx.T("addons.elegirOrigen"),
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false,
        };
        if (dialogo.ShowDialog(this) == DialogResult.OK)
            Enviar(new { orden = "addons.origenElegido", ruta = dialogo.SelectedPath });
    }

    private void ElegirCarpeta()
    {
        using var dialogo = new FolderBrowserDialog
        {
            Description = Tx.T("app.elegirCarpeta"),
            UseDescriptionForTitle = true,
            InitialDirectory = _ordenes.Ajustes.CarpetaJuego,
            ShowNewFolderButton = false,
        };
        if (dialogo.ShowDialog(this) == DialogResult.OK)
            Enviar(Ordenes.RevisarCarpeta(dialogo.SelectedPath));
    }

    /// <summary>Para la bandeja: pedirle algo a la interfaz (ir a Inicio, abrir la hoja de apagar o de salir).</summary>
    public void EnviarALaInterfaz(object mensaje) => Enviar(mensaje);

    private void Enviar(object mensaje)
    {
        if (_web.CoreWebView2 is null) return;
        _web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(mensaje));
    }

    private void AvisarEstadoVentana() =>
        Enviar(new { orden = "ventana.estado", maximizada = WindowState == FormWindowState.Maximized });

    /// <summary>
    /// Abierta por Windows (paso 9, tanda B): la ventana se crea y carga la interfaz, pero no se ve.
    /// Se muestra un instante transparente y se esconde, para que WebView2 arranque igual que siempre.
    /// Sin verificar en Windows: que no se vea ningún parpadeo en la barra de tareas.
    /// </summary>
    public void ArrancarEscondida()
    {
        Opacity = 0;
        Show();
        Hide();
        Opacity = 1;
    }

    public void Mostrar()
    {
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
    }

    public void CerrarDeVerdad()
    {
        _salir = true;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_salir && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnFormClosing(e);
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_NCCALCSIZE = 0x83;
        if (m.Msg == WM_NCCALCSIZE && m.WParam != IntPtr.Zero)
        {
            // Windows calcula el área con marco y barra; se conserva todo menos la barra.
            var r = Marshal.PtrToStructure<NCCALCSIZE_PARAMS>(m.LParam);
            int arribaOriginal = r.rgrc0.Top;
            base.WndProc(ref m);
            r = Marshal.PtrToStructure<NCCALCSIZE_PARAMS>(m.LParam);
            // Maximizada, Windows saca el marco fuera de la pantalla: hay que descontarlo arriba también.
            r.rgrc0.Top = arribaOriginal + (WindowState == FormWindowState.Maximized ? GrosorMarco() : 0);
            Marshal.StructureToPtr(r, m.LParam, false);
            m.Result = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
    }

    private int GrosorMarco()
    {
        uint dpi = GetDpiForWindow(Handle);
        return GetSystemMetricsForDpi(SM_CYFRAME, dpi) + GetSystemMetricsForDpi(SM_CXPADDEDBORDER, dpi);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct NCCALCSIZE_PARAMS { public RECT rgrc0, rgrc1, rgrc2; public IntPtr lppos; }

    private const int SM_CYFRAME = 33, SM_CXPADDEDBORDER = 92;
    private const int HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14;
    private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_FRAMECHANGED = 0x20;
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int GetSystemMetricsForDpi(int index, uint dpi);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    private const int WM_NCLBUTTONDOWN = 0xA1, HTCAPTION = 0x2;
    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
