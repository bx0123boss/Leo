-- Ajuste: mostrar u ocultar el selector de precio (frmPrecio) en ventas.
-- Si MostrarPrecioMayoreo = 0, la venta toma PrecioVenta por defecto.
-- Se conserva el comportamiento actual (1) para no cambiar abruptamente el flujo existente.
IF COL_LENGTH('dbo.Configuracion', 'MostrarPrecioMayoreo') IS NULL
BEGIN
    ALTER TABLE dbo.Configuracion
        ADD MostrarPrecioMayoreo BIT NULL
            CONSTRAINT DF_Configuracion_MostrarPrecioMayoreo DEFAULT (1) WITH VALUES;
END
GO

UPDATE dbo.Configuracion
SET MostrarPrecioMayoreo = 1
WHERE MostrarPrecioMayoreo IS NULL;
GO
