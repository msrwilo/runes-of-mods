namespace RunesOfMods.Nucleo;

/// <summary>
/// Dónde vive cada cosa. La raíz es la carpeta que contiene compilar.bat
/// (E:\Games\ROM\RunesOfMods). Lo compilado corre desde app\, así que se
/// busca hacia arriba desde la carpeta del ejecutable.
/// </summary>
public sealed class Rutas
{
    public const string Marcador = "compilar.bat";

    public string Raiz { get; }
    public string Datos => Path.Combine(Raiz, "datos");
    public string Bitacora => Path.Combine(Datos, "bitacora");
    public string Respaldos => Path.Combine(Datos, "respaldos");
    public string WebView2 => Path.Combine(Datos, "webview2");
    public string ArchivoAjustes => Path.Combine(Datos, "ajustes.json");
    /// <summary>Respaldos .bak de la base antes de escribir la tienda (Tienda, M6). El servicio de SQL Server tiene que poder escribir aquí.</summary>
    public string RespaldosBd => Path.Combine(Respaldos, "bd");
    /// <summary>Copias de disabletag_es.ini antes de cada cambio (Festividades, M7).</summary>
    public string RespaldosIni => Path.Combine(Respaldos, "ini");
    public string ArchivoFestividades => Path.Combine(Datos, "festividades.json");

    public Rutas(string raiz) => Raiz = raiz;

    /// <summary>
    /// Sube desde <paramref name="inicio"/> hasta encontrar compilar.bat.
    /// Si no lo encuentra, usa la carpeta madre de «app», o la propia carpeta de inicio.
    /// </summary>
    public static Rutas Buscar(string inicio)
    {
        var dir = new DirectoryInfo(inicio);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, Marcador)))
                return new Rutas(dir.FullName);
            dir = dir.Parent;
        }
        // Sin marcador (instalación descargada de GitHub): si el programa está en una carpeta «app»,
        // la raíz es su carpeta madre, así «datos» queda fuera de lo que reemplaza la actualización.
        var llana = new DirectoryInfo(Path.GetFullPath(inicio));
        if (llana.Name.Equals("app", StringComparison.OrdinalIgnoreCase) && llana.Parent is not null)
            return new Rutas(llana.Parent.FullName);
        return new Rutas(llana.FullName);
    }

    public void CrearCarpetas()
    {
        Directory.CreateDirectory(Datos);
        Directory.CreateDirectory(Bitacora);
        Directory.CreateDirectory(Respaldos);
    }
}
