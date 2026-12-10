using Microsoft.Data.SqlClient;
using RunesOfMods.Nucleo;
using RunesOfMods.Nucleo.Datos;

namespace RunesOfMods.App;

/// <summary>
/// SQL Server con la sesión de Windows de Wilo (TRD, Datos). Solo lectura: toda consulta pasa
/// antes por ConsultaSegura en el núcleo. No guarda ninguna clave.
/// </summary>
internal sealed class BaseSqlServer(string instancia) : IBaseDeDatos
{
    public async Task<IReadOnlyList<Fila>> ConsultarAsync(string baseDeDatos, string sql, IReadOnlyList<Parametro> parametros, CancellationToken ct = default)
    {
        ConsultaSegura.Validar(baseDeDatos, sql);
        var cadena = new SqlConnectionStringBuilder
        {
            DataSource = instancia,
            InitialCatalog = baseDeDatos,
            IntegratedSecurity = true,
            Encrypt = SqlConnectionEncryptOption.Optional,   // SQL Server local, sin certificado
            TrustServerCertificate = true,
            ConnectTimeout = 5,
            ApplicationName = "RunesOfMods",
            ApplicationIntent = ApplicationIntent.ReadOnly,
        }.ConnectionString;

        try
        {
            await using var cn = new SqlConnection(cadena);
            await cn.OpenAsync(ct);
            await using var cmd = cn.CreateCommand();
            cmd.CommandText = sql;
            cmd.CommandTimeout = 30;
            foreach (var p in parametros) cmd.Parameters.AddWithValue(p.Nombre, p.Valor);

            var filas = new List<Fila>();
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                var valores = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < r.FieldCount; i++)
                    valores[r.GetName(i)] = r.IsDBNull(i) ? null : r.GetValue(i);
                filas.Add(new Fila(valores));
            }
            return filas;
        }
        catch (SqlException e)
        {
            // Errores de conexión: 2, 53, -1 (no se encontró la instancia), 26 (no se halló el servidor), 258 (tiempo de espera).
            bool apagada = e.Number is 2 or 53 or -1 or 26 or 258 or 10061;
            // Pasajeros: 596 (sesión en «kill state», justo después de encender la base; 21 y 22 nov 2026),
            // 233, 10053 y 10054 (conexión cortada) y 4060 (la base todavía se está abriendo).
            // La conexión vieja queda en el grupo de conexiones: se vacía para que el reintento abra una nueva.
            bool pasajero = e.Number is 596 or 233 or 10053 or 10054 or 4060;
            if (pasajero) SqlConnection.ClearAllPools();
            var frase = apagada
                ? Tx.T("base.apagada")
                : Tx.T("base.error");
            throw new ErrorBaseDeDatos(frase, $"SqlException {e.Number}: {e.Message}", apagada, pasajero);
        }
    }
}
