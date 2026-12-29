using System.Data;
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

        private static decimal LeerDecimal(SqlDataReader reader, string columna)
        {
            object valor = reader[columna];
            if (valor == null || valor == DBNull.Value)
                return 0m;

            return Convert.ToDecimal(valor, CultureInfo.InvariantCulture);
        }

        private static string ImporteNormalizadoSql(string campo)
        {
            return $"COALESCE(TRY_CONVERT(DECIMAL(18,2), REPLACE(REPLACE(LTRIM(RTRIM(ISNULL({campo}, '0'))), '$', ''), ',', '')), 0)";
        }

        private static string EstatusNormalizadoSql(string campo)
        {
            return $"ISNULL(NULLIF(UPPER(LTRIM(RTRIM({campo}))), ''), 'SIN ESTATUS')";
        }

        private static string MetodoPagoNormalizadoSql(string campo)
        {
            string valor = $"UPPER(LTRIM(RTRIM(ISNULL({campo}, ''))))";

            return $@"CASE
                WHEN {valor} = '' THEN 'Sin método'
                WHEN {valor} LIKE '%EFECTIVO%' OR {valor} LIKE '01=%' THEN 'Efectivo'
                WHEN {valor} LIKE '%TARJETA%' OR {valor} LIKE '04=%' OR {valor} LIKE '28=%' THEN 'Tarjeta'
                WHEN {valor} LIKE '%TRANSFERENCIA%' OR {valor} LIKE '%TRANFERENCIA%' OR {valor} LIKE '03=%' THEN 'Transferencia'
                WHEN {valor} LIKE '%MIXTO%' THEN 'Mixto'
                WHEN {valor} LIKE '%CHEQUE%' THEN 'Cheque'
                ELSE 'Otros'
            END";
        }

        private static string ObtenerOrdenSql(string? orden, bool descendente)
        {
            string columna = (orden ?? "fecha").Trim().ToLowerInvariant();
            string expresion = columna switch
            {
                "folio" => "F.Folio",
                "estatus" => "F.Estatus",
                "cajero" => "F.Cajero",
                "tipopago" => "F.TipoPagoNormalizado",
                "descuento" => "F.Descuento",
                "monto" => "F.Monto",
                "efectivo" => "ISNULL(P.Efectivo, 0)",
                "tarjeta" => "ISNULL(P.Tarjeta, 0)",
                "transferencia" => "ISNULL(P.Transferencia, 0)",
                _ => "F.Fecha"
            };

            string direccion = descendente ? "DESC" : "ASC";
            return $"{expresion} {direccion}, F.Id DESC";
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
        public async Task<ReporteVentasResultado> ObtenerReporteAsync(ReporteVentasFiltro filtro)
        {
            var resultado = new ReporteVentasResultado();

            DateTime fechaInicio = filtro.FechaInicio.Date;
            DateTime fechaFinExclusiva = filtro.FechaFin.Date.AddDays(1);
            bool sinPaginacion = filtro.TamanoPagina <= 0;
            int pagina = Math.Max(1, filtro.Pagina);
            int tamanoPagina = sinPaginacion ? 0 : Math.Clamp(filtro.TamanoPagina, 1, 200);
            int offset = sinPaginacion ? 0 : (pagina - 1) * tamanoPagina;
            string ordenSql = ObtenerOrdenSql(filtro.Orden, filtro.Descendente);
            string paginacionSql = sinPaginacion
                ? string.Empty
                : "OFFSET @Offset ROWS FETCH NEXT @TamanoPagina ROWS ONLY";

            string importeVenta = ImporteNormalizadoSql("V.Monto");
            string importeDescuento = ImporteNormalizadoSql("V.Descuento");
            string estatusNormalizado = EstatusNormalizadoSql("V.Estatus");
            string tipoPagoNormalizado = MetodoPagoNormalizadoSql("V.Pago");
            string importePago = ImporteNormalizadoSql("VP.Monto");
            string tipoPagoDetalle = MetodoPagoNormalizadoSql("VP.MetodoPago");

            var pagosPorMetodo = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            var ventasPorDia = new Dictionary<DateTime, (decimal Importe, int Tickets)>();
            var ventasPorHora = new Dictionary<int, (decimal Importe, int Tickets)>();

            string query = $@"
DECLARE @VentasReporte TABLE (
    Id INT NOT NULL,
    Monto DECIMAL(18,2) NOT NULL,
    Fecha DATETIME NULL,
    Folio NVARCHAR(255) NOT NULL,
    Estatus NVARCHAR(255) NOT NULL,
    Descuento DECIMAL(18,2) NOT NULL,
    TipoPago NVARCHAR(255) NOT NULL,
    TipoPagoNormalizado NVARCHAR(255) NOT NULL,
    Cajero NVARCHAR(255) NOT NULL,
    EsCancelado BIT NOT NULL
);

DECLARE @DetalleReporte TABLE (
    FolioVenta NVARCHAR(100) NULL,
    IdProducto NVARCHAR(255) NULL,
    Producto NVARCHAR(255) NULL,
    Cantidad DECIMAL(18,2) NOT NULL,
    MontoTotal DECIMAL(18,4) NOT NULL,
    Categoria NVARCHAR(255) NULL,
    TotalDetalle DECIMAL(18,4) NOT NULL,
    MontoCabecera DECIMAL(18,2) NOT NULL
);

;WITH VentasBase AS (
    SELECT
        V.Id,
        {importeVenta} AS Monto,
        V.Fecha,
        ISNULL(V.Folio, '') AS Folio,
        ISNULL(V.Estatus, '') AS Estatus,
        {estatusNormalizado} AS EstatusNormalizado,
        {importeDescuento} AS Descuento,
        ISNULL(V.Pago, '') AS TipoPago,
        {tipoPagoNormalizado} AS TipoPagoNormalizado,
        COALESCE(
            NULLIF(LTRIM(RTRIM(VC.Cajero)), ''),
            NULLIF(LTRIM(RTRIM(VC.Usuario)), ''),
            'Sin cajero'
        ) AS Cajero,
        CASE WHEN {estatusNormalizado} = 'CANCELADO' THEN CAST(1 AS BIT) ELSE CAST(0 AS BIT) END AS EsCancelado
    FROM Ventas V
    LEFT JOIN (
        SELECT
            FolioVenta,
            MAX(NULLIF(LTRIM(RTRIM(Cajero)), '')) AS Cajero,
            MAX(NULLIF(LTRIM(RTRIM(Usuario)), '')) AS Usuario
        FROM VentasCajero
        GROUP BY FolioVenta
    ) VC ON VC.FolioVenta = V.Folio
    WHERE V.Fecha >= @FechaInicio
      AND V.Fecha < @FechaFinExclusiva
),
VentasFiltradas AS (
    SELECT *
    FROM VentasBase
    WHERE (@Folio IS NULL OR CHARINDEX(@Folio, Folio) > 0)
      AND (@Estatus IS NULL OR EstatusNormalizado = @Estatus)
      AND (@TipoPago IS NULL OR TipoPagoNormalizado = @TipoPago)
      AND (@Cajero IS NULL OR Cajero = @Cajero)
)
INSERT INTO @VentasReporte (
    Id, Monto, Fecha, Folio, Estatus, Descuento,
    TipoPago, TipoPagoNormalizado, Cajero, EsCancelado
)
SELECT
    Id, Monto, Fecha, Folio, Estatus, Descuento,
    TipoPago, TipoPagoNormalizado, Cajero, EsCancelado
FROM VentasFiltradas;

SELECT
    COUNT(*) AS TotalRegistros,
    ISNULL(SUM(CASE WHEN EsCancelado = 0 THEN Monto ELSE 0 END), 0) AS TotalVendido,
    ISNULL(SUM(CASE WHEN EsCancelado = 0 THEN 1 ELSE 0 END), 0) AS TicketsActivos,
    ISNULL(SUM(CASE WHEN EsCancelado = 1 THEN 1 ELSE 0 END), 0) AS TicketsCancelados,
    ISNULL(SUM(CASE WHEN EsCancelado = 0 THEN Descuento ELSE 0 END), 0) AS TotalDescuentos,
    MAX(CASE WHEN EsCancelado = 0 THEN Monto END) AS VentaMaxima,
    MIN(CASE WHEN EsCancelado = 0 THEN Monto END) AS VentaMinima
FROM @VentasReporte;

SELECT
    F.Id,
    F.Monto,
    F.Fecha,
    F.Folio,
    F.Estatus,
    F.Descuento,
    F.TipoPago,
    F.TipoPagoNormalizado,
    F.Cajero,
    CASE
        WHEN P.TieneDetalle = 0 AND F.TipoPagoNormalizado = 'Efectivo' THEN F.Monto
        WHEN P.TieneDetalle > 0 THEN ISNULL(P.Efectivo, 0)
        ELSE 0
    END AS Efectivo,
    CASE
        WHEN P.TieneDetalle = 0 AND F.TipoPagoNormalizado = 'Tarjeta' THEN F.Monto
        WHEN P.TieneDetalle > 0 THEN ISNULL(P.Tarjeta, 0)
        ELSE 0
    END AS Tarjeta,
    CASE
        WHEN P.TieneDetalle = 0 AND F.TipoPagoNormalizado = 'Transferencia' THEN F.Monto
        WHEN P.TieneDetalle > 0 THEN ISNULL(P.Transferencia, 0)
        ELSE 0
    END AS Transferencia
FROM @VentasReporte F
OUTER APPLY (
    SELECT
        COUNT(*) AS TieneDetalle,
        SUM(CASE WHEN {tipoPagoDetalle} = 'Efectivo' THEN {importePago} ELSE 0 END) AS Efectivo,
        SUM(CASE WHEN {tipoPagoDetalle} = 'Tarjeta' THEN {importePago} ELSE 0 END) AS Tarjeta,
        SUM(CASE WHEN {tipoPagoDetalle} = 'Transferencia' THEN {importePago} ELSE 0 END) AS Transferencia
    FROM VentasPagos VP
    WHERE VP.FolioVenta = F.Folio
) P
ORDER BY {ordenSql}
{paginacionSql};

;WITH PagosVenta AS (
    SELECT
        F.Folio,
        {tipoPagoDetalle} AS Metodo,
        SUM({importePago}) AS Importe
    FROM @VentasReporte F
    INNER JOIN VentasPagos VP ON VP.FolioVenta = F.Folio
    WHERE F.EsCancelado = 0
    GROUP BY F.Folio, {tipoPagoDetalle}

    UNION ALL

    SELECT
        F.Folio,
        F.TipoPagoNormalizado AS Metodo,
        F.Monto AS Importe
    FROM @VentasReporte F
    WHERE F.EsCancelado = 0
      AND NOT EXISTS (
          SELECT 1
          FROM VentasPagos VP
          WHERE VP.FolioVenta = F.Folio
      )
)
SELECT
    Metodo AS TipoPagoNormalizado,
    ISNULL(SUM(Importe), 0) AS Total
FROM PagosVenta
GROUP BY Metodo;

SELECT
    CAST(F.Fecha AS DATE) AS Dia,
    ISNULL(SUM(F.Monto), 0) AS Importe,
    COUNT(*) AS Tickets
FROM @VentasReporte F
WHERE F.EsCancelado = 0
GROUP BY CAST(F.Fecha AS DATE)
ORDER BY Dia;

SELECT
    DATEPART(HOUR, F.Fecha) AS Hora,
    ISNULL(SUM(F.Monto), 0) AS Importe,
    COUNT(*) AS Tickets
FROM @VentasReporte F
WHERE F.EsCancelado = 0
GROUP BY DATEPART(HOUR, F.Fecha)
ORDER BY Hora;

;WITH DetalleVentas AS (
    SELECT
        D.FolioVenta,
        D.IdProducto,
        D.Producto,
        CAST(ISNULL(D.Cantidad, 0) AS DECIMAL(18,2)) AS Cantidad,
        ISNULL(D.MontoTotal, 0) AS MontoTotal,
        D.Categoria,
        SUM(ISNULL(D.MontoTotal, 0)) OVER (PARTITION BY D.FolioVenta) AS TotalDetalle,
        F.Monto AS MontoCabecera
    FROM VentasContado D
    INNER JOIN @VentasReporte F ON F.Folio = D.FolioVenta
    WHERE F.EsCancelado = 0
)
INSERT INTO @DetalleReporte (
    FolioVenta, IdProducto, Producto, Cantidad, MontoTotal,
    Categoria, TotalDetalle, MontoCabecera
)
SELECT
    FolioVenta, IdProducto, Producto, Cantidad, MontoTotal,
    Categoria, TotalDetalle, MontoCabecera
FROM DetalleVentas;

SELECT TOP 10
    DR.IdProducto,
    COALESCE(
        NULLIF(MAX(NULLIF(LTRIM(RTRIM(DR.Producto)), '')), ''),
        NULLIF(MAX(NULLIF(LTRIM(RTRIM(I.Nombre)), '')), ''),
        'Sin producto'
    ) AS Producto,
    CAST(SUM(DR.Cantidad) AS DECIMAL(18,2)) AS Cantidad,
    CAST(SUM(
        CASE
            WHEN DR.TotalDetalle <> 0 THEN DR.MontoTotal * DR.MontoCabecera / DR.TotalDetalle
            ELSE 0
        END
    ) AS DECIMAL(18,2)) AS Importe
FROM @DetalleReporte DR
LEFT JOIN Inventario I ON I.Id = DR.IdProducto
GROUP BY DR.IdProducto
ORDER BY CAST(SUM(DR.Cantidad) AS DECIMAL(18,2)) DESC,
         CAST(SUM(
             CASE
                 WHEN DR.TotalDetalle <> 0 THEN DR.MontoTotal * DR.MontoCabecera / DR.TotalDetalle
                 ELSE 0
             END
         ) AS DECIMAL(18,2)) DESC;

SELECT
    F.Cajero,
    COUNT(*) AS Tickets,
    ISNULL(SUM(F.Monto), 0) AS Importe
FROM @VentasReporte F
WHERE F.EsCancelado = 0
GROUP BY F.Cajero
ORDER BY Importe DESC, F.Cajero;

SELECT TOP 10
    COALESCE(
        NULLIF(LTRIM(RTRIM(DR.Categoria)), ''),
        NULLIF(LTRIM(RTRIM(I.Categoria)), ''),
        'Sin categoría'
    ) AS Categoria,
    CAST(SUM(
        CASE
            WHEN DR.TotalDetalle <> 0 THEN DR.MontoTotal * DR.MontoCabecera / DR.TotalDetalle
            ELSE 0
        END
    ) AS DECIMAL(18,2)) AS Importe
FROM @DetalleReporte DR
LEFT JOIN Inventario I ON I.Id = DR.IdProducto
GROUP BY COALESCE(
    NULLIF(LTRIM(RTRIM(DR.Categoria)), ''),
    NULLIF(LTRIM(RTRIM(I.Categoria)), ''),
    'Sin categoría'
)
ORDER BY CAST(SUM(
    CASE
        WHEN DR.TotalDetalle <> 0 THEN DR.MontoTotal * DR.MontoCabecera / DR.TotalDetalle
        ELSE 0
    END
) AS DECIMAL(18,2)) DESC;
";

            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            using var cmd = new SqlCommand(query, conn);
            cmd.CommandTimeout = 60;
            cmd.Parameters.Add("@FechaInicio", SqlDbType.DateTime).Value = fechaInicio;
            cmd.Parameters.Add("@FechaFinExclusiva", SqlDbType.DateTime).Value = fechaFinExclusiva;
            cmd.Parameters.Add("@Folio", SqlDbType.NVarChar, 255).Value =
                string.IsNullOrWhiteSpace(filtro.Folio) ? DBNull.Value : filtro.Folio.Trim();
            cmd.Parameters.Add("@Estatus", SqlDbType.NVarChar, 255).Value =
                string.IsNullOrWhiteSpace(filtro.Estatus)
                    ? DBNull.Value
                    : filtro.Estatus.Trim().ToUpperInvariant();
            cmd.Parameters.Add("@TipoPago", SqlDbType.NVarChar, 255).Value =
                string.IsNullOrWhiteSpace(filtro.TipoPago) ? DBNull.Value : filtro.TipoPago.Trim();
            cmd.Parameters.Add("@Cajero", SqlDbType.NVarChar, 255).Value =
                string.IsNullOrWhiteSpace(filtro.Cajero) ? DBNull.Value : filtro.Cajero.Trim();
            if (!sinPaginacion)
            {
                cmd.Parameters.Add("@Offset", SqlDbType.Int).Value = offset;
                cmd.Parameters.Add("@TamanoPagina", SqlDbType.Int).Value = tamanoPagina;
            }

            using var reader = await cmd.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                resultado.TotalRegistros = Convert.ToInt32(reader["TotalRegistros"]);
                resultado.Kpis.TotalVendido = LeerDecimal(reader, "TotalVendido");
                resultado.Kpis.TicketsActivos = Convert.ToInt32(reader["TicketsActivos"]);
                resultado.Kpis.TicketsCancelados = Convert.ToInt32(reader["TicketsCancelados"]);
                resultado.Kpis.TotalDescuentos = LeerDecimal(reader, "TotalDescuentos");
                resultado.Kpis.VentaMaxima = LeerDecimal(reader, "VentaMaxima");
                resultado.Kpis.VentaMinima = LeerDecimal(reader, "VentaMinima");
            }

            if (await reader.NextResultAsync())
            {
                while (await reader.ReadAsync())
                {
                    resultado.Ventas.Add(new VentaReporte
                    {
                        Id = Convert.ToInt32(reader["Id"]),
                        Monto = LeerDecimal(reader, "Monto"),
                        Fecha = reader["Fecha"] != DBNull.Value
                            ? Convert.ToDateTime(reader["Fecha"])
                            : DateTime.MinValue,
                        Folio = reader["Folio"]?.ToString() ?? string.Empty,
                        Estatus = reader["Estatus"]?.ToString() ?? string.Empty,
                        Descuento = LeerDecimal(reader, "Descuento"),
                        TipoPago = reader["TipoPago"]?.ToString() ?? string.Empty,
                        TipoPagoNormalizado = reader["TipoPagoNormalizado"]?.ToString() ?? string.Empty,
                        Cajero = reader["Cajero"]?.ToString() ?? "Sin cajero",
                        Efectivo = LeerDecimal(reader, "Efectivo"),
                        Tarjeta = LeerDecimal(reader, "Tarjeta"),
                        Transferencia = LeerDecimal(reader, "Transferencia")
                    });
                }
            }

            if (await reader.NextResultAsync())
            {
                while (await reader.ReadAsync())
                {
                    string grupo = reader["TipoPagoNormalizado"]?.ToString() ?? string.Empty;
                    decimal total = LeerDecimal(reader, "Total");

                    switch (grupo)
                    {
                        case "Efectivo":
                            resultado.Kpis.TotalEfectivo = total;
                            break;
                        case "Tarjeta":
                            resultado.Kpis.TotalTarjeta = total;
                            break;
                        case "Transferencia":
                            resultado.Kpis.TotalTransferencia = total;
                            break;
                    }

                    string clave = grupo is "Efectivo" or "Tarjeta" or "Transferencia"
                        ? grupo
                        : "Otros métodos";

                    pagosPorMetodo[clave] = pagosPorMetodo.GetValueOrDefault(clave) + total;
                }
            }

            if (await reader.NextResultAsync())
            {
                while (await reader.ReadAsync())
                {
                    DateTime dia = Convert.ToDateTime(reader["Dia"]).Date;
                    ventasPorDia[dia] = (LeerDecimal(reader, "Importe"), Convert.ToInt32(reader["Tickets"]));
                }
            }

            if (await reader.NextResultAsync())
            {
                while (await reader.ReadAsync())
                {
                    int hora = Convert.ToInt32(reader["Hora"]);
                    ventasPorHora[hora] = (LeerDecimal(reader, "Importe"), Convert.ToInt32(reader["Tickets"]));
                }
            }

            if (await reader.NextResultAsync())
            {
                while (await reader.ReadAsync())
                {
                    resultado.ProductosMasVendidos.Add(new ProductoMasVendido
                    {
                        IdProducto = reader["IdProducto"]?.ToString() ?? string.Empty,
                        Producto = reader["Producto"]?.ToString() ?? "Sin producto",
                        Cantidad = LeerDecimal(reader, "Cantidad"),
                        Importe = LeerDecimal(reader, "Importe")
                    });
                }
            }

            if (await reader.NextResultAsync())
            {
                while (await reader.ReadAsync())
                {
                    resultado.VentasPorCajero.Add(new VentaPorCajero
                    {
                        Cajero = reader["Cajero"]?.ToString() ?? "Sin cajero",
                        Tickets = Convert.ToInt32(reader["Tickets"]),
                        Importe = LeerDecimal(reader, "Importe")
                    });
                }
            }

            if (await reader.NextResultAsync())
            {
                while (await reader.ReadAsync())
                {
                    resultado.VentasPorCategoria.Add(new VentaPorCategoria
                    {
                        Categoria = reader["Categoria"]?.ToString() ?? "Sin categoría",
                        Importe = LeerDecimal(reader, "Importe")
                    });
                }
            }

            decimal totalPagos = pagosPorMetodo.Values.Sum();
            foreach (string metodo in new[] { "Efectivo", "Tarjeta", "Transferencia", "Otros métodos" })
            {
                if (!pagosPorMetodo.TryGetValue(metodo, out decimal importe) || importe <= 0)
                    continue;

                resultado.VentasPorMetodoPago.Add(new VentaPorMetodoPago
                {
                    Metodo = metodo,
                    Importe = importe,
                    Porcentaje = totalPagos > 0
                        ? Math.Round(importe / totalPagos * 100m, 2)
                        : 0m
                });
            }

            for (DateTime dia = fechaInicio; dia < fechaFinExclusiva; dia = dia.AddDays(1))
            {
                decimal importe = 0m;
                int tickets = 0;

                if (ventasPorDia.TryGetValue(dia, out var datoDia))
                {
                    importe = datoDia.Importe;
                    tickets = datoDia.Tickets;
                }

                resultado.VentasPorDia.Add(new VentaPorDia
                {
                    Fecha = dia,
                    Importe = importe,
                    Tickets = tickets
                });
            }

            for (int hora = 0; hora < 24; hora++)
            {
                decimal importe = 0m;
                int tickets = 0;

                if (ventasPorHora.TryGetValue(hora, out var datoHora))
                {
                    importe = datoHora.Importe;
                    tickets = datoHora.Tickets;
                }

                resultado.VentasPorHora.Add(new VentaPorHora
                {
                    Hora = hora,
                    Importe = importe,
                    Tickets = tickets
                });
            }

            return resultado;
        }

        public async Task<ReporteVentasOpciones> ObtenerOpcionesFiltroAsync()
        {
            var opciones = new ReporteVentasOpciones();

            string query = $@"
SELECT DISTINCT
    {EstatusNormalizadoSql("V.Estatus")} AS Estatus
FROM Ventas V
ORDER BY Estatus;

SELECT DISTINCT
    {MetodoPagoNormalizadoSql("V.Pago")} AS TipoPago
FROM Ventas V
ORDER BY TipoPago;

SELECT DISTINCT
    COALESCE(
        NULLIF(LTRIM(RTRIM(VC.Cajero)), ''),
        NULLIF(LTRIM(RTRIM(VC.Usuario)), ''),
        'Sin cajero'
    ) AS Cajero
FROM VentasCajero VC
UNION
SELECT 'Sin cajero'
WHERE EXISTS (
    SELECT 1
    FROM Ventas V
    LEFT JOIN VentasCajero VC2 ON VC2.FolioVenta = V.Folio
    WHERE VC2.Id IS NULL
)
ORDER BY Cajero;
";

            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            using var cmd = new SqlCommand(query, conn);
            cmd.CommandTimeout = 60;

            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
                opciones.Estatus.Add(reader["Estatus"]?.ToString() ?? string.Empty);

            if (await reader.NextResultAsync())
            {
                while (await reader.ReadAsync())
                    opciones.TiposPago.Add(reader["TipoPago"]?.ToString() ?? string.Empty);
            }

            if (await reader.NextResultAsync())
            {
                while (await reader.ReadAsync())
                    opciones.Cajeros.Add(reader["Cajero"]?.ToString() ?? string.Empty);
            }

            return opciones;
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