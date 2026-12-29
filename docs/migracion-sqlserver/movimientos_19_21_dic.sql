/* ============================================================================
   MOVIMIENTOS DE INVENTARIO POR VENTAS — 19, 20 y 21 de diciembre de 2026
   ----------------------------------------------------------------------------
   Cuántas piezas se movieron en ventas en esos tres días, por día y por
   producto, comparado contra Kardex.

   Criterio: la venta cancelada (VR26591) NO resta piezas — su línea de venta
   y su movimiento de Kardex siguen existiendo, y la devolución está como
   ENTRADA en Kardex. Por eso el neto de inventario = ventas COBRADO.

   Ajusta @Desde y @Hasta (Hasta es EXCLUSIVO) para otro rango.
   ============================================================================ */
DECLARE @Desde datetime = '2026-12-19 00:00:00';
DECLARE @Hasta datetime = '2026-12-22 00:00:00';   -- exclusivo

/* ---------------------------------------------------------------------------
   1) Resumen por día
   --------------------------------------------------------------------------- */
SELECT
    CAST(vc.Fecha AS date)                                                            AS Dia,
    COUNT(*)                                                                          AS Lineas,
    COUNT(DISTINCT v.Folio)                                                           AS Ventas,
    SUM(CASE WHEN UPPER(v.Estatus) = 'COBRADO' THEN vc.Cantidad ELSE 0 END)            AS PiezasVendidas,
    SUM(CASE WHEN UPPER(v.Estatus) = 'CANCELADO' THEN vc.Cantidad ELSE 0 END)          AS PiezasEnCanceladas,
    SUM(CASE WHEN UPPER(v.Estatus) = 'COBRADO' THEN vc.MontoTotal ELSE 0 END)          AS MontoDetalle,
    COUNT(DISTINCT vc.IdProducto)                                                     AS Productos
FROM VentasContado vc
INNER JOIN Ventas v ON v.Folio = vc.FolioVenta
WHERE vc.Fecha >= @Desde AND vc.Fecha < @Hasta
GROUP BY CAST(vc.Fecha AS date)
ORDER BY Dia;

/* ---------------------------------------------------------------------------
   2) Movimiento por producto: ventas vs Kardex vs existencia actual
      Diferencia debe ser 0 (ventas COBRADO contra lo que salió en Kardex).
   --------------------------------------------------------------------------- */
;WITH VentasDias AS (
    SELECT
        vc.IdProducto,
        SUM(CASE WHEN UPPER(v.Estatus) = 'COBRADO'   THEN vc.Cantidad ELSE 0 END) AS PiezasVendidas,
        SUM(CASE WHEN UPPER(v.Estatus) = 'CANCELADO' THEN vc.Cantidad ELSE 0 END) AS PiezasEnCanceladas,
        COUNT(*)                                                                   AS Lineas,
        SUM(CASE WHEN UPPER(v.Estatus) = 'COBRADO'   THEN vc.MontoTotal ELSE 0 END) AS MontoDetalle
    FROM VentasContado vc
    INNER JOIN Ventas v ON v.Folio = vc.FolioVenta
    WHERE vc.Fecha >= @Desde AND vc.Fecha < @Hasta
    GROUP BY vc.IdProducto
),
KardexDias AS (
    SELECT
        k.IdProducto,
        SUM(CASE WHEN UPPER(k.Tipo) = 'SALIDA'
                 THEN CAST(k.ExistenciaAntes AS FLOAT) - CAST(k.ExistenciaDespues AS FLOAT)
                 ELSE 0 END)                                                    AS SalidasKardex,
        SUM(CASE WHEN UPPER(k.Tipo) = 'ENTRADA'
                 THEN CAST(k.ExistenciaDespues AS FLOAT) - CAST(k.ExistenciaAntes AS FLOAT)
                 ELSE 0 END)                                                    AS EntradasKardex,
        SUM(CAST(k.ExistenciaDespues AS FLOAT) - CAST(k.ExistenciaAntes AS FLOAT)) AS NetoKardex
    FROM Kardex k
    WHERE k.Fecha >= @Desde AND k.Fecha < @Hasta
    GROUP BY k.IdProducto
)
SELECT
    vd.IdProducto,
    ISNULL(i.Nombre, vd.IdProducto)                                                   AS Producto,
    CAST(vd.PiezasVendidas AS DECIMAL(18,4))                                          AS PiezasVendidas,
    CAST(vd.PiezasEnCanceladas AS DECIMAL(18,4))                                      AS PiezasEnCanceladas,
    CAST(ISNULL(kd.SalidasKardex, 0) AS DECIMAL(18,4))                                AS SalidasKardex,
    CAST(ISNULL(kd.EntradasKardex, 0) AS DECIMAL(18,4))                               AS EntradasKardex,
    CAST(ISNULL(kd.NetoKardex, 0) AS DECIMAL(18,4))                                   AS NetoKardex,
    CAST(vd.PiezasVendidas + ISNULL(kd.NetoKardex, 0) AS DECIMAL(18,4))               AS Diferencia,
    vd.Lineas,
    CAST(vd.MontoDetalle AS DECIMAL(18,2))                                            AS MontoDetalle,
    CAST(i.Existencia AS FLOAT)                                                       AS ExistenciaActual,
    CAST(ISNULL(CAST(i.Existencia AS FLOAT), 0) + vd.PiezasVendidas AS DECIMAL(18,4)) AS ExistenciaAlInicio
FROM VentasDias vd
LEFT JOIN KardexDias kd ON kd.IdProducto = vd.IdProducto
LEFT JOIN Inventario i  ON i.Id = vd.IdProducto
ORDER BY PiezasVendidas DESC;

/* ---------------------------------------------------------------------------
   3) Totales del rango (una sola fila)
   --------------------------------------------------------------------------- */
SELECT
    COUNT(*)                                                                          AS Lineas,
    COUNT(DISTINCT v.Folio)                                                           AS Ventas,
    COUNT(DISTINCT vc.IdProducto)                                                     AS Productos,
    SUM(CASE WHEN UPPER(v.Estatus) = 'COBRADO'   THEN vc.Cantidad ELSE 0 END)          AS PiezasVendidas,
    SUM(CASE WHEN UPPER(v.Estatus) = 'CANCELADO' THEN vc.Cantidad ELSE 0 END)          AS PiezasEnCanceladas,
    SUM(CASE WHEN UPPER(v.Estatus) = 'COBRADO'   THEN vc.MontoTotal ELSE 0 END)        AS MontoDetalle
FROM VentasContado vc
INNER JOIN Ventas v ON v.Folio = vc.FolioVenta
WHERE vc.Fecha >= @Desde AND vc.Fecha < @Hasta;

/* ---------------------------------------------------------------------------
   4) Detalle línea por línea (folio por folio)
   --------------------------------------------------------------------------- */
SELECT
    v.Fecha,
    v.Folio,
    v.Estatus,
    vc.IdProducto,
    vc.Producto,
    vc.Cantidad,
    vc.MontoTotal,
    vc.Utilidad
FROM Ventas v
INNER JOIN VentasContado vc ON vc.FolioVenta = v.Folio
WHERE v.Fecha >= @Desde AND v.Fecha < @Hasta
ORDER BY v.Fecha, v.Folio, vc.IdProducto;

/* ---------------------------------------------------------------------------
   5) Movimientos de Kardex del rango (salidas y entradas)
   --------------------------------------------------------------------------- */
SELECT
    k.Fecha,
    k.Tipo,
    k.IdProducto,
    k.Descripcion,
    CAST(k.ExistenciaAntes  AS FLOAT)                                                AS ExistenciaAntes,
    CAST(k.ExistenciaDespues AS FLOAT)                                               AS ExistenciaDespues,
    CAST(k.ExistenciaDespues AS FLOAT) - CAST(k.ExistenciaAntes AS FLOAT)             AS Movimiento
FROM Kardex k
WHERE k.Fecha >= @Desde AND k.Fecha < @Hasta
ORDER BY k.Fecha, k.Id;
