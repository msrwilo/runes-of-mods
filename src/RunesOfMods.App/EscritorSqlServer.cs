using Microsoft.Data.SqlClient;
using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Datos;

namespace RunesOfMods.App;

/// <summary>
/// Escritura en SQL Server con la sesión de Windows de Wilo (Tienda, M6). Solo hace dos cosas: un respaldo
/// y las sentencias de la lista cerrada del núcleo (<see cref="SentenciasTienda"/>); cualquier otra se rechaza antes de conectarse.
/// No guarda ninguna clave. Cada sentencia va en su propia transacción.
/// </summary>
internal sealed class EscritorSqlServer(string instancia) : IEscritorBase
{
    private string Cadena(string baseDeDatos) => new SqlConnectionStringBuilder
    {
        DataSource = instancia,
        InitialCatalog = baseDeDatos,
        IntegratedSecurity = true,
        Encrypt = SqlConnectionEncryptOption.Optional,
        TrustServerCertificate = true,
        ConnectTimeout = 5,
        ApplicationName = "RunesOfMods",
    }.ConnectionString;

    public async Task RespaldarAsync(string baseDeDatos, string archivo, CancellationToken ct = default)
    {
        EscrituraSegura.ValidarArchivoDeRespaldo(baseDeDatos, archivo);
        try
        {
            await using var cn = new SqlConnection(Cadena(baseDeDatos));
            await cn.OpenAsync(ct);
            await using var cmd = cn.CreateCommand();
            // El nombre de la base no es un parámetro posible: viene de una lista fija (BasesEscribibles), no de la interfaz.
            cmd.CommandText = $"BACKUP DATABASE [{baseDeDatos}] TO DISK = @archivo WITH COPY_ONLY, CHECKSUM, INIT, FORMAT, NAME = N'RunesOfMods antes de escribir'";
            cmd.Parameters.AddWithValue("@archivo", archivo);
            cmd.CommandTimeout = 300;
            await cmd.ExecuteNonQueryAsync(ct);
        }
        catch (SqlException e) { throw Convertir(e); }
    }

    public async Task<IReadOnlyList<Fila>> EjecutarAsync(SentenciaEscritura sentencia, IReadOnlyList<Parametro> parametros, CancellationToken ct = default)
    {
        EscrituraSegura.Validar(sentencia);
        try
        {
            await using var cn = new SqlConnection(Cadena(sentencia.BaseDeDatos));
            await cn.OpenAsync(ct);
            await using var tx = (SqlTransaction)await cn.BeginTransactionAsync(ct);
            await using var cmd = cn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = sentencia.Sql;
            cmd.CommandTimeout = 30;
            foreach (var p in parametros) cmd.Parameters.AddWithValue(p.Nombre, p.Valor);
            var filas = new List<Fila>();
            await using (var r = await cmd.ExecuteReaderAsync(ct))
                while (await r.ReadAsync(ct))
                {
                    var valores = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < r.FieldCount; i++) valores[r.GetName(i)] = r.IsDBNull(i) ? null : r.GetValue(i);
                    filas.Add(new Fila(valores));
                }
            await tx.CommitAsync(ct);   // si algo falló antes, al salir sin confirmar se deshace solo
            return filas;
        }
        catch (SqlException e) { throw Convertir(e); }
    }

    private static ErrorBaseDeDatos Convertir(SqlException e)
    {
        bool apagada = e.Number is 2 or 53 or -1 or 26 or 258 or 10061;
        bool pasajero = e.Number is 596 or 233 or 10053 or 10054 or 4060;
        if (pasajero) SqlConnection.ClearAllPools();
        return new ErrorBaseDeDatos(apagada ? Tx.T("base.apagada") : Tx.T("base.error"), $"SqlException {e.Number}: {e.Message}", apagada, pasajero);
    }
}
