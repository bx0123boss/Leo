/* ============================================================================
   AJUSTE DE CORTES HISTÓRICOS: Ventas  vs  Cortes (archivo)
   ----------------------------------------------------------------------------
   Problema: el POS web restaba el cambio dos veces al registrar el pago, así
   que en el archivo `Cortes` quedaron líneas por menos del total de la venta,
   y en algunos folios no quedó ninguna línea. Resultado: al abrir el detalle de
   un corte viejo, "= Ventas Totales" no coincide con el total de categorías.

   Qué hace:
     1. Caso A: folios que SÍ están archivados pero con menos importe del vendido
                → agrega la diferencia al mismo corte.
     2. Caso B: folios cobrados que NO están en ningún corte
                → los asigna al corte en cuyo turno se vendieron (primera fecha
                  de cierre >= fecha de la venta).
     3. Inserta la misma diferencia en `VentasPagos`.
     4. Recalcula `histocortes` (Monto, Mas, Menos, Tarjeta) desde `Cortes`.
     5. Audita todo y verifica; si algo no cuadra, revierte.

   No toca el turno abierto: los folios de hoy no tienen corte cerrado, así que
   quedan fuera (CorteAsignado = NULL).

   USO:   @Aplicar = 0  → vista previa (no modifica nada)
          @Aplicar = 1  → aplica
   Es idempotente: al repetirlo, los faltantes ya son 0.

   NOTA: usa la tabla de trabajo dbo.tmpAjusteCortes (no una #temporal), para
   poder convivir con el script juste_corte_faltantes.sql en la misma sesión.
   Requiere el esquema de docs/migracion-sqlserver/esquema_tablas.sql:
     Cortes(Concepto, Monto nvarchar, FechaHora, idCorte nvarchar, Tipo)
     histocortes(Id, Monto, Fecha, Mas, Menos, Tarjeta, Utilidad, Inversion)
     VentasPagos(FolioVenta, MetodoPago, Monto nvarchar)
   ============================================================================ */

SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @Aplicar BIT = 0;   -- 0 = vista previa | 1 = aplicar

/* ---------------------------------------------------------------------------
   0. Validación del esquema (según docs/migracion-sqlserver/esquema_tablas.sql)
   --------------------------------------------------------------------------- */
IF OBJECT_ID('dbo.Cortes') IS NULL OR OBJECT_ID('dbo.Ventas') IS NULL
   OR OBJECT_ID('dbo.histocortes') IS NULL OR OBJECT_ID('dbo.VentasPagos') IS NULL
BEGIN
    PRINT '>> Faltan tablas base (Cortes, Ventas, histocortes, VentasPagos). Revisa la conexión/base de datos.';
    RETURN;
END

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Cortes') AND name = 'idCorte')
   OR NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Cortes') AND name = 'Tipo')
   OR NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Cortes') AND name = 'Concepto')
BEGIN
    PRINT '>> La tabla Cortes no tiene las columnas esperadas (Concepto, idCorte, Tipo). Revisa el esquema.';
    RETURN;
END

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.histocortes') AND name = 'Mas')
   OR NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.histocortes') AND name = 'Tarjeta')
BEGIN
    PRINT '>> La tabla histocortes no tiene las columnas esperadas (Monto, Mas, Menos, Tarjeta). Revisa el esquema.';
    RETURN;
END

/* ---------------------------------------------------------------------------
   1. Detectar faltantes
   --------------------------------------------------------------------------- */
IF OBJECT_ID('dbo.tmpAjusteCortes') IS NOT NULL DROP TABLE dbo.tmpAjusteCortes;

CREATE TABLE dbo.tmpAjusteCortes
(
    Folio       nvarchar(50)  NOT NULL,
    IdCorte     int           NOT NULL,
    Caso        nvarchar(40)  NOT NULL,
    Fecha       datetime      NULL,
    MontoVenta  decimal(18,2) NOT NULL,
    Archivado   decimal(18,2) NOT NULL,
    Faltante    decimal(18,2) NOT NULL,
    Metodo      nvarchar(100) NULL,
    Aplicable   bit           NOT NULL,
    Motivo      nvarchar(200) NOT NULL
);

;WITH lineas AS (
    SELECT
        idCorte,
        LTRIM(RTRIM(SUBSTRING(Concepto, 23, 100))) AS Folio,
        SUM(TRY_CAST(REPLACE(Monto, '$', '') AS DECIMAL(18,2))) AS Archivado,
        MIN(NULLIF(LTRIM(RTRIM(Tipo)), '')) AS Tipo
    FROM Cortes
    WHERE Concepto LIKE 'Venta a contado folio %'
    GROUP BY idCorte, LTRIM(RTRIM(SUBSTRING(Concepto, 23, 100)))
),
archivados AS (
    SELECT
        l.idCorte,
        l.Folio,
        l.Archivado,
        l.Tipo,
        TRY_CAST(REPLACE(v.Monto, '$', '') AS DECIMAL(18,2)) AS MontoVenta,
        v.Fecha,
        v.Pago,
        v.Estatus,
        'A) ARCHIVADO PARCIAL' AS Caso
    FROM lineas l
    INNER JOIN Ventas v ON v.Folio = l.Folio
),
sinArchivo AS (
    SELECT
        (SELECT TOP 1 x.Id FROM histocortes x WHERE x.Fecha >= v.Fecha ORDER BY x.Fecha) AS idCorte,
        v.Folio,
        0 AS Archivado,
        NULL AS Tipo,
        TRY_CAST(REPLACE(v.Monto, '$', '') AS DECIMAL(18,2)) AS MontoVenta,
        v.Fecha,
        v.Pago,
        v.Estatus,
        'B) SIN LINEA EN EL CORTE' AS Caso
    FROM Ventas v
    WHERE UPPER(v.Estatus) = 'COBRADO'
      AND NOT EXISTS (SELECT 1 FROM Cortes c WHERE c.Concepto = 'Venta a contado folio ' + v.Folio)
)
INSERT INTO dbo.tmpAjusteCortes (Folio, IdCorte, Caso, Fecha, MontoVenta, Archivado, Faltante, Metodo, Aplicable, Motivo)
SELECT
    x.Folio,
    x.idCorte,
    x.Caso,
    x.Fecha,
    x.MontoVenta,
    x.Archivado,
    x.MontoVenta - x.Archivado,
    m.Metodo,
    CASE WHEN x.MontoVenta - x.Archivado > 0
              AND (x.MontoVenta - x.Archivado) = ROUND(x.MontoVenta - x.Archivado, 0)
              AND m.Metodo IS NOT NULL
              AND m.Metodo <> 'MIXTO'
              AND x.Estatus <> 'CANCELADO'
         THEN 1 ELSE 0 END,
    CASE WHEN x.Estatus = 'CANCELADO'
              THEN 'Venta cancelada después: revisar a mano'
         WHEN (x.MontoVenta - x.Archivado) <= 0
              THEN 'Sin faltante'
         WHEN (x.MontoVenta - x.Archivado) <> ROUND(x.MontoVenta - x.Archivado, 0)
              THEN 'Faltante con centavos (Cortes.Monto es texto): revisar'
         WHEN m.Metodo IS NULL OR m.Metodo = 'MIXTO'
              THEN 'Pago mixto: hay que definir el desglose'
         ELSE 'Se ajusta' END
FROM (
        SELECT * FROM archivados
        UNION ALL
        SELECT * FROM sinArchivo WHERE idCorte IS NOT NULL
     ) x
OUTER APPLY (
        SELECT ISNULL(NULLIF(LTRIM(RTRIM(x.Tipo)), ''),
                      CASE WHEN x.Pago = 'MIXTO' THEN NULL ELSE NULLIF(LTRIM(RTRIM(x.Pago)), '') END) AS Metodo
     ) m
WHERE x.MontoVenta - x.Archivado <> 0;

/* ---------------------------------------------------------------------------
   2. Vista previa
   --------------------------------------------------------------------------- */
PRINT '>> FALTANTES POR CORTE:';
SELECT IdCorte,
       SUM(CASE WHEN Caso LIKE 'A%' THEN 1 ELSE 0 END) AS FoliosParciales,
       SUM(CASE WHEN Caso LIKE 'B%' THEN 1 ELSE 0 END) AS FoliosSinLinea,
       SUM(Faltante) AS MontoAAgregar
FROM dbo.tmpAjusteCortes
WHERE Aplicable = 1
GROUP BY IdCorte
ORDER BY IdCorte;

SELECT COUNT(*) AS FoliosAjustables,
       ISNULL(SUM(Faltante), 0) AS TotalAAgregar,
       (SELECT COUNT(*) FROM dbo.tmpAjusteCortes WHERE Aplicable = 0) AS RequierenRevision
FROM dbo.tmpAjusteCortes
WHERE Aplicable = 1;

PRINT '>> FOLIOS QUE NO SE TOCAN:';
SELECT Caso, Motivo, COUNT(*) AS Folios, ISNULL(SUM(Faltante), 0) AS Monto
FROM dbo.tmpAjusteCortes
WHERE Aplicable = 0
GROUP BY Caso, Motivo;

/* ---------------------------------------------------------------------------
   3. Aplicar
   --------------------------------------------------------------------------- */
IF @Aplicar = 0
BEGIN
    PRINT '>> MODO VISTA PREVIA: no se modificó nada. Cambia @Aplicar = 1 para aplicar.';
END
ELSE IF NOT EXISTS (SELECT 1 FROM dbo.tmpAjusteCortes WHERE Aplicable = 1)
BEGIN
    PRINT '>> No hay faltantes que ajustar. Nada que hacer.';
END
ELSE
BEGIN
    BEGIN TRY
        BEGIN TRANSACTION;

        IF OBJECT_ID('CortesAjusteLog', 'U') IS NULL
        BEGIN
            CREATE TABLE CortesAjusteLog
            (
                Id                    int IDENTITY(1,1) PRIMARY KEY,
                IdCorte               int NOT NULL,
                Folio                 nvarchar(50) NOT NULL,
                Caso                  nvarchar(40) NOT NULL,
                Faltante              decimal(18,2) NOT NULL,
                IdCorteGenerado       int NULL,
                IdVentasPagosGenerado int NULL,
                FechaEjecucion        datetime NOT NULL CONSTRAINT DF_CortesAjusteLog_Fecha DEFAULT GETDATE(),
                Nota                  nvarchar(300) NULL
            );
        END

        IF OBJECT_ID('histocortesAjusteLog', 'U') IS NULL
        BEGIN
            CREATE TABLE histocortesAjusteLog
            (
                Id          int IDENTITY(1,1) PRIMARY KEY,
                IdCorte     int NOT NULL,
                MontoAntes  nvarchar(100) NULL,
                MasAntes    nvarchar(100) NULL,
                MenosAntes  nvarchar(100) NULL,
                TarjetaAntes nvarchar(100) NULL,
                MontoDespues nvarchar(100) NULL,
                FechaEjecucion datetime NOT NULL CONSTRAINT DF_histoAjusteLog_Fecha DEFAULT GETDATE()
            );
        END

        DECLARE @nuevas TABLE (Id int, Concepto nvarchar(300), IdCorte nvarchar(50));

        INSERT INTO Cortes (Concepto, Monto, FechaHora, idCorte, Tipo)
        OUTPUT INSERTED.Id, INSERTED.Concepto, INSERTED.idCorte INTO @nuevas
        SELECT 'Venta a contado folio ' + f.Folio,
               CONVERT(nvarchar(50), CONVERT(int, ROUND(f.Faltante, 0))),
               f.Fecha,
               CONVERT(nvarchar(50), f.IdCorte),
               f.Metodo
        FROM dbo.tmpAjusteCortes f
        WHERE f.Aplicable = 1;

        DECLARE @nuevosPago TABLE (Id int, FolioVenta nvarchar(100));

        INSERT INTO VentasPagos (FolioVenta, MetodoPago, Monto)
        OUTPUT INSERTED.Id, INSERTED.FolioVenta INTO @nuevosPago
        SELECT f.Folio,
               f.Metodo,
               CONVERT(nvarchar(50), CONVERT(int, ROUND(f.Faltante, 0)))
        FROM dbo.tmpAjusteCortes f
        WHERE f.Aplicable = 1;

        INSERT INTO CortesAjusteLog (IdCorte, Folio, Caso, Faltante, IdCorteGenerado, IdVentasPagosGenerado, Nota)
        SELECT f.IdCorte,
               f.Folio,
               f.Caso,
               f.Faltante,
               (SELECT n.Id FROM @nuevas n
                WHERE n.Concepto = 'Venta a contado folio ' + f.Folio
                  AND n.IdCorte = CONVERT(nvarchar(50), f.IdCorte)),
               (SELECT TOP 1 p.Id FROM @nuevosPago p WHERE p.FolioVenta = f.Folio),
               'Ajuste por cambio restado dos veces en VentasPos/VentaService (corregido en código)'
        FROM dbo.tmpAjusteCortes f
        WHERE f.Aplicable = 1;

        /* --- Recalcular histocortes desde Cortes (Monto/Mas/Menos/Tarjeta) --- */
        DECLARE @p decimal(18,4) = (SELECT ISNULL(Porcentaje, 0) FROM Tarjeta WHERE Id = 1);

        ;WITH d AS (
            SELECT
                TRY_CAST(idCorte AS int) AS IdCorte,
                Concepto,
                TRY_CAST(REPLACE(ISNULL(Monto,'0'),'$','') AS DECIMAL(18,2)) AS M,
                UPPER(LTRIM(RTRIM(ISNULL(Tipo,'')))) AS Met,
                CASE WHEN Concepto = 'APERTURA DE CAJA'
                       OR Concepto LIKE 'Entrada en caja por concepto%'
                       OR Concepto LIKE 'Salida en caja por concepto%' THEN 'IGNORAR'
                     WHEN Concepto LIKE 'Cancelacion%' OR Concepto LIKE 'Cancelación%' THEN 'CANCELACION'
                     ELSE 'VENTA' END AS TipoMov
            FROM Cortes
        ),
        r AS (
            SELECT
                IdCorte,
                ISNULL(SUM(CASE WHEN Concepto = 'APERTURA DE CAJA' THEN M ELSE 0 END),0) AS Apertura,
                ISNULL(SUM(CASE WHEN Concepto LIKE 'Entrada en caja por concepto%' THEN M ELSE 0 END),0) AS Entradas,
                ISNULL(SUM(CASE WHEN Concepto LIKE 'Salida en caja por concepto%' THEN ABS(M) ELSE 0 END),0) AS Salidas,
                ISNULL(SUM(CASE WHEN TipoMov='CANCELACION' AND (Met LIKE '%EFECTIVO%' OR Met LIKE '%01=%') THEN ABS(M) ELSE 0 END),0) AS CancelEf,
                ISNULL(SUM(CASE WHEN TipoMov='CANCELACION' AND Met<>'' AND Met NOT LIKE '%EFECTIVO%' AND Met NOT LIKE '%01=%' THEN ABS(M) ELSE 0 END),0) AS CancelOtros,
                ISNULL(SUM(CASE WHEN TipoMov='VENTA' AND M>0 AND (Met LIKE '%EFECTIVO%' OR Met LIKE '%01=%') THEN M ELSE 0 END),0) AS MasVentas,
                ISNULL(SUM(CASE WHEN TipoMov='VENTA' AND (Met LIKE '%TARJETA%' OR Met LIKE '%04=%' OR Met LIKE '%28=%') THEN M ELSE 0 END),0) AS Tarjeta,
                ISNULL(SUM(CASE WHEN TipoMov='VENTA' AND (Met LIKE '%TRANFERENCIA%' OR Met LIKE '%TRANSFERENCIA%' OR Met LIKE '%03=%') THEN M ELSE 0 END),0) AS Trans,
                ISNULL(SUM(CASE WHEN TipoMov='VENTA' AND Met<>''
                                 AND Met NOT LIKE '%EFECTIVO%' AND Met NOT LIKE '%01=%'
                                 AND Met NOT LIKE '%TARJETA%' AND Met NOT LIKE '%04=%' AND Met NOT LIKE '%28=%'
                                 AND Met NOT LIKE '%TRANFERENCIA%' AND Met NOT LIKE '%TRANSFERENCIA%' AND Met NOT LIKE '%03=%'
                                THEN M ELSE 0 END),0) AS Otros
            FROM d
            GROUP BY IdCorte
        ),
        f AS (
            SELECT IdCorte,
                   MasVentas + Apertura + Entradas AS Mas,
                   -(Salidas + CancelEf) AS Menos,
                   Tarjeta,
                   MasVentas - CancelEf + Tarjeta - CAST(Tarjeta*(@p/100.0) AS DECIMAL(18,2)) + Trans + Otros - CancelOtros AS Monto
            FROM r
        )
        UPDATE h
           SET Monto   = CONVERT(nvarchar(100), CAST(f.Monto AS DECIMAL(18,2))),
               Mas     = CONVERT(nvarchar(100), CAST(f.Mas AS DECIMAL(18,2))),
               Menos   = CONVERT(nvarchar(100), CAST(f.Menos AS DECIMAL(18,2))),
               Tarjeta = CONVERT(nvarchar(100), CAST(f.Tarjeta AS DECIMAL(18,2)))
        OUTPUT DELETED.Id, DELETED.Monto, DELETED.Mas, DELETED.Menos, DELETED.Tarjeta,
               INSERTED.Monto
          INTO histocortesAjusteLog (IdCorte, MontoAntes, MasAntes, MenosAntes, TarjetaAntes, MontoDespues)
          FROM histocortes h
          INNER JOIN f ON f.IdCorte = h.Id
          WHERE h.Id IN (SELECT DISTINCT IdCorte FROM dbo.tmpAjusteCortes WHERE Aplicable = 1);

        PRINT '>> Corte: líneas agregadas / VentasPagos / cortes históricos actualizados.';

        /* --- Verificación antes de confirmar --- */
        IF EXISTS (
            SELECT 1
            FROM (
                SELECT DISTINCT TRY_CAST(idCorte AS int) AS IdCorte
                FROM Cortes WHERE Concepto LIKE 'Venta a contado folio%'
            ) c
            OUTER APPLY (
                SELECT SUM(TRY_CAST(REPLACE(Monto,'$','') AS DECIMAL(18,2))) AS Archivado
                FROM Cortes x
                WHERE TRY_CAST(x.idCorte AS int) = c.IdCorte
                  AND x.Concepto LIKE 'Venta a contado folio%'
            ) a
            OUTER APPLY (
                SELECT SUM(TRY_CAST(REPLACE(v.Monto,'$','') AS DECIMAL(18,2))) AS Real
                FROM (
                    SELECT DISTINCT LTRIM(RTRIM(SUBSTRING(y.Concepto, 23, 100))) AS Folio
                    FROM Cortes y
                    WHERE TRY_CAST(y.idCorte AS int) = c.IdCorte
                      AND y.Concepto LIKE 'Venta a contado folio%'
                ) z
                INNER JOIN Ventas v ON v.Folio = z.Folio
            ) rr
            WHERE ISNULL(a.Archivado,0) <> ISNULL(rr.Real,0)
        )
        BEGIN
            ROLLBACK TRANSACTION;
            PRINT '>> ERROR: después del ajuste siguen existiendo cortes descuadrados. Se revirtió todo.';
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
   4. Verificación final: cortes contra categorías de su ventana
   --------------------------------------------------------------------------- */
PRINT '>> VERIFICACIÓN (Ventas Totales del corte vs total de categorías de su turno):';
;WITH d AS (
    SELECT
        TRY_CAST(idCorte AS int) AS IdCorte,
        Concepto,
        TRY_CAST(REPLACE(ISNULL(Monto,'0'),'$','') AS DECIMAL(18,2)) AS M,
        UPPER(LTRIM(RTRIM(ISNULL(Tipo,'')))) AS Met,
        CASE WHEN Concepto = 'APERTURA DE CAJA'
               OR Concepto LIKE 'Entrada en caja por concepto%'
               OR Concepto LIKE 'Salida en caja por concepto%' THEN 'IGNORAR'
             WHEN Concepto LIKE 'Cancelacion%' OR Concepto LIKE 'Cancelación%' THEN 'CANCELACION'
             ELSE 'VENTA' END AS TipoMov
    FROM Cortes
),
tot AS (
    SELECT IdCorte,
        ISNULL(SUM(CASE WHEN TipoMov='VENTA' AND M>0 AND (Met LIKE '%EFECTIVO%' OR Met LIKE '%01=%') THEN M ELSE 0 END),0) AS MasVentas,
        ISNULL(SUM(CASE WHEN TipoMov='VENTA' AND (Met LIKE '%TARJETA%' OR Met LIKE '%04=%' OR Met LIKE '%28=%') THEN M ELSE 0 END),0) AS Tarjeta,
        ISNULL(SUM(CASE WHEN TipoMov='VENTA' AND (Met LIKE '%TRANFERENCIA%' OR Met LIKE '%TRANSFERENCIA%' OR Met LIKE '%03=%') THEN M ELSE 0 END),0) AS Trans,
        ISNULL(SUM(CASE WHEN TipoMov='VENTA' AND Met<>''
                         AND Met NOT LIKE '%EFECTIVO%' AND Met NOT LIKE '%01=%'
                         AND Met NOT LIKE '%TARJETA%' AND Met NOT LIKE '%04=%' AND Met NOT LIKE '%28=%'
                         AND Met NOT LIKE '%TRANFERENCIA%' AND Met NOT LIKE '%TRANSFERENCIA%' AND Met NOT LIKE '%03=%'
                        THEN M ELSE 0 END),0) AS Otros,
        ISNULL(SUM(CASE WHEN TipoMov='CANCELACION' AND (Met LIKE '%EFECTIVO%' OR Met LIKE '%01=%') THEN ABS(M) ELSE 0 END),0) AS CancelEf,
        ISNULL(SUM(CASE WHEN TipoMov='CANCELACION' AND Met<>'' AND Met NOT LIKE '%EFECTIVO%' AND Met NOT LIKE '%01=%' THEN ABS(M) ELSE 0 END),0) AS CancelOtros
    FROM d GROUP BY IdCorte
),
ventanas AS (
    SELECT h.Id,
           h.Fecha AS Fin,
           ISNULL(
               (SELECT DATEADD(SECOND, 1, p.Fecha)
                FROM (SELECT TOP 1 Fecha FROM histocortes x WHERE x.Id < h.Id ORDER BY x.Id DESC) p),
               ISNULL((SELECT DATEADD(SECOND, -60, MIN(v.Fecha))
                       FROM Cortes c2
                       INNER JOIN Ventas v ON v.Folio = LTRIM(RTRIM(SUBSTRING(c2.Concepto, 23, 100)))
                       WHERE TRY_CAST(c2.idCorte AS int) = h.Id
                         AND c2.Concepto LIKE 'Venta a contado folio%'),
                      h.Fecha)
           ) AS Inicio
    FROM histocortes h
),
cat AS (
    SELECT vn.Id,
           ISNULL((SELECT SUM(vc.MontoTotal) FROM VentasContado vc
                   WHERE vc.Fecha >= vn.Inicio AND vc.Fecha <= vn.Fin
                     AND vc.FolioVenta IN (SELECT Folio FROM Ventas WHERE Estatus='COBRADO')), 0) AS Categorias
    FROM ventanas vn
)
SELECT h.Id AS Corte, h.Fecha,
       CAST(t.MasVentas - t.CancelEf + t.Tarjeta
            - CAST(t.Tarjeta * ((SELECT ISNULL(Porcentaje,0) FROM Tarjeta WHERE Id=1) / 100.0) AS DECIMAL(18,2))
            + t.Trans + t.Otros - t.CancelOtros AS DECIMAL(18,2))                     AS VentasTotales,
       CAST(c.Categorias AS DECIMAL(18,2))                                            AS CategoriasDeLaVentana,
       CAST(t.MasVentas - t.CancelEf + t.Tarjeta
            - CAST(t.Tarjeta * ((SELECT ISNULL(Porcentaje,0) FROM Tarjeta WHERE Id=1) / 100.0) AS DECIMAL(18,2))
            + t.Trans + t.Otros - t.CancelOtros - c.Categorias AS DECIMAL(18,2))      AS Diferencia
FROM histocortes h
LEFT JOIN tot t ON t.IdCorte = h.Id
LEFT JOIN cat c ON c.Id = h.Id
ORDER BY h.Id;

/* ---------------------------------------------------------------------------
   5. DESHACER (descomenta si hace falta)
   ---------------------------------------------------------------------------
   DELETE c FROM Cortes c       INNER JOIN CortesAjusteLog l ON l.IdCorteGenerado       = c.Id;
   DELETE p FROM VentasPagos p  INNER JOIN CortesAjusteLog l ON l.IdVentasPagosGenerado = p.Id;
   -- Restaurar histocortes con los valores previos:
   UPDATE h SET Monto = l.MontoAntes, Mas = l.MasAntes, Menos = l.MenosAntes, Tarjeta = l.TarjetaAntes
   FROM histocortes h INNER JOIN histocortesAjusteLog l ON l.IdCorte = h.Id;
   -- DELETE FROM CortesAjusteLog;  DELETE FROM histocortesAjusteLog;
   --------------------------------------------------------------------------- */

/* ---------------------------------------------------------------------------
   6. Auditoría
   --------------------------------------------------------------------------- */
IF OBJECT_ID('CortesAjusteLog', 'U') IS NOT NULL
BEGIN
    PRINT '>> HISTORIAL DE AJUSTES (últimos 30):';
    SELECT TOP 30 Id, IdCorte, Folio, Caso, Faltante, IdCorteGenerado, IdVentasPagosGenerado, FechaEjecucion
    FROM CortesAjusteLog
    ORDER BY Id DESC;
END

/* Limpieza opcional de la tabla de trabajo:
   IF OBJECT_ID('dbo.tmpAjusteCortes') IS NOT NULL DROP TABLE dbo.tmpAjusteCortes;
*/
