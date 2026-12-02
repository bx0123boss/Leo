/* ============================================================================
   AJUSTE DE FALTANTES: Ventas  vs  Corte   (turno abierto)
   ----------------------------------------------------------------------------
   Problema: el POS web restaba el cambio dos veces al registrar el pago
             (PagosDetalle ya venía neto), así que en Corte / VentasPagos quedó
             un importe menor al total de la venta. Si el cambio superaba el
             total, la línea desaparecía por completo.

   Qué hace este script:
     1. Detecta los folios COBRADO del turno actual cuyo detalle de pagos en
        Corte no suma el total de la venta.
     2. Inserta la línea faltante en Corte (mismo formato que el original:
        'Venta a contado folio XXX', con el método de pago que ya usó el folio).
     3. Inserta la línea equivalente en VentasPagos para que ambos detalles
        coincidan.
     4. Deja rastro en CorteAjusteLog (auditoría + deshacer).
     5. Verifica que el corte quede cuadrado.

   Es idempotente: si lo vuelves a correr no inserta nada (el faltante ya es 0).

   USO:
     - Primera corrida: deja @Aplicar = 0  → solo muestra la vista previa.
     - Si la vista previa es correcta: cambia a @Aplicar = 1 y ejecuta.
   ============================================================================ */

SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @Aplicar BIT = 0;   -- 0 = vista previa | 1 = aplicar cambios

/* ---------------------------------------------------------------------------
   0. Turno actual = desde la última APERTURA DE CAJA
   --------------------------------------------------------------------------- */
DECLARE @FA DATETIME = (SELECT MIN(FechaHora) FROM Corte WHERE Concepto = 'APERTURA DE CAJA');

IF @FA IS NULL
BEGIN
    PRINT '>> No hay APERTURA DE CAJA en la tabla Corte. No hay turno que ajustar.';
    RETURN;
END

PRINT '>> Turno analizado desde: ' + CONVERT(VARCHAR(19), @FA, 120);

/* ---------------------------------------------------------------------------
   1. Detectar faltantes
   --------------------------------------------------------------------------- */
IF OBJECT_ID('tempdb..#Faltantes') IS NOT NULL DROP TABLE #Faltantes;

CREATE TABLE #Faltantes
(
    Folio       nvarchar(50)  NOT NULL,
    Fecha       datetime      NOT NULL,
    MontoVenta  decimal(18,2) NOT NULL,
    PagoEnCorte decimal(18,2) NOT NULL,
    Faltante    decimal(18,2) NOT NULL,
    Metodo      nvarchar(100) NULL,
    Aplicable   bit           NOT NULL,
    Motivo      nvarchar(200) NOT NULL
);

INSERT INTO #Faltantes (Folio, Fecha, MontoVenta, PagoEnCorte, Faltante, Metodo, Aplicable, Motivo)
SELECT
    v.Folio,
    v.Fecha,
    v.MontoVenta,
    ISNULL(c.SumaCorte, 0),
    v.MontoVenta - ISNULL(c.SumaCorte, 0),
    m.Metodo,
    CASE WHEN v.MontoVenta - ISNULL(c.SumaCorte, 0) > 0
              AND (v.MontoVenta - ISNULL(c.SumaCorte, 0)) = ROUND(v.MontoVenta - ISNULL(c.SumaCorte, 0), 0)
              AND m.Metodo IS NOT NULL
              AND m.Metodo <> 'MIXTO'
         THEN 1 ELSE 0 END,
    CASE WHEN (v.MontoVenta - ISNULL(c.SumaCorte, 0)) <= 0
              THEN 'Sin faltante (Corte >= venta): no se toca'
         WHEN (v.MontoVenta - ISNULL(c.SumaCorte, 0)) <> ROUND(v.MontoVenta - ISNULL(c.SumaCorte, 0), 0)
              THEN 'Faltante con centavos: Corte.Monto es INT, revisar a mano'
         WHEN m.Metodo IS NULL OR m.Metodo = 'MIXTO'
              THEN 'Pago mixto: hay que definir el desglose a mano'
         ELSE 'Se ajusta' END
FROM (
        SELECT  v.Folio,
                v.Fecha,
                v.Pago,
                TRY_CAST(REPLACE(ISNULL(v.Monto, '0'), '$', '') AS DECIMAL(18,2)) AS MontoVenta
        FROM Ventas v
        WHERE v.Fecha >= @FA
          AND UPPER(v.Estatus) = 'COBRADO'
     ) v
OUTER APPLY (
        SELECT SUM(c.Monto) AS SumaCorte
        FROM Corte c
        WHERE c.Concepto = 'Venta a contado folio ' + v.Folio
     ) c
OUTER APPLY (
        -- método de pago con el que ya se registró ese folio (para no inventarlo)
        SELECT ISNULL(
                 (SELECT TOP 1 p.MetodoPago FROM VentasPagos p WHERE p.FolioVenta = v.Folio ORDER BY p.Id),
                 CASE WHEN v.Pago = 'MIXTO' THEN NULL ELSE v.Pago END
               ) AS Metodo
     ) m
WHERE v.MontoVenta - ISNULL(c.SumaCorte, 0) <> 0;

/* ---------------------------------------------------------------------------
   2. Vista previa
   --------------------------------------------------------------------------- */
PRINT '>> FOLIOS CON DIFERENCIA ENTRE VENTA Y CORTE:';
SELECT Folio, Fecha, MontoVenta, PagoEnCorte, Faltante, Metodo, Aplicable, Motivo
FROM #Faltantes
ORDER BY Fecha;

SELECT COUNT(*)                                  AS FoliosAjustables,
       ISNULL(SUM(Faltante), 0)                  AS MontoAAgregarAlCorte,
       (SELECT COUNT(*) FROM #Faltantes WHERE Aplicable = 0) AS FoliosQueRequierenRevision
FROM #Faltantes
WHERE Aplicable = 1;

/* ---------------------------------------------------------------------------
   3. Aplicar
   --------------------------------------------------------------------------- */
IF @Aplicar = 0
BEGIN
    PRINT '>> MODO VISTA PREVIA: no se modificó nada. Cambia @Aplicar = 1 para aplicar.';
END
ELSE IF NOT EXISTS (SELECT 1 FROM #Faltantes WHERE Aplicable = 1)
BEGIN
    PRINT '>> No hay faltantes que ajustar en este turno. Nada que hacer.';
END
ELSE
BEGIN
    BEGIN TRY
        BEGIN TRANSACTION;

        IF OBJECT_ID('CorteAjusteLog', 'U') IS NULL
        BEGIN
            CREATE TABLE CorteAjusteLog
            (
                Id                    int IDENTITY(1,1) PRIMARY KEY,
                Folio                 nvarchar(50)  NOT NULL,
                MontoVenta            decimal(18,2) NOT NULL,
                Faltante              decimal(18,2) NOT NULL,
                Metodo                nvarchar(100) NOT NULL,
                IdCorteGenerado       int NULL,
                IdVentasPagosGenerado int NULL,
                FechaEjecucion        datetime NOT NULL CONSTRAINT DF_CorteAjusteLog_Fecha DEFAULT GETDATE(),
                Nota                  nvarchar(300) NULL
            );
        END

        DECLARE @nuevosCorte TABLE (Id int, Concepto nvarchar(300));

        INSERT INTO Corte (Concepto, Monto, FechaHora, Pago)
        OUTPUT INSERTED.Id, INSERTED.Concepto INTO @nuevosCorte
        SELECT 'Venta a contado folio ' + f.Folio,
               CONVERT(int, ROUND(f.Faltante, 0)),
               f.Fecha,
               f.Metodo
        FROM #Faltantes f
        WHERE f.Aplicable = 1;

        DECLARE @nuevosPago TABLE (Id int, FolioVenta nvarchar(100));

        INSERT INTO VentasPagos (FolioVenta, MetodoPago, Monto)
        OUTPUT INSERTED.Id, INSERTED.FolioVenta INTO @nuevosPago
        SELECT f.Folio,
               f.Metodo,
               CONVERT(nvarchar(50), CONVERT(int, ROUND(f.Faltante, 0)))
        FROM #Faltantes f
        WHERE f.Aplicable = 1;

        INSERT INTO CorteAjusteLog (Folio, MontoVenta, Faltante, Metodo, IdCorteGenerado, IdVentasPagosGenerado, Nota)
        SELECT f.Folio,
               f.MontoVenta,
               f.Faltante,
               f.Metodo,
               (SELECT nc.Id FROM @nuevosCorte nc WHERE nc.Concepto = 'Venta a contado folio ' + f.Folio),
               (SELECT np.Id FROM @nuevosPago np WHERE np.FolioVenta = f.Folio),
               'Ajuste: cambio restado dos veces en VentaService.ProcesarVentaContado (corregido en código)'
        FROM #Faltantes f
        WHERE f.Aplicable = 1;

        DECLARE @nCorte int = (SELECT COUNT(*) FROM @nuevosCorte);
        DECLARE @nPagos int = (SELECT COUNT(*) FROM @nuevosPago);
        PRINT '>> Líneas insertadas en Corte: '       + CONVERT(VARCHAR(10), @nCorte);
        PRINT '>> Líneas insertadas en VentasPagos: ' + CONVERT(VARCHAR(10), @nPagos);

        /* --- Verificación ANTES de confirmar: si no cuadra, se revierte --- */
        IF EXISTS (
            SELECT 1
            FROM Ventas v
            OUTER APPLY (SELECT SUM(c.Monto) AS SumaCorte
                         FROM Corte c
                         WHERE c.Concepto = 'Venta a contado folio ' + v.Folio) c
            WHERE v.Fecha >= @FA
              AND UPPER(v.Estatus) = 'COBRADO'
              AND TRY_CAST(REPLACE(ISNULL(v.Monto, '0'), '$', '') AS DECIMAL(18,2)) <> ISNULL(c.SumaCorte, 0)
        )
        BEGIN
            ROLLBACK TRANSACTION;
            PRINT '>> ERROR: después del ajuste siguen existiendo folios descuadrados. Se revirtió todo.';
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
PRINT '>> DESCUADRES RESTANTES EN EL TURNO:';
SELECT COUNT(*) AS FoliosDescuadrados,
       ISNULL(SUM(v.MontoVenta - ISNULL(c.SumaCorte, 0)), 0) AS DiferenciaTotal
FROM (
        SELECT v.Folio,
               TRY_CAST(REPLACE(ISNULL(v.Monto, '0'), '$', '') AS DECIMAL(18,2)) AS MontoVenta
        FROM Ventas v
        WHERE v.Fecha >= @FA AND UPPER(v.Estatus) = 'COBRADO'
     ) v
OUTER APPLY (SELECT SUM(c.Monto) AS SumaCorte
             FROM Corte c
             WHERE c.Concepto = 'Venta a contado folio ' + v.Folio) c
WHERE v.MontoVenta <> ISNULL(c.SumaCorte, 0);

PRINT '>> TOTALES DEL CORTE (deben coincidir con las ventas del turno):';
SELECT
    (SELECT ISNULL(SUM(Monto), 0) FROM Corte WHERE Concepto LIKE 'Venta a contado folio%')            AS VentasEnCorte,
    (SELECT ISNULL(SUM(TR_Precio), 0) FROM (SELECT TRY_CAST(REPLACE(ISNULL(Monto,'0'),'$','') AS DECIMAL(18,2)) AS TR_Precio
                                            FROM Ventas WHERE Fecha >= @FA AND UPPER(Estatus)='COBRADO') x) AS VentasRegistradas,
    (SELECT ISNULL(SUM(Monto), 0) FROM Corte
      WHERE Concepto = 'APERTURA DE CAJA')                                                            AS Apertura,
    (SELECT ISNULL(SUM(Monto), 0) FROM Corte
      WHERE Concepto LIKE 'Entrada en caja por concepto%')                                            AS Entradas,
    (SELECT ISNULL(SUM(Monto), 0) FROM Corte
      WHERE Concepto LIKE 'Salida en caja por concepto%')                                             AS Salidas,
    (SELECT ISNULL(SUM(Monto), 0) FROM Corte
      WHERE Concepto <> 'APERTURA DE CAJA'
        AND Concepto NOT LIKE 'Entrada en caja por concepto%'
        AND Concepto NOT LIKE 'Salida en caja por concepto%'
        AND UPPER(ISNULL(Pago,'')) LIKE '%EFECTIVO%')                                                 AS VentasEfectivo,
    (SELECT ISNULL(SUM(Monto), 0) FROM Corte
      WHERE Concepto = 'APERTURA DE CAJA')
  + (SELECT ISNULL(SUM(Monto), 0) FROM Corte
      WHERE Concepto LIKE 'Entrada en caja por concepto%')
  + (SELECT ISNULL(SUM(Monto), 0) FROM Corte
      WHERE Concepto <> 'APERTURA DE CAJA'
        AND Concepto NOT LIKE 'Entrada en caja por concepto%'
        AND Concepto NOT LIKE 'Salida en caja por concepto%'
        AND UPPER(ISNULL(Pago,'')) LIKE '%EFECTIVO%')
  + (SELECT ISNULL(SUM(Monto), 0) FROM Corte
      WHERE Concepto LIKE 'Salida en caja por concepto%')                                             AS EfectivoEnCaja;

/* ---------------------------------------------------------------------------
   5. DESHACER (solo si hiciera falta; descomenta y ejecuta)
   ---------------------------------------------------------------------------
   DELETE c FROM Corte c       INNER JOIN CorteAjusteLog l ON l.IdCorteGenerado       = c.Id;
   DELETE p FROM VentasPagos p INNER JOIN CorteAjusteLog l ON l.IdVentasPagosGenerado = p.Id;
   -- DELETE FROM CorteAjusteLog;   -- opcional: borra la auditoría
   --------------------------------------------------------------------------- */

/* ---------------------------------------------------------------------------
   6. Auditoría de lo aplicado
   --------------------------------------------------------------------------- */
IF OBJECT_ID('CorteAjusteLog', 'U') IS NOT NULL
BEGIN
    PRINT '>> HISTORIAL DE AJUSTES:';
    SELECT Id, Folio, MontoVenta, Faltante, Metodo, IdCorteGenerado, IdVentasPagosGenerado, FechaEjecucion
    FROM CorteAjusteLog
    ORDER BY Id;
END
