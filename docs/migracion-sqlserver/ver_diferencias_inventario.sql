/* ============================================================================
   VER DIFERENCIAS DE INVENTARIO DESPUÉS DEL CUADRE
   ----------------------------------------------------------------------------
   1) Lo que sigue descuadrado HOY (Inventario vs último Kardex). Si el cuadre
      ya se aplicó, debe devolver 0 filas.
   2) Lo que ajustó el script (InventarioCuadreLog) — solo si ya se aplicó.
   3) La última foto de diferencias que tomó el script (tmpCuadreInventario).
   4) Ventas 19-21 dic con su existencia actual (control de las ventas).

   Mismo criterio que cuadre_inventario.sql: si el último Kardex es negativo,
   la existencia objetivo es 0 (@PisoCero = 1).
   ============================================================================ */
SET NOCOUNT ON;
DECLARE @PisoCero BIT = 1;

/* ---------------------------------------------------------------------------
   1) Diferencias que quedan HOY
   --------------------------------------------------------------------------- */
PRINT '>> DIFERENCIAS ACTUALES (Inventario vs último Kardex) — debe ser 0 filas:';
;WITH ult AS (
    SELECT k.IdProducto, k.ExistenciaDespues, k.Fecha,
           ROW_NUMBER() OVER (PARTITION BY k.IdProducto ORDER BY k.Fecha DESC, k.Id DESC) AS rn
    FROM Kardex k
)
SELECT
    i.Id                                                              AS IdProducto,
    i.Nombre,
    CAST(ISNULL(i.Existencia, 0) AS DECIMAL(18,4))                    AS ExistenciaActual,
    CAST(ISNULL(u.ExistenciaDespues, 0) AS DECIMAL(18,4))             AS ExistenciaKardex,
    CAST(CASE WHEN @PisoCero = 1 AND u.ExistenciaDespues < 0
              THEN 0 ELSE u.ExistenciaDespues END AS DECIMAL(18,4))   AS ExistenciaObjetivo,
    CAST(ISNULL(i.Existencia, 0)
         - CASE WHEN @PisoCero = 1 AND u.ExistenciaDespues < 0
                THEN 0 ELSE u.ExistenciaDespues END AS DECIMAL(18,4)) AS Diferencia,
    u.Fecha                                                           AS UltimoMovimiento
FROM Inventario i
INNER JOIN ult u ON u.IdProducto = i.Id AND u.rn = 1
WHERE ABS(ISNULL(i.Existencia, 0)
          - CASE WHEN @PisoCero = 1 AND u.ExistenciaDespues < 0
                 THEN 0 ELSE u.ExistenciaDespues END) > 0.0001
ORDER BY ABS(ISNULL(i.Existencia, 0)
             - CASE WHEN @PisoCero = 1 AND u.ExistenciaDespues < 0
                    THEN 0 ELSE u.ExistenciaDespues END) DESC;

/* ---------------------------------------------------------------------------
   2) Bitácora del ajuste (si ya se aplicó)
   --------------------------------------------------------------------------- */
PRINT '>> AJUSTES APLICADOS (InventarioCuadreLog):';
IF OBJECT_ID('dbo.InventarioCuadreLog', 'U') IS NULL
BEGIN
    PRINT '   (todavía no se ha aplicado el script: no existe la tabla de bitácora)';
END
ELSE
BEGIN
    SELECT TOP 500
        Id, FechaEjecucion, IdProducto, Nombre,
        CAST(ExistenciaAntes  AS DECIMAL(18,4)) AS ExistenciaAntes,
        CAST(ExistenciaKardex AS DECIMAL(18,4)) AS ExistenciaKardex,
        CAST(ExistenciaNueva  AS DECIMAL(18,4)) AS ExistenciaNueva,
        UltimoMovimiento, Nota
    FROM dbo.InventarioCuadreLog
    ORDER BY Id DESC;
END

/* ---------------------------------------------------------------------------
   3) Última foto de diferencias que tomó el script
   --------------------------------------------------------------------------- */
PRINT '>> ÚLTIMA FOTO DE DIFERENCIAS (tmpCuadreInventario):';
IF OBJECT_ID('dbo.tmpCuadreInventario', 'U') IS NULL
BEGIN
    PRINT '   (no hay foto: el script no se ha ejecutado en esta sesión/base)';
END
ELSE
BEGIN
    SELECT
        IdProducto, Nombre,
        CAST(ExistenciaActual AS DECIMAL(18,4)) AS ExistenciaActual,
        CAST(ExistenciaKardex AS DECIMAL(18,4)) AS ExistenciaKardex,
        CAST(ExistenciaNueva  AS DECIMAL(18,4)) AS ExistenciaNueva,
        UltimoMovimiento
    FROM dbo.tmpCuadreInventario
    ORDER BY ABS(ExistenciaActual - ExistenciaKardex) DESC;
END

/* ---------------------------------------------------------------------------
   4) Ventas 19-21 dic contra la existencia actual (control)
   --------------------------------------------------------------------------- */
PRINT '>> VENTAS 19-21 DIC vs EXISTENCIA ACTUAL:';
;WITH VentasDias AS (
    SELECT
        vc.IdProducto,
        SUM(CASE WHEN UPPER(v.Estatus) = 'COBRADO'   THEN vc.Cantidad ELSE 0 END) AS PiezasVendidas,
        COUNT(*)                                                                   AS Lineas
    FROM VentasContado vc
    INNER JOIN Ventas v ON v.Folio = vc.FolioVenta
    WHERE vc.Fecha >= '2026-12-19' AND vc.Fecha < '2026-12-22'
    GROUP BY vc.IdProducto
),
ult AS (
    SELECT k.IdProducto, k.ExistenciaDespues,
           ROW_NUMBER() OVER (PARTITION BY k.IdProducto ORDER BY k.Fecha DESC, k.Id DESC) AS rn
    FROM Kardex k
)
SELECT
    vd.IdProducto,
    ISNULL(i.Nombre, vd.IdProducto)                          AS Producto,
    CAST(vd.PiezasVendidas AS DECIMAL(18,4))                 AS PiezasVendidas,
    vd.Lineas,
    CAST(ISNULL(i.Existencia, 0) AS DECIMAL(18,4))           AS ExistenciaActual,
    CAST(ISNULL(u.ExistenciaDespues, 0) AS DECIMAL(18,4))    AS UltimoKardex,
    CAST(ISNULL(i.Existencia, 0) - ISNULL(u.ExistenciaDespues, 0) AS DECIMAL(18,4)) AS Diferencia
FROM VentasDias vd
LEFT JOIN Inventario i  ON i.Id = vd.IdProducto
LEFT JOIN ult u         ON u.IdProducto = vd.IdProducto AND u.rn = 1
ORDER BY PiezasVendidas DESC;
