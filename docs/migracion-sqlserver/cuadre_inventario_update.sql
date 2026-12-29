/* ============================================================================
   CUADRE DE INVENTARIO — UPDATE
   ----------------------------------------------------------------------------
   Ajusta Inventario.Existencia a la existencia del último movimiento de Kardex
   de cada producto, solo donde hay diferencia.

   Criterio (@PisoCero = 1): si el último Kardex queda negativo, se deja en 0.

   Deja un respaldo de la tabla antes de tocar nada.
   ============================================================================ */
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @PisoCero BIT = 1;

/* ---------------------------------------------------------------------------
   1. Vista previa: lo que se va a ajustar
   --------------------------------------------------------------------------- */
;WITH ult AS (
    SELECT k.IdProducto, k.ExistenciaDespues, k.Fecha,
           ROW_NUMBER() OVER (PARTITION BY k.IdProducto ORDER BY k.Fecha DESC, k.Id DESC) AS rn
    FROM Kardex k
)
SELECT i.Id AS IdProducto, i.Nombre,
       CAST(ISNULL(i.Existencia,0) AS DECIMAL(18,4)) AS ExistenciaActual,
       CAST(ISNULL(u.ExistenciaDespues,0) AS DECIMAL(18,4)) AS ExistenciaKardex,
       CAST(ISNULL(i.Existencia,0)
            - CASE WHEN @PisoCero = 1 AND u.ExistenciaDespues < 0
                   THEN 0 ELSE u.ExistenciaDespues END AS DECIMAL(18,4)) AS Diferencia,
       u.Fecha AS UltimoMovimiento
FROM Inventario i
INNER JOIN ult u ON u.IdProducto = i.Id AND u.rn = 1
WHERE ABS(ISNULL(i.Existencia,0)
          - CASE WHEN @PisoCero = 1 AND u.ExistenciaDespues < 0
                 THEN 0 ELSE u.ExistenciaDespues END) > 0.0001
ORDER BY ABS(ISNULL(i.Existencia,0)
             - CASE WHEN @PisoCero = 1 AND u.ExistenciaDespues < 0
                    THEN 0 ELSE u.ExistenciaDespues END) DESC;

/* ---------------------------------------------------------------------------
   2. Respaldo de Inventario (una sola vez)
   --------------------------------------------------------------------------- */
IF OBJECT_ID('dbo.Inventario_PRE_CUADRE', 'U') IS NULL
BEGIN
    SELECT * INTO dbo.Inventario_PRE_CUADRE FROM Inventario;
    PRINT '>> Respaldo creado: dbo.Inventario_PRE_CUADRE';
END

/* ---------------------------------------------------------------------------
   3. UPDATE: inventario = último Kardex
   --------------------------------------------------------------------------- */
BEGIN TRANSACTION;

;WITH ult AS (
    SELECT k.IdProducto, k.ExistenciaDespues,
           ROW_NUMBER() OVER (PARTITION BY k.IdProducto ORDER BY k.Fecha DESC, k.Id DESC) AS rn
    FROM Kardex k
)
UPDATE i
   SET i.Existencia = CASE WHEN @PisoCero = 1 AND u.ExistenciaDespues < 0
                           THEN 0 ELSE u.ExistenciaDespues END
FROM Inventario i
INNER JOIN ult u ON u.IdProducto = i.Id AND u.rn = 1
WHERE ABS(ISNULL(i.Existencia,0)
          - CASE WHEN @PisoCero = 1 AND u.ExistenciaDespues < 0
                 THEN 0 ELSE u.ExistenciaDespues END) > 0.0001;

PRINT '>> Productos ajustados: ' + CONVERT(VARCHAR(10), @@ROWCOUNT);

/* ---------------------------------------------------------------------------
   4. Verificación antes de confirmar
   --------------------------------------------------------------------------- */
IF EXISTS (
    SELECT 1
    FROM (
        SELECT k.IdProducto, k.ExistenciaDespues,
               ROW_NUMBER() OVER (PARTITION BY k.IdProducto ORDER BY k.Fecha DESC, k.Id DESC) AS rn
        FROM Kardex k
    ) u
    INNER JOIN Inventario i ON i.Id = u.IdProducto
    WHERE u.rn = 1
      AND ABS(ISNULL(i.Existencia,0)
              - CASE WHEN @PisoCero = 1 AND u.ExistenciaDespues < 0
                     THEN 0 ELSE u.ExistenciaDespues END) > 0.0001
)
BEGIN
    ROLLBACK TRANSACTION;
    PRINT '>> ERROR: quedaron diferencias. Se revirtió todo.';
END
ELSE
BEGIN
    COMMIT TRANSACTION;
    PRINT '>> AJUSTE APLICADO.';
END

/* ---------------------------------------------------------------------------
   5. Diferencias restantes (debe ser 0) y negativos
   --------------------------------------------------------------------------- */
;WITH ult AS (
    SELECT k.IdProducto, k.ExistenciaDespues, k.Fecha,
           ROW_NUMBER() OVER (PARTITION BY k.IdProducto ORDER BY k.Fecha DESC, k.Id DESC) AS rn
    FROM Kardex k
)
SELECT COUNT(*) AS DiferenciasRestantes
FROM Inventario i
INNER JOIN ult u ON u.IdProducto = i.Id AND u.rn = 1
WHERE ABS(ISNULL(i.Existencia,0)
          - CASE WHEN @PisoCero = 1 AND u.ExistenciaDespues < 0
                 THEN 0 ELSE u.ExistenciaDespues END) > 0.0001;

SELECT Id, Nombre, Existencia
FROM Inventario
WHERE ISNULL(Existencia, 0) < 0
ORDER BY Existencia;

/* ---------------------------------------------------------------------------
   6. DESHACER (si hiciera falta)
   ---------------------------------------------------------------------------
   UPDATE i
      SET i.Existencia = r.Existencia
   FROM Inventario i
   INNER JOIN dbo.Inventario_PRE_CUADRE r ON r.Id = i.Id;
   --------------------------------------------------------------------------- */
