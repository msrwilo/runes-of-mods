namespace RunesOfMods.Nucleo.Preparacion;

/// <summary>Una pieza que la preparación busca en la carpeta del juego (flujo, paso 1).</summary>
public sealed record Pieza(string Clave, string Nombre, string RutaRelativa, bool Encontrada);

/// <summary>Paso 1 de la preparación: ¿esta carpeta tiene el juego, el servidor y los datos?</summary>
public static class RevisionCarpeta
{
    public static readonly (string Clave, string Nombre, string Ruta)[] Piezas =
    [
        ("juego", "prep.pieza.juego", @"Resource\Client.exe"),
        ("servidor", "prep.pieza.servidor", @"Server\Controller\RAServerController.exe"),
        ("lista", "prep.pieza.lista", @"Server\Controller\RAServerController.xml"),
        ("datos", "prep.pieza.datos", @"Resource\fdb\data.fdb"),
    ];

    public static IReadOnlyList<Pieza> Revisar(string carpeta)
    {
        var raiz = (carpeta ?? "").Trim();
        return Piezas.Select(p =>
        {
            var ruta = Path.Combine(raiz, p.Ruta.Replace('\\', Path.DirectorySeparatorChar));
            return new Pieza(p.Clave, Tx.T(p.Nombre), p.Ruta, raiz.Length > 0 && File.Exists(ruta));
        }).ToList();
    }

    public static bool Completa(IReadOnlyList<Pieza> piezas) => piezas.All(p => p.Encontrada);
}
