using System.Globalization;
using Microsoft.Data.SqlClient;
using PuntoVentaWeb.Models;

namespace PuntoVentaWeb.Services
{
    public class ReporteVentasService
    {
        private readonly string _connectionString;

        public ReporteVentasService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("SQL");
        }
        private decimal ParseDecimalSeguro(object? valor)
        {
            if (valor == null || valor == DBNull.Value)
                return 0m;

            string texto = valor.ToString()!.Replace("$", "").Replace(",", "").Trim();

            if (decimal.TryParse(texto, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal resultado))
                return resultado;

            return 0m;
        }

        public async Task<List<VentaReporte>> ObtenerVentasPorFecha(DateTime fecha, bool consultaVentasB)
        {
            var lista = new List<VentaReporte>();
            DateTime fechaInicio = fecha.Date;
            DateTime fechaFin = fecha.Date.AddDays(1).AddSeconds(-1);

            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = consultaVentasB
                ? @"SELECT Id, Monto, Fecha, FolioB AS Folio, Estatus, Descuento, Pago AS TipoPago, FolioA 
                    FROM VentasB 
                    WHERE Fecha >= @FechaInicio AND Fecha <= @FechaFin
                    ORDER BY Fecha DESC"
                : @"SELECT 
                        V.Id, 
                        V.Monto, 
                        V.Fecha, 
                        V.Folio, 
                        V.Estatus, 
                        V.Descuento, 
                        V.Pago AS TipoPago,
                        ISNULL((SELECT SUM(TRY_CAST(REPLACE(Monto,'$','') AS DECIMAL(18,2))) FROM VentasPagos WHERE FolioVenta = V.Folio AND MetodoPago = '01=EFECTIVO'), 0) AS Efectivo,
                        ISNULL((SELECT SUM(TRY_CAST(REPLACE(Monto,'$','') AS DECIMAL(18,2))) FROM VentasPagos WHERE FolioVenta = V.Folio AND MetodoPago LIKE '%TARJETA%'), 0) AS Tarjeta,
                        ISNULL((SELECT SUM(TRY_CAST(REPLACE(Monto,'$','') AS DECIMAL(18,2))) FROM VentasPagos WHERE FolioVenta = V.Folio AND MetodoPago = '03=TRANFERENCIA ELECTRONICA DE FONDOS'), 0) AS Transferencia
                    FROM Ventas V 
                    WHERE Fecha >= @FechaInicio AND Fecha <= @FechaFin
                    ORDER BY Fecha DESC";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@FechaInicio", fechaInicio);
            cmd.Parameters.AddWithValue("@FechaFin", fechaFin);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var item = new VentaReporte
                {
                    Id = reader.GetInt32(reader.GetOrdinal("Id")),
                    Monto = ParseDecimalSeguro(reader["Monto"]),
                    Fecha = reader["Fecha"] != DBNull.Value ? Convert.ToDateTime(reader["Fecha"]) : DateTime.MinValue,
                    Folio = reader["Folio"]?.ToString() ?? "",
                    Estatus = reader["Estatus"]?.ToString() ?? "",
                    Descuento = ParseDecimalSeguro(reader["Descuento"]),
                    TipoPago = reader["TipoPago"]?.ToString() ?? ""
                };

                if (consultaVentasB)
                {
                    item.FolioA = reader["FolioA"]?.ToString();
                }
                else
                {
                    item.Efectivo = ParseDecimalSeguro(reader["Efectivo"]);
                    item.Tarjeta = ParseDecimalSeguro(reader["Tarjeta"]);
                    item.Transferencia = ParseDecimalSeguro(reader["Transferencia"]);
                }

                lista.Add(item);
            }

            return lista;
        }
        public async Task<VentaDetalladaInfo> ObtenerDetalleVentaAsync(VentaReporte ventaBase, bool consultaVentasB)
        {
            string folioVisual = ventaBase.Folio;
            string folioBaseDatos = (consultaVentasB && !string.IsNullOrWhiteSpace(ventaBase.FolioA))
                ? ventaBase.FolioA
                : ventaBase.Folio;

            var detalle = new VentaDetalladaInfo
            {
                FolioVisual = folioVisual,
                FolioConsulta = folioBaseDatos,
                Fecha = ventaBase.Fecha,
                Estatus = ventaBase.Estatus,
                Descuento = ventaBase.Descuento,
                TipoPago = ventaBase.TipoPago,
                MontoTotal = ventaBase.Monto
            };

            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            // 1. Obtener partidas de VentasContado (mismos índices que tu DataGridView: [0]=Id, [2]=IdProducto, [3]=Cantidad, [4]=Nombre, [5]=MontoTotal, [6]=ClienteId)
            int? clienteId = null;
            string queryProductos = "SELECT * FROM VentasContado WHERE FolioVenta = @FolioVenta";

            using (var cmdProd = new SqlCommand(queryProductos, conn))
            {
                cmdProd.Parameters.AddWithValue("@FolioVenta", folioBaseDatos);
                using var reader = await cmdProd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    if (clienteId == null && reader.FieldCount > 6 && reader[6] != DBNull.Value)
                    {
                        if (int.TryParse(reader[6].ToString(), out int cId))
                            clienteId = cId;
                    }

                    detalle.Productos.Add(new VentaProductoItem
                    {
                        Id = reader[0] != DBNull.Value ? Convert.ToInt32(reader[0]) : 0,
                        IdProducto = reader.FieldCount > 2 ? reader[2]?.ToString() ?? "" : "",
                        Cantidad = reader.FieldCount > 3 ? ParseDecimalSeguro(reader[3]) : 0,
                        Nombre = reader.FieldCount > 4 ? reader[4]?.ToString() ?? "" : "",
                        MontoTotal = reader.FieldCount > 5 ? ParseDecimalSeguro(reader[5]) : 0,
                        Utilidad = HasColumn(reader, "Utilidad") ? ParseDecimalSeguro(reader["Utilidad"]) : 0
                    });
                }
            }

            // 2. Obtener Cliente y Dirección (si hay partidas y ClienteId válido)
            if (detalle.Productos.Count > 0 && clienteId.HasValue)
            {
                string queryCliente = "SELECT * FROM Clientes WHERE Id = @ClienteId";
                using var cmdCli = new SqlCommand(queryCliente, conn);
                cmdCli.Parameters.AddWithValue("@ClienteId", clienteId.Value);

                using var readerCli = await cmdCli.ExecuteReaderAsync();
                if (await readerCli.ReadAsync())
                {
                    detalle.Cliente = readerCli.FieldCount > 1 && !string.IsNullOrWhiteSpace(readerCli[1]?.ToString())
                        ? readerCli[1].ToString()!
                        : "PUBLICO EN GENERAL";
                    detalle.Direccion = readerCli.FieldCount > 3 ? readerCli[3]?.ToString() ?? "" : "";
                }
            }

            // 3. Buscar Datos Extra y Observaciones en Cotizaciones (misma limpieza exacta de frmVentaDetallada)
            string queryCot = "SELECT TOP 1 Datos, Observaciones FROM Cotizaciones WHERE Observaciones LIKE @Busqueda";
            using (var cmdCot = new SqlCommand(queryCot, conn))
            {
                cmdCot.Parameters.AddWithValue("@Busqueda", $"%FOLIO: {folioVisual}%");
                using var readerCot = await cmdCot.ExecuteReaderAsync();
                if (await readerCot.ReadAsync())
                {
                    string datosExtra = readerCot["Datos"]?.ToString() ?? "";
                    string observaciones = readerCot["Observaciones"]?.ToString() ?? "";

                    if (observaciones.Contains("[VENTA REALIZADA FOLIO:"))
                    {
                        int index = observaciones.IndexOf("[VENTA REALIZADA FOLIO:");
                        observaciones = observaciones.Substring(0, index).Trim();
                        if (observaciones.EndsWith("|"))
                            observaciones = observaciones.TrimEnd('|').Trim();
                    }

                    if (observaciones.StartsWith("HISTORIAL OCULTO"))
                    {
                        if (observaciones.Contains(";"))
                        {
                            int indexPuntoComa = observaciones.IndexOf(";");
                            observaciones = observaciones.Substring(indexPuntoComa + 1).Trim();
                        }
                        else
                        {
                            observaciones = "";
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(datosExtra))
                    {
                        detalle.DatosCotizacion = datosExtra.Replace(";", "   |   ");
                    }

                    detalle.Observaciones = observaciones;
                }
            }

            return detalle;
        }

        private static bool HasColumn(SqlDataReader reader, string columnName)
        {
            for (int i = 0; i < reader.FieldCount; i++)
            {
                if (reader.GetName(i).Equals(columnName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }
}