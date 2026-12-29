/* ============================================================================
   CUADRE DE INVENTARIO: Inventario.Existencia  vs  último movimiento de Kardex
   ----------------------------------------------------------------------------
   El Kardex es el libro de movimientos (ventas, compras, cancelaciones...).
   Su última fila por producto (ExistenciaDespues) es la existencia que debería
   tener Inventario. Este script detecta los productos en los que no coinciden
   y los ajusta.

   - No toca productos que ya cuadran.
   - Los que no tienen Kardex se reportan y NO se modifican.
   - Si el último Kardex es negativo se puede dejar en 0 (@PisoCero = 1).

   USO:   @Aplicar = 0  → vista previa (no modifica nada)
          @Aplicar = 1  → aplica
   Es idempotente: al repetirlo ya no encuentra diferencias.
   ============================================================================ */
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @Aplicar  BIT = 0;   -- 0 = vista previa | 1 = aplicar
DECLARE @PisoCero BIT = 1;   -- 1 = si el Kardex queda negativo, dejar 0

/* ---------------------------------------------------------------------------
   1. Tabla de trabajo con las diferencias
   --------------------------------------------------------------------------- */
IF OBJECT_ID('dbo.tmpCuadreInventario') IS NOT NULL DROP TABLE dbo.tmpCuadreInventario;

;WITH ult AS (
    SELECT
        k.IdProducto,
        k.ExistenciaDespues,
        k.Fecha,
        ROW_NUMBER() OVER (PARTITION BY k.IdProducto ORDER BY k.Fecha DESC, k.Id DESC) AS rn
    FROM Kardex k
)
SELECT
    i.Id                                                        AS IdProducto,
    i.Nombre,
    i.Existencia                                                AS ExistenciaActual,
    u.ExistenciaDespues                                         AS ExistenciaKardex,
    CASE WHEN @PisoCero = 1 AND u.ExistenciaDespues < 0
         THEN 0 ELSE u.ExistenciaDespues END                    AS ExistenciaNueva,
    u.Fecha                                                     AS UltimoMovimiento
INTO dbo.tmpCuadreInventario
FROM Inventario i
INNER JOIN ult u ON u.IdProducto = i.Id AND u.rn = 1
WHERE ABS(ISNULL(i.Existencia, 0) - CASE WHEN @PisoCero = 1 AND u.ExistenciaDespues < 0 THEN 0 ELSE u.ExistenciaDespues END) > 0.0001;

/* ---------------------------------------------------------------------------
   2. Vista previa
   --------------------------------------------------------------------------- */
PRINT '>> PRODUCTOS CON DIFERENCIA (Inventario vs último Kardex):';
SELECT IdProducto,
       Nombre,
       CAST(ExistenciaActual  AS DECIMAL(18,4)) AS ExistenciaActual,
       CAST(ExistenciaKardex  AS DECIMAL(18,4)) AS ExistenciaKardex,
       CAST(ExistenciaNueva   AS DECIMAL(18,4)) AS ExistenciaNueva,
       CAST(ExistenciaActual - ExistenciaKardex AS DECIMAL(18,4)) AS Diferencia,
       UltimoMovimiento
FROM dbo.tmpCuadreInventario
ORDER BY ABS(ExistenciaActual - ExistenciaKardex) DESC;

SELECT COUNT(*) AS ProductosAAjustar,
       ISNULL(SUM(CASE WHEN ExistenciaNueva < 0 THEN 1 ELSE 0 END), 0) AS QuedarianNegativos
FROM dbo.tmpCuadreInventario;

PRINT '>> PRODUCTOS SIN NINGÚN MOVIMIENTO DE KARDEX (no se tocan):';
SELECT i.Id, i.Nombre, i.Existencia
FROM Inventario i
WHERE NOT EXISTS (SELECT 1 FROM Kardex k WHERE k.IdProducto = i.Id)
ORDER BY i.Nombre;

/* ---------------------------------------------------------------------------
   3. Aplicar
   --------------------------------------------------------------------------- */
IF @Aplicar = 0
BEGIN
    PRINT '>> MODO VISTA PREVIA: no se modificó nada. Cambia @Aplicar = 1 para aplicar.';
END
ELSE IF NOT EXISTS (SELECT 1 FROM dbo.tmpCuadreInventario)
BEGIN
    PRINT '>> No hay diferencias de inventario. Nada que hacer.';
END
ELSE
BEGIN
    BEGIN TRY
        BEGIN TRANSACTION;

        IF OBJECT_ID('dbo.InventarioCuadreLog', 'U') IS NULL
        BEGIN
            CREATE TABLE dbo.InventarioCuadreLog
            (
                Id                int IDENTITY(1,1) PRIMARY KEY,
                IdProducto        nvarchar(255) NOT NULL,
                Nombre            nvarchar(255) NULL,
                ExistenciaAntes   float NULL,
                ExistenciaKardex  float NULL,
                ExistenciaNueva   float NULL,
                UltimoMovimiento  datetime NULL,
                FechaEjecucion    datetime NOT NULL CONSTRAINT DF_InventarioCuadreLog_Fecha DEFAULT GETDATE(),
                Nota              nvarchar(300) NULL
            );
        END

        INSERT INTO dbo.InventarioCuadreLog
            (IdProducto, Nombre, ExistenciaAntes, ExistenciaKardex, ExistenciaNueva, UltimoMovimiento, Nota)
        SELECT IdProducto, Nombre, ExistenciaActual, ExistenciaKardex, ExistenciaNueva, UltimoMovimiento,
               'Ajuste: Inventario.Existencia = último Kardex.ExistenciaDespues'
        FROM dbo.tmpCuadreInventario;

        UPDATE i
           SET i.Existencia = t.ExistenciaNueva
        FROM Inventario i
        INNER JOIN dbo.tmpCuadreInventario t ON t.IdProducto = i.Id;

        PRINT '>> Productos ajustados: ' + CONVERT(VARCHAR(10), @@ROWCOUNT);

        /* --- Verificación antes de confirmar: si queda algún descuadre, revierte --- */
        IF EXISTS (
            SELECT 1
            FROM (
                SELECT k.IdProducto, k.ExistenciaDespues,
                       ROW_NUMBER() OVER (PARTITION BY k.IdProducto ORDER BY k.Fecha DESC, k.Id DESC) AS rn
                FROM Kardex k
            ) u
            INNER JOIN Inventario i ON i.Id = u.IdProducto
            WHERE u.rn = 1
              AND ABS(ISNULL(i.Existencia,0) - CASE WHEN @PisoCero = 1 AND u.ExistenciaDespues < 0 THEN 0 ELSE u.ExistenciaDespues END) > 0.0001
        )
        BEGIN
            ROLLBACK TRANSACTION;
            PRINT '>> ERROR: después del ajuste siguen existiendo diferencias. Se revirtió todo.';
        END
        ELSE
        BEGIN
            COMMIT TRANSACTION;
            PRINT '>> AJUSTE APLICADO Y CONFIRMADO.';
        END
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        PRINT '>> ERROR: ' + ERROR_MESSAGE() + ' — se revirtió todo.';
        THROW;
    END CATCH
END

/* ---------------------------------------------------------------------------
   4. Verificación final
   --------------------------------------------------------------------------- */
PRINT '>> DIFERENCIAS RESTANTES:';
;WITH ult AS (
    SELECT k.IdProducto, k.ExistenciaDespues,
           ROW_NUMBER() OVER (PARTITION BY k.IdProducto ORDER BY k.Fecha DESC, k.Id DESC) AS rn
    FROM Kardex k
)
SELECT COUNT(*) AS ProductosConDiferencia
FROM ult u
INNER JOIN Inventario i ON i.Id = u.IdProducto
WHERE u.rn = 1
  AND ABS(ISNULL(i.Existencia,0) - CASE WHEN @PisoCero = 1 AND u.ExistenciaDespues < 0 THEN 0 ELSE u.ExistenciaDespues END) > 0.0001;

PRINT '>> INVENTARIO CON EXISTENCIA NEGATIVA:';
SELECT Id, Nombre, Existencia
FROM Inventario
WHERE ISNULL(Existencia, 0) < 0
ORDER BY Existencia;

/* ---------------------------------------------------------------------------
   5. DESHACER (descomenta y ejecuta si hiciera falta)
   ---------------------------------------------------------------------------
   UPDATE i
      SET i.Existencia = l.ExistenciaAntes
   FROM Inventario i
   INNER JOIN dbo.InventarioCuadreLog l ON l.IdProducto = i.Id
   WHERE l.FechaEjecucion = (SELECT MAX(FechaEjecucion) FROM dbo.InventarioCuadreLog);
   -- DELETE FROM dbo.InventarioCuadreLog;  -- opcional: borrar la auditoría
   --------------------------------------------------------------------------- */

/* Limpieza opcional de la tabla de trabajo:
   IF OBJECT_ID('dbo.tmpCuadreInventario') IS NOT NULL DROP TABLE dbo.tmpCuadreInventario;
*/
