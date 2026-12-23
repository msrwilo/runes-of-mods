namespace RunesOfMods.Nucleo.Datos;

/// <summary>
/// Una sentencia de escritura de la lista cerrada. El SQL nunca se arma pegando texto ni viene de la interfaz:
/// cada sentencia vive en el código y se manda con parámetros. Devuelve siempre las filas de «OUTPUT inserted.GUID»:
/// sin filas = no cambió nada.
/// </summary>
public sealed record SentenciaEscritura(string Nombre, string BaseDeDatos, string Sql);

/// <summary>
/// Escritura en la base (primera vez que la app escribe, Tienda M6). Solo dos operaciones y ninguna acepta SQL libre.
/// La implementación real vive en la aplicación; las pruebas usan un doble.
/// </summary>
public interface IEscritorBase
{
    /// <summary>BACKUP DATABASE … WITH COPY_ONLY, CHECKSUM, INIT. Lo escribe el servicio de SQL Server en <paramref name="archivo"/>.</summary>
    Task RespaldarAsync(string baseDeDatos, string archivo, CancellationToken ct = default);

    /// <summary>Corre una sentencia de la lista cerrada dentro de una transacción. Devuelve las filas del OUTPUT.</summary>
    Task<IReadOnlyList<Fila>> EjecutarAsync(SentenciaEscritura sentencia, IReadOnlyList<Parametro> parametros, CancellationToken ct = default);
}

/// <summary>Revisa que lo que se va a escribir sea exactamente una de las sentencias conocidas.</summary>
public static class EscrituraSegura
{
    public static readonly IReadOnlySet<string> BasesEscribibles = new HashSet<string>(StringComparer.Ordinal) { "ROM_ImportDB", "ROM_World" };

    public static void Validar(SentenciaEscritura s)
    {
        if (!BasesEscribibles.Contains(s.BaseDeDatos))
            throw new InvalidOperationException($"Database not allowed for writing: {s.BaseDeDatos}");
        if (!SentenciasTienda.Todas.Concat(SentenciasPersonajes.Todas).Any(x => x.Nombre == s.Nombre && x.BaseDeDatos == s.BaseDeDatos && string.Equals(x.Sql, s.Sql, StringComparison.Ordinal)))
            throw new InvalidOperationException($"Write statement not in the closed list: {s.Nombre}");
    }

    /// <summary>El nombre del archivo de respaldo no puede traer comillas ni rutas raras (va dentro de un literal de SQL).</summary>
    public static void ValidarArchivoDeRespaldo(string baseDeDatos, string archivo)
    {
        if (!BasesEscribibles.Contains(baseDeDatos))
            throw new InvalidOperationException($"Database not allowed for backup: {baseDeDatos}");
        if (archivo.Contains('\'') || archivo.Contains('\0') || !archivo.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) || !Path.IsPathRooted(archivo))
            throw new InvalidOperationException("Invalid backup path.");
    }
}

/// <summary>
/// Las dos sentencias con las que la pestaña Personajes escribe en <c>ROM_World.dbo.RoleData</c> (6 dic 2026). Borrar es lo mismo
/// que hace el juego: marcar <c>IsDelete = 1</c>; ninguna parte del servidor quita la fila (revisado en PlayerCenter y DataCenter).
/// Recuperar la vuelve a 0 con <c>DestroyTime = -1</c>, para que PlayerCenter no la marque otra vez al entrar la cuenta, y solo si
/// ningún personaje vigente usa ya ese nombre.
/// </summary>
public static class SentenciasPersonajes
{
    public const string Base = "ROM_World";

    public static readonly SentenciaEscritura Borrar = new("personaje.borrar", Base,
        "UPDATE dbo.RoleData SET IsDelete = 1 OUTPUT inserted.DBID AS GUID WHERE DBID = @dbid AND IsDelete = 0");

    public static readonly SentenciaEscritura Recuperar = new("personaje.recuperar", Base,
        "UPDATE r SET IsDelete = 0, DestroyTime = -1 OUTPUT inserted.DBID AS GUID FROM dbo.RoleData r " +
        "WHERE r.DBID = @dbid AND r.IsDelete = 1 AND NOT EXISTS (SELECT 1 FROM dbo.RoleData o WITH (UPDLOCK, HOLDLOCK) " +
        "WHERE o.DBID <> r.DBID AND o.IsDelete = 0 AND o.RoleName = r.RoleName)");

    public static readonly IReadOnlyList<SentenciaEscritura> Todas = [Borrar, Recuperar];
}

/// <summary>Las cuatro sentencias con las que la Tienda escribe en <c>ROM_ImportDB.dbo.NewShopInfo</c>.</summary>
public static class SentenciasTienda
{
    public const string Base = "ROM_ImportDB";
    /// <summary>Marca de «quitado por Runes Of Mods»: la fila sigue, pero ya no está vigente.</summary>
    public const string FinQuitado = "20000101";
    /// <summary>Fin de vigencia de todas las filas existentes (1 ene 2031).</summary>
    public const string FinNormal = "20310101";
    public const string InicioNormal = "19910101";

    public static readonly SentenciaEscritura Agregar = new("tienda.agregar", Base, ConstruirAgregar());

    public static readonly SentenciaEscritura Quitar = new("tienda.quitar", Base,
        $"UPDATE dbo.NewShopInfo SET Sell_EndTime = '{FinQuitado}' OUTPUT inserted.GUID AS GUID WHERE GUID = @guid AND Sell_EndTime > '{FinQuitado}'");

    public static readonly SentenciaEscritura Restaurar = new("tienda.restaurar", Base,
        $"UPDATE n SET Sell_EndTime = '{FinNormal}' OUTPUT inserted.GUID AS GUID FROM dbo.NewShopInfo n " +
        $"WHERE n.GUID = @guid AND n.Sell_EndTime = '{FinQuitado}' AND NOT EXISTS (SELECT 1 FROM dbo.NewShopInfo o WITH (UPDLOCK, HOLDLOCK) " +
        $"WHERE o.GUID <> n.GUID AND o.Item_OrgObjID1 = n.Item_OrgObjID1 AND o.SellType = n.SellType AND o.SellType1 = n.SellType1 AND o.SellType2 = n.SellType2 AND o.Sell_EndTime > '{FinQuitado}')");

    /// <summary>Cambia solo los tres precios de una fila vigente. No toca categoría, objeto ni vigencia.</summary>
    public static readonly SentenciaEscritura CambiarPrecio = new("tienda.cambiarPrecio", Base,
        $"UPDATE dbo.NewShopInfo SET Sell_Cost = @diamantes, Sell_Cost_Bonus = @bonificacion, Sell_Cost_Free = @gratis OUTPUT inserted.GUID AS GUID WHERE GUID = @guid AND Sell_EndTime > '{FinQuitado}'");

    /// <summary>Pasa una fila vigente a otra categoría (las tres columnas SellType). No toca precio, objeto ni vigencia; no deja dos filas vigentes iguales.</summary>
    public static readonly SentenciaEscritura Mover = new("tienda.mover", Base,
        $"UPDATE n SET SellType = @t, SellType1 = @t1, SellType2 = @t2 OUTPUT inserted.GUID AS GUID FROM dbo.NewShopInfo n " +
        $"WHERE n.GUID = @guid AND n.Sell_EndTime > '{FinQuitado}' AND NOT (n.SellType = @t AND n.SellType1 = @t1 AND n.SellType2 = @t2) " +
        $"AND NOT EXISTS (SELECT 1 FROM dbo.NewShopInfo o WITH (UPDLOCK, HOLDLOCK) WHERE o.GUID <> n.GUID AND o.Item_OrgObjID1 = n.Item_OrgObjID1 " +
        $"AND o.SellType = @t AND o.SellType1 = @t1 AND o.SellType2 = @t2 AND o.Sell_EndTime > '{FinQuitado}')");

    /// <summary>Todos los mundos: así se vende con cualquier WorldID de Global.ini.</summary>
    private static readonly string[] Mundos = Enumerable.Range(1, 30).Select(i => $"World{i}").ToArray();

    /// <summary>
    /// Llena de una vez una tienda VACÍA (la base original no trae artículos). Los renglones llegan como XML en un parámetro
    /// (OPENJSON pide una compatibilidad que estas bases no tienen), que primero pasa a una variable: leerlo directo tardaba minutos. Si ya hay cualquier fila, no inserta nada.
    /// </summary>
    public static readonly SentenciaEscritura Llenar = new("tienda.llenar", Base,
        $"DECLARE @x xml = CAST(@datos AS xml); INSERT INTO dbo.NewShopInfo ({string.Join(", ", Mundos)}, Item_OrgObjID1, Item_Count1, SellType, SellType1, SellType2, " +
        "Sell_Cost, Sell_Cost_Bonus, Sell_Cost_Free, Sell_Get_Bonus, Item_DisplayerObjID, Sell_BeginTime, Sell_EndTime) OUTPUT inserted.GUID AS GUID " +
        $"SELECT {string.Join(", ", Mundos.Select(_ => "1"))}, " +
        string.Join(", ", new[] { "o", "c", "t", "t1", "t2", "d", "b", "g", "r", "m" }.Select(a => $"n.x.value('@{a}', 'int')")) +
        $", '{InicioNormal}', '{FinNormal}' FROM @x.nodes('/r/i') AS n(x) " +
        "WHERE NOT EXISTS (SELECT 1 FROM dbo.NewShopInfo WITH (UPDLOCK, HOLDLOCK)) ORDER BY n.x.value('@n', 'int')");

    public static readonly IReadOnlyList<SentenciaEscritura> Todas = [Agregar, Quitar, Restaurar, CambiarPrecio, Mover, Llenar];

    /// <summary>
    /// INSERT sin duplicados, todo en una sola sentencia (el GUID lo pone la base: es IDENTITY).
    /// «SELECT sin FROM» con WHERE: si ya hay una fila vigente igual, no devuelve ninguna fila y no inserta.
    /// </summary>
    private static string ConstruirAgregar()
    {
        var columnas = new List<string>();   // GUID no va: la columna es autonumérica (IDENTITY, semilla 1)
        var valores = new List<string>();
        void Poner(string c, string v) { columnas.Add(c); valores.Add(v); }
        for (int i = 1; i <= 30; i++) Poner($"World{i}", "1");   // en todos los mundos: sirve con cualquier WorldID
        Poner("SortNumber", "0"); Poner("NeedMemberID", "-1");
        Poner("SellType", "@t"); Poner("SellType1", "@t1"); Poner("SellType2", "@t2");
        Poner("Sell_BeginTime", $"'{InicioNormal}'"); Poner("Sell_EndTime", $"'{FinNormal}'");
        Poner("Sell_Count", "0"); Poner("Sell_MaxCount", "0");
        Poner("Sell_Cost", "@diamantes"); Poner("Sell_Cost_Bonus", "@bonificacion"); Poner("Sell_Cost_Free", "@gratis"); Poner("Sell_Get_Bonus", "0");
        Poner("Icon", "0"); Poner("Item_DisplayerObjID", "0"); Poner("Item_Name", "N''"); Poner("Item_Note", "N''");
        for (int i = 1; i <= 8; i++) Poner($"Item_OrgObjID{i}", i == 1 ? "@objeto" : "0");
        for (int i = 1; i <= 8; i++) Poner($"Item_Count{i}", i == 1 ? "1" : "0");
        Poner("Gamble_Count", "0");
        for (int i = 1; i <= 8; i++) Poner($"Gamble_Rate{i}", "0");
        Poner("EffectDay", "-1");

        return $"INSERT INTO dbo.NewShopInfo ({string.Join(", ", columnas)}) OUTPUT inserted.GUID AS GUID " +
               $"SELECT {string.Join(", ", valores)} WHERE NOT EXISTS (SELECT 1 FROM dbo.NewShopInfo d WITH (UPDLOCK, HOLDLOCK) " +
               $"WHERE d.Item_OrgObjID1 = @objeto AND d.SellType = @t AND d.SellType1 = @t1 AND d.SellType2 = @t2 AND d.Sell_EndTime > '{FinQuitado}')";
    }
}
