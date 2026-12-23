using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace RunesOfMods.Nucleo.Servidor;

/// <summary>
/// El sobre de NetBridge (capa 1 de WIKI/protocolo-del-controlador.md): cabecera de 12 bytes,
/// dos sumas de un byte y banderas. Todo en little-endian. Sin cifrado: el controlador abre
/// el puerto 36579 con el cifrado apagado.
/// </summary>
public static class Sobre
{
    public const int Cabecera = 12;
    public const int TamanoMaximo = 665_535;

    public const byte Datos = 0x00;
    public const byte Saludo = 0x01;
    public const byte DatosCifrados = 0x02;
    public const byte SaludoCifrado = 0x03;
    public const byte SiguesVivo = 0x04;
    public const byte SigoVivo = 0x08;

    /// <summary>Arma un paquete. Datos normales: índice 0..9 y número de serie desde 1. Sistema: índice 255 y serie 0.</summary>
    public static byte[] Armar(ReadOnlySpan<byte> datos, byte bandera, byte indice, ushort serie)
    {
        var p = new byte[Cabecera + datos.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(p, (uint)p.Length);
        p[4] = bandera;
        p[7] = indice;
        BinaryPrimitives.WriteUInt16LittleEndian(p.AsSpan(8), serie);
        // 10-11: RecvIndex, siempre 0
        datos.CopyTo(p.AsSpan(Cabecera));
        p[5] = Suma(p);                         // cabecera (con las dos sumas en 0) + datos
        p[6] = Suma(p.AsSpan(0, Cabecera));     // cabecera ya con CheckSum, HeaderChecksum aún en 0
        return p;
    }

    public static byte[] SistemaSigoVivo(ReadOnlySpan<byte> cuatroBytes) => Armar(cuatroBytes, SigoVivo, 255, 0);
    public static byte[] SistemaSiguesVivo(ReadOnlySpan<byte> cuatroBytes) => Armar(cuatroBytes, SiguesVivo, 255, 0);

    /// <summary>La suma de los otros 11 bytes de la cabecera debe ser igual a HeaderChecksum.</summary>
    public static bool CabeceraValida(ReadOnlySpan<byte> cabecera) =>
        cabecera.Length >= Cabecera && (byte)(Suma(cabecera[..Cabecera]) - cabecera[6]) == cabecera[6];

    public static int Tamano(ReadOnlySpan<byte> cabecera) => (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(cabecera), int.MaxValue);

    private static byte Suma(ReadOnlySpan<byte> b)
    {
        int s = 0;
        foreach (var x in b) s += x;
        return (byte)s;
    }
}

/// <summary>Contadores del lado del cliente para datos normales: índice 0..9 y serie 1..65535.</summary>
public sealed class Contadores
{
    private byte _indice;
    private ushort _serie;

    public (byte Indice, ushort Serie) Siguiente()
    {
        var r = (_indice, (ushort)(_serie == ushort.MaxValue ? 1 : _serie + 1));
        _serie = r.Item2;
        _indice = (byte)((_indice + 1) % 10);
        return r;
    }
}

/// <summary>Números de paquete (PGID) de la capa 2.</summary>
public static class Pgid
{
    // Monitor → controlador
    public const int Encender = 1200;
    public const int Apagar = 1201;
    public const int PedirEstado = 1208;
    public const int PedirMemoria = 1210;
    public const int PedirJugadores = 1212;

    // Controlador → Monitor
    public const int Lista = 1100;
    public const int BorrarLista = 1101;
    public const int Consola = 1102;
    public const int Estados = 1103;
    public const int Memoria = 1104;
    public const int SeDetiene = 1106;
    public const int SucesoGrave = 1108;
    public const int Jugadores = 1110;
    public const int Version = 1114;
}

/// <summary>Estados de un proceso según el controlador.</summary>
public static class EstadoProceso
{
    public const int SinDato = 0, Apagado = 100, EnLinea = 101, Deshabilitado = 300, Arrancando = 301,
        Deteniendose = 302, Lento = 400, Desconectado = 500, SinRespuesta = 501, Error = 502;

    public static bool Listo(int s) => s == EnLinea || s is >= 200 and <= 203;
    /// <summary>Solo con estos se puede mandar 1200: con otro, el controlador lanzaría un segundo ejecutable.</summary>
    public static bool SePuedeEncender(int s) => s is Apagado or Error;
    public static bool Corre(int s) => s is not (SinDato or Apagado or Deshabilitado or Error);

    public static string EnPalabras(int s) => s switch
    {
        SinDato => Tx.T("estado.proc.sinDato"),
        Apagado => Tx.T("estado.proc.apagado"),
        EnLinea => Tx.T("estado.proc.enLinea"),
        >= 200 and <= 203 => Tx.T("estado.proc.enLinea"),
        Deshabilitado => Tx.T("estado.proc.deshabilitado"),
        Arrancando => Tx.T("estado.proc.arrancando"),
        Deteniendose => Tx.T("estado.proc.deteniendose"),
        Lento => Tx.T("estado.proc.lento"),
        Desconectado => Tx.T("estado.proc.desconectado"),
        SinRespuesta => Tx.T("estado.proc.sinRespuesta"),
        Error => Tx.T("estado.proc.error"),
        _ => Tx.T("estado.proc.otro", ("s", s)),
    };
}

/// <summary>Un proceso tal como lo describe el paquete 1100 (GSInfo).</summary>
public sealed record InfoProceso(int Index, string Region, string Grupo, string Nombre, int OrdenArranque, int Mundo, int Pid, int Estado, int Tipo);

/// <summary>Una fila del paquete 1103 (GSStatus).</summary>
public sealed record EstadoDeProceso(int Index, int Mundo, int Pid, int Estado, int Tipo, string Texto);

public sealed record SucesoDeProceso(int Index, int Tipo, string Hora, string Mensaje);

/// <summary>Lo que se entiende de un paquete del controlador ya descomprimido.</summary>
public abstract record Mensaje(int Numero)
{
    public sealed record Lista(IReadOnlyList<InfoProceso> Procesos) : Mensaje(Servidor.Pgid.Lista);
    public sealed record Estados(IReadOnlyList<EstadoDeProceso> Filas) : Mensaje(Servidor.Pgid.Estados);
    public sealed record Jugadores(IReadOnlyDictionary<int, int> PorIndex) : Mensaje(Servidor.Pgid.Jugadores);
    public sealed record Memoria(IReadOnlyDictionary<int, int> PicoMbPorIndex) : Mensaje(Servidor.Pgid.Memoria);
    public sealed record Consola(int Index, string Linea) : Mensaje(Servidor.Pgid.Consola);
    public sealed record Suceso(SucesoDeProceso Datos) : Mensaje(Servidor.Pgid.SucesoGrave);
    public sealed record BorrarLista() : Mensaje(Servidor.Pgid.BorrarLista);
    public sealed record SeDetiene() : Mensaje(Servidor.Pgid.SeDetiene);
    public sealed record Otro(int Numero) : Mensaje(Numero);
}

/// <summary>Capa 2: armar órdenes y leer respuestas. Las estructuras van empaquetadas a 1 byte.</summary>
public static class Paquetes
{
    /// <summary>
    /// Clave fija Monitor → controlador (UNIQUE_MTOC_KEY). El controlador la comprueba y, si no coincide,
    /// descarta la orden y escribe «Key error packet id». Sale de
    /// SourceCodeVS2005\Libraries\Tools\Tools\controllerclient\PG_Controller.h, que es la que traen el
    /// controlador y el Monitor instalados. La copia de SourceCodeVS2019\Server\ServerController\Tools
    /// trae otras claves (19, 230, 235…) y no sirve con este servidor.
    /// </summary>
    public static readonly byte[] ClaveOrden = [99, 6, 79, 150, 52, 202, 219, 165];

    public const int TamanoInfo = 952;
    public const int TamanoEstado = 68;

    /// <summary>Solo las órdenes que usa el lanzador. Nunca se arma otra cosa.</summary>
    private static readonly HashSet<int> Permitidas =
        [Pgid.Encender, Pgid.Apagar, Pgid.PedirEstado, Pgid.PedirMemoria, Pgid.PedirJugadores];

    public static byte[] Orden(int pgid, int? index = null)
    {
        if (!Permitidas.Contains(pgid)) throw new ArgumentException($"Command not allowed: {pgid}");
        bool conIndex = pgid is Pgid.Encender or Pgid.Apagar;
        if (conIndex != index.HasValue) throw new ArgumentException($"Command {pgid} {(conIndex ? "needs" : "takes no")} index");
        if (index is < 0) throw new ArgumentOutOfRangeException(nameof(index));
        var p = new byte[12 + (conIndex ? 4 : 0)];
        BinaryPrimitives.WriteInt32LittleEndian(p, pgid);
        ClaveOrden.CopyTo(p, 4);
        if (index is int i) BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(12), i);
        return p;
    }

    /// <summary>Descomprime lo que manda el controlador: 4 bytes con el tamaño original y el flujo zlib.</summary>
    public static byte[] Descomprimir(ReadOnlySpan<byte> datos)
    {
        if (datos.Length < 6) throw new InvalidDataException("Paquete comprimido demasiado corto.");
        int tamano = BinaryPrimitives.ReadInt32LittleEndian(datos);
        if (tamano < 12 || tamano > 16 * 1024 * 1024) throw new InvalidDataException($"Invalid uncompressed size: {tamano}");
        using var entrada = new MemoryStream(datos[4..].ToArray());
        using var z = new ZLibStream(entrada, CompressionMode.Decompress);
        var salida = new byte[tamano];
        int leidos = 0;
        while (leidos < tamano)
        {
            int n = z.Read(salida, leidos, tamano - leidos);
            if (n == 0) break;
            leidos += n;
        }
        if (leidos < 12) throw new InvalidDataException("The uncompressed packet has no base.");
        return leidos == tamano ? salida : salida[..leidos];
    }

    /// <summary>Comprime como lo hace el controlador. Solo para el controlador simulado de las pruebas.</summary>
    public static byte[] Comprimir(ReadOnlySpan<byte> paquete)
    {
        using var ms = new MemoryStream();
        var tam = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(tam, paquete.Length);
        ms.Write(tam);
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true)) z.Write(paquete);
        return ms.ToArray();
    }

    /// <summary>Lee un paquete ya descomprimido. La clave del controlador no se comprueba (a veces viene en ceros).</summary>
    public static Mensaje Leer(ReadOnlySpan<byte> p)
    {
        int pgid = BinaryPrimitives.ReadInt32LittleEndian(p);
        switch (pgid)
        {
            case Pgid.Lista:
            {
                int n = Cuenta(p, TamanoInfo);
                var lista = new List<InfoProceso>(n);
                for (int i = 0; i < n; i++) lista.Add(LeerInfo(p.Slice(16 + i * TamanoInfo, TamanoInfo)));
                return new Mensaje.Lista(lista);
            }
            case Pgid.Estados:
            {
                int n = Cuenta(p, TamanoEstado);
                var filas = new List<EstadoDeProceso>(n);
                for (int i = 0; i < n; i++)
                {
                    var e = p.Slice(16 + i * TamanoEstado, TamanoEstado);
                    filas.Add(new EstadoDeProceso(I(e, 0), I(e, 4), I(e, 8), I(e, 12), I(e, 16), Ansi(e.Slice(20, 48))));
                }
                return new Mensaje.Estados(filas);
            }
            case Pgid.Jugadores:
            {
                int n = Cuenta(p, 8);
                var d = new Dictionary<int, int>(n);
                for (int i = 0; i < n; i++) d[I(p, 16 + i * 8)] = I(p, 20 + i * 8);
                return new Mensaje.Jugadores(d);
            }
            case Pgid.Memoria:
            {
                int n = Cuenta(p, 16);
                var d = new Dictionary<int, int>(n);
                for (int i = 0; i < n; i++) d[I(p, 16 + i * 16)] = I(p, 16 + i * 16 + 12);
                return new Mensaje.Memoria(d);
            }
            case Pgid.Consola:
            {
                if (p.Length < 24) return new Mensaje.Otro(pgid);
                int len = Math.Clamp(I(p, 20), 0, p.Length - 24);
                return new Mensaje.Consola(I(p, 12), Ansi(p.Slice(24, len)));
            }
            case Pgid.SucesoGrave:
            {
                if (p.Length < 52) return new Mensaje.Otro(pgid);
                return new Mensaje.Suceso(new SucesoDeProceso(I(p, 12), I(p, 16), Ansi(p.Slice(20, 32)), Ansi(p[52..])));
            }
            case Pgid.BorrarLista: return new Mensaje.BorrarLista();
            case Pgid.SeDetiene: return new Mensaje.SeDetiene();
            default: return new Mensaje.Otro(pgid);
        }
    }

    public static InfoProceso LeerInfo(ReadOnlySpan<byte> g) => new(
        Index: I(g, 928),
        Region: Utf16(g.Slice(0, 256)),
        Grupo: Utf16(g.Slice(256, 256)),
        Nombre: Utf16(g.Slice(512, 256)),
        OrdenArranque: I(g, 932),
        Mundo: I(g, 936),
        Pid: I(g, 940),
        Estado: I(g, 944),
        Tipo: I(g, 948));

    /// <summary>Usar siempre Count: el controlador reserva de más y lo que sobra son ceros.</summary>
    private static int Cuenta(ReadOnlySpan<byte> p, int tamano)
    {
        if (p.Length < 16) return 0;
        int n = I(p, 12);
        if (n < 0) return 0;
        return Math.Min(n, (p.Length - 16) / tamano);
    }

    private static int I(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);

    private static string Utf16(ReadOnlySpan<byte> b)
    {
        var s = Encoding.Unicode.GetString(b);
        int fin = s.IndexOf('\0');
        return (fin >= 0 ? s[..fin] : s).Trim();
    }

    /// <summary>Texto de 1 byte por carácter (Latin-1; sin verificar si el controlador usa otra página).</summary>
    private static string Ansi(ReadOnlySpan<byte> b)
    {
        int fin = b.IndexOf((byte)0);
        if (fin >= 0) b = b[..fin];
        return Encoding.Latin1.GetString(b).Trim();
    }

    /// <summary>Para el controlador simulado: escribe un GSInfo.</summary>
    public static void EscribirInfo(Span<byte> g, InfoProceso i)
    {
        g.Clear();
        Encoding.Unicode.GetBytes(i.Region.AsSpan(0, Math.Min(i.Region.Length, 127)), g.Slice(0, 256));
        Encoding.Unicode.GetBytes(i.Grupo.AsSpan(0, Math.Min(i.Grupo.Length, 127)), g.Slice(256, 256));
        Encoding.Unicode.GetBytes(i.Nombre.AsSpan(0, Math.Min(i.Nombre.Length, 127)), g.Slice(512, 256));
        BinaryPrimitives.WriteInt32LittleEndian(g[928..], i.Index);
        BinaryPrimitives.WriteInt32LittleEndian(g[932..], i.OrdenArranque);
        BinaryPrimitives.WriteInt32LittleEndian(g[936..], i.Mundo);
        BinaryPrimitives.WriteInt32LittleEndian(g[940..], i.Pid);
        BinaryPrimitives.WriteInt32LittleEndian(g[944..], i.Estado);
        BinaryPrimitives.WriteInt32LittleEndian(g[948..], i.Tipo);
    }
}
