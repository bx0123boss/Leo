using Microsoft.Data.SqlClient;
using PuntoVentaWeb.Models;
using System.Globalization;
using System.Text.RegularExpressions;

namespace PuntoVentaWeb.Services
{
    public class AgendaService
    {
        private readonly string _connectionString;

        public AgendaService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("SQL") ?? "";
        }
        public async Task<List<AgendaApartadoDto>> ObtenerApartadosPorMesAsync(int anio, int mes)
        {
            var resultado = new List<AgendaApartadoDto>();
            var primerDia = new DateTime(anio, mes, 1);
            var ultimoDia = primerDia.AddMonths(1);

            using var conexion = new SqlConnection(_connectionString);
            await conexion.OpenAsync();

            string query = @"
        SELECT 
            a.Id,
            a.Folio,
            a.IdCliente,
            ISNULL(c.Nombre, 'PÚBLICO EN GENERAL') AS NombreCliente,
            a.Fecha,
            a.FechaEntrega,
            a.MontoTotal,
            a.Abono,
            a.Restante
        FROM dbo.Apartados a
        LEFT JOIN dbo.Clientes c ON CAST(a.IdCliente AS VARCHAR(50)) = CAST(c.Id AS VARCHAR(50))
        WHERE COALESCE(a.FechaEntrega, a.Fecha) >= @Inicio 
          AND COALESCE(a.FechaEntrega, a.Fecha) < @Fin
        ORDER BY COALESCE(a.FechaEntrega, a.Fecha) ASC, a.Folio ASC";

            using (var cmd = new SqlCommand(query, conexion))
            {
                cmd.Parameters.AddWithValue("@Inicio", primerDia);
                cmd.Parameters.AddWithValue("@Fin", ultimoDia);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    DateTime fechaRegistro = reader["Fecha"] != DBNull.Value
                        ? Convert.ToDateTime(reader["Fecha"])
                        : DateTime.Now;

                    DateTime? fechaEntrega = reader["FechaEntrega"] != DBNull.Value
                        ? Convert.ToDateTime(reader["FechaEntrega"])
                        : fechaRegistro;

                    decimal restante = reader["Restante"] != DBNull.Value ? Convert.ToDecimal(reader["Restante"]) : 0m;

                    resultado.Add(new AgendaApartadoDto
                    {
                        Id = reader["Id"] != DBNull.Value ? Convert.ToInt32(reader["Id"]) : 0,
                        Folio = reader["Folio"]?.ToString() ?? "",
                        IdCliente = reader["IdCliente"] != DBNull.Value ? Convert.ToInt32(reader["IdCliente"]) : 0,
                        NombreCliente = reader["NombreCliente"]?.ToString() ?? "PÚBLICO EN GENERAL",
                        FechaRegistro = fechaRegistro,
                        FechaEntrega = fechaEntrega,
                        MontoTotal = reader["MontoTotal"] != DBNull.Value ? Convert.ToDecimal(reader["MontoTotal"]) : 0m,
                        Abono = reader["Abono"] != DBNull.Value ? Convert.ToDecimal(reader["Abono"]) : 0m,
                        Restante = restante,
                        Estatus = restante <= 0 ? "LIQUIDADO" : "PENDIENTE"
                    });
                }
            }
            foreach (var apartado in resultado)
            {
                string queryDet = @"
            SELECT Id, IdProducto, Producto, Cantidad, MontoTotal
            FROM dbo.VentasApartados 
            WHERE Id = @IdApartado";

                using var cmdDet = new SqlCommand(queryDet, conexion);
                cmdDet.Parameters.AddWithValue("@IdApartado", apartado.Id);

                using var rDet = await cmdDet.ExecuteReaderAsync();
                while (await rDet.ReadAsync())
                {
                    apartado.Productos.Add(new DetalleApartadoDto
                    {
                        Id = rDet["Id"] != DBNull.Value ? Convert.ToInt32(rDet["Id"]) : 0,
                        IdProducto = rDet["IdProducto"]?.ToString() ?? "",
                        Producto = rDet["Producto"]?.ToString() ?? "",
                        Cantidad = rDet["Cantidad"]?.ToString() ?? "1",
                        MontoTotal = rDet["MontoTotal"] != DBNull.Value ? Convert.ToDecimal(rDet["MontoTotal"]) : 0m,
                        Estatus = apartado.Estatus
                    });
                }
            }

            return resultado;
        }

        public async Task<(bool Exito, string Mensaje)> RegistrarAbonoApartadoAsync(
    string folioApartado,
    decimal montoAbono,
    string formaPago)
        {
            if (montoAbono <= 0)
                return (false, "El monto del abono debe ser mayor a $0.00.");

            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();
            using var tx = conn.BeginTransaction();

            try
            {
                // 1. Verificar si la caja está abierta antes de recibir dinero
                using (var cmdCaja = new SqlCommand("SELECT COUNT(1) FROM Corte WHERE Concepto = 'APERTURA DE CAJA'", conn, tx))
                {
                    int cajaAbierta = Convert.ToInt32(await cmdCaja.ExecuteScalarAsync());
                    if (cajaAbierta == 0)
                    {
                        tx.Rollback();
                        return (false, "La caja está cerrada. Debes realizar la apertura de caja antes de registrar abonos.");
                    }
                }

                // 2. Obtener montos actuales del apartado bloqueando la fila (UPDLOCK)
                decimal montoTotal = 0m;
                decimal abonoActual = 0m;
                string cliente = "";

                using (var cmdGet = new SqlCommand(
                    "SELECT MontoTotal, Abono, NombreCliente FROM Apartados WITH (UPDLOCK) WHERE Folio = @Folio",
                    conn, tx))
                {
                    cmdGet.Parameters.AddWithValue("@Folio", folioApartado);
                    using var reader = await cmdGet.ExecuteReaderAsync();
                    if (!await reader.ReadAsync())
                    {
                        tx.Rollback();
                        return (false, $"No se encontró el apartado #{folioApartado}.");
                    }

                    montoTotal = Convert.ToDecimal(reader["MontoTotal"]);
                    abonoActual = Convert.ToDecimal(reader["Abono"]);
                    cliente = reader["NombreCliente"]?.ToString() ?? "";
                }

                decimal restanteActual = montoTotal - abonoActual;
                if (restanteActual <= 0)
                {
                    tx.Rollback();
                    return (false, "Este apartado ya se encuentra liquidado.");
                }

                if (montoAbono > restanteActual)
                {
                    tx.Rollback();
                    return (false, $"El abono (${montoAbono:N2}) supera el saldo restante (${restanteActual:N2}).");
                }

                decimal nuevoAbono = abonoActual + montoAbono;
                decimal nuevoRestante = montoTotal - nuevoAbono;
                bool quedaLiquidado = nuevoRestante <= 0.009m;

                // 3. Actualizar dbo.Apartados
                // (Si tu tabla Apartados tiene columna Restante o Estatus, descomenta las líneas correspondientes)
                string sqlUpdate = @"
            UPDATE Apartados 
            SET Abono = @NuevoAbono
                --, Restante = @NuevoRestante
                --, Estatus = CASE WHEN @Liquidado = 1 THEN 'LIQUIDADO' ELSE Estatus END
            WHERE Folio = @Folio";

                using (var cmdUpd = new SqlCommand(sqlUpdate, conn, tx))
                {
                    cmdUpd.Parameters.AddWithValue("@NuevoAbono", nuevoAbono);
                    // cmdUpd.Parameters.AddWithValue("@NuevoRestante", Math.Max(0, nuevoRestante));
                    // cmdUpd.Parameters.AddWithValue("@Liquidado", quedaLiquidado ? 1 : 0);
                    cmdUpd.Parameters.AddWithValue("@Folio", folioApartado);
                    await cmdUpd.ExecuteNonQueryAsync();
                }

                // 4. Insertar en dbo.Corte con prefijo 'Abono' para que frmCorte lo clasifique por método de pago
                string conceptoCorte = quedaLiquidado
                    ? $"Abono (Liquidación) apartado folio {folioApartado} - {cliente}"
                    : $"Abono apartado folio {folioApartado} - {cliente}";

                if (conceptoCorte.Length > 150)
                    conceptoCorte = conceptoCorte.Substring(0, 150);

                string sqlCorte = @"
            INSERT INTO Corte (Concepto, Monto, FechaHora, Pago)
            VALUES (@Concepto, @Monto, GETDATE(), @Pago)";

                using (var cmdCorte = new SqlCommand(sqlCorte, conn, tx))
                {
                    cmdCorte.Parameters.AddWithValue("@Concepto", conceptoCorte);
                    cmdCorte.Parameters.AddWithValue("@Monto", montoAbono);
                    cmdCorte.Parameters.AddWithValue("@Pago", formaPago);
                    await cmdCorte.ExecuteNonQueryAsync();
                }

                tx.Commit();
                return (true, quedaLiquidado
                    ? $"¡Apartado #{folioApartado} liquidado con éxito!"
                    : $"Abono de ${montoAbono:N2} registrado al folio #{folioApartado}.");
            }
            catch (Exception ex)
            {
                tx.Rollback();
                return (false, $"Error al registrar el abono: {ex.Message}");
            }
        }
    }
}