using System.Globalization;

namespace RunesOfMods.Nucleo.Servidor;

/// <summary>
/// Paso 8: zonas que pide el propio juego. Cuando un jugador cruza a una zona apagada, Zone.exe (parche 8b/8c)
/// escribe Server\ZoneRequest\&lt;ZoneID&gt;.txt y espera hasta 180 s a que la zona abra. Aquí se mira esa carpeta
/// cada segundo: se abre la zona (ZoneID % 1000), se avisa y el archivo se mueve a ZoneRequest\atendidas.
/// Nada se borra. Un pedido de más de 180 s ya no lo espera nadie: se aparta sin abrir la zona
/// (así se limpian los que quedaron de antes de abrir Runes Of Mods).
/// </summary>
public sealed partial class ControlServidor
{
    /// <summary>Carpeta junto a Zone.exe donde el juego deja los pedidos.</summary>
    public const string CarpetaPedidos = "ZoneRequest";
    /// <summary>Subcarpeta donde quedan los pedidos ya atendidos.</summary>
    public const string CarpetaAtendidas = "atendidas";

    private Task? _vigilanciaPedidos;
    private readonly HashSet<int> _porPedido = [];
    /// <summary>Pedidos ya atendidos que no se pudieron mover: archivo → (su fecha, nombre con que se aparta). No se vuelven a atender ni a avisar.</summary>
    private readonly Dictionary<string, (DateTime Escrito, string Base)> _yaAtendidos = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Avisos de zonas que pidió el juego para que un jugador cruce. Además de la pantalla Zonas,
    /// la bandeja los muestra como notificación de Windows. Tipo: exito, info, aviso, peligro.
    /// </summary>
    public event Action<string, string>? AlAvisarPedido;

    private async Task VigilarPedidosAsync()
    {
        while (!_finVigilancia.IsCancellationRequested)
        {
            try { await RevisarPedidosAsync(); }
            catch (Exception e) { bitacora.Aviso("zona.pedido", Tx.T("zona.log.pedidosNoRevisados"), e.ToString()); }
            try { await Task.Delay(_t.VigilarPedidos, _finVigilancia.Token); }
            catch (OperationCanceledException) { return; }
        }
    }

    /// <summary>Una vuelta de la vigilancia de pedidos. Pública para las pruebas.</summary>
    public async Task RevisarPedidosAsync()
    {
        var carpeta = carpetaPedidos?.Invoke();
        if (string.IsNullOrWhiteSpace(carpeta) || !Directory.Exists(carpeta)) return;

        List<(string Archivo, DateTime Escrito)> pedidos;
        try
        {
            pedidos = Directory.EnumerateFiles(carpeta, "*.txt")
                .Select(a => (a, File.GetLastWriteTimeUtc(a)))
                .OrderBy(x => x.Item2).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return; }

        foreach (var (archivo, escrito) in pedidos)
        {
            var nombreArchivo = Path.GetFileNameWithoutExtension(archivo);

            // Ya se atendió, pero no se pudo mover (el juego lo tenía abierto): solo se reintenta moverlo.
            (DateTime Escrito, string Base) antes;
            bool repetido;
            lock (_cerrojo) repetido = _yaAtendidos.TryGetValue(archivo, out antes) && antes.Escrito == escrito;
            if (repetido)
            {
                if (Apartar(carpeta, archivo, antes.Base, anotar: false)) lock (_cerrojo) _yaAtendidos.Remove(archivo);
                continue;
            }

            if (!int.TryParse(nombreArchivo, NumberStyles.None, CultureInfo.InvariantCulture, out var zoneId) || zoneId <= 0)
            {
                bitacora.Aviso("zona.pedido", Tx.T("zona.log.noEsPedido", ("carpeta", CarpetaPedidos), ("archivo", Path.GetFileName(archivo))));
                ApartarOAnotar(carpeta, archivo, escrito, nombreArchivo + "-no-entendido");
                continue;
            }
            int numero = zoneId % 1000;

            if (DateTime.UtcNow - escrito > _t.Pedido)
            {
                bitacora.Info("zona.pedido", Tx.T("zona.log.pedidoViejo", ("numero", numero)),
                    $"{Path.GetFileName(archivo)} escrito {escrito.ToLocalTime():dd/MM HH:mm:ss}", numero);
                ApartarOAnotar(carpeta, archivo, escrito, $"{zoneId}-viejo");
                continue;
            }

            // Encendiendo o apagando todo: se deja para la siguiente vuelta (mientras no pasen los 180 s).
            if (Operando) continue;

            var r = await AbrirAsync(numero, porPedido: true, CancellationToken.None);
            if (!r.Ok && Operando) continue;

            var nombre = r.Nombre ?? Tx.T("zona.laZonaNumero", ("n", numero));
            if (r.Empezo)
            {
                bitacora.Info("zona.pedido", Tx.T("zona.log.pidioCruzar", ("nombre", nombre)), Path.GetFileName(archivo), numero);
                Avisar("info", Tx.T("zona.abrirParaCruzar", ("nombre", nombre)));
            }
            else if (r.Ok)
                bitacora.Info("zona.pedido", Tx.T("zona.log.pidioFrase", ("nombre", nombre), ("frase", r.Frase)), Path.GetFileName(archivo), numero);
            else
            {
                bitacora.Aviso("zona.pedido", Tx.T("zona.log.pidioNoAbrio", ("nombre", nombre)), r.Frase, numero);
                Avisar("aviso", Tx.T("zona.noSePudoCruzar", ("nombre", nombre), ("frase", r.Frase)));
            }

            ApartarOAnotar(carpeta, archivo, escrito, $"{zoneId}");
        }
    }

    private void ApartarOAnotar(string carpeta, string archivo, DateTime escrito, string baseNombre)
    {
        if (!Apartar(carpeta, archivo, baseNombre))
            lock (_cerrojo) _yaAtendidos[archivo] = (escrito, baseNombre);
    }

    private void Avisar(string tipo, string frase)
    {
        AlAvisarZona?.Invoke(tipo, frase);
        AlAvisarPedido?.Invoke(tipo, frase);
    }

    /// <summary>
    /// Mueve el pedido a ZoneRequest\atendidas\&lt;base&gt;-MMdd-HHmmss.txt (con -2, -3… si ya existe). No borra nada.
    /// false si no se pudo (el juego lo tiene abierto, sin permiso…): se reintenta en la siguiente vuelta.
    /// </summary>
    private bool Apartar(string carpeta, string archivo, string baseNombre, bool anotar = true)
    {
        try
        {
            var destino = Path.Combine(carpeta, CarpetaAtendidas);
            Directory.CreateDirectory(destino);
            var raiz = $"{baseNombre}-{DateTime.Now:MMdd-HHmmss}";
            var ruta = Path.Combine(destino, raiz + ".txt");
            for (int n = 2; File.Exists(ruta); n++) ruta = Path.Combine(destino, $"{raiz}-{n}.txt");
            File.Move(archivo, ruta);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (anotar) bitacora.Aviso("zona.pedido", Tx.T("zona.log.noSePudoMover", ("archivo", Path.GetFileName(archivo)), ("carpeta", CarpetaAtendidas)), e.Message);
            return false;
        }
    }
}
