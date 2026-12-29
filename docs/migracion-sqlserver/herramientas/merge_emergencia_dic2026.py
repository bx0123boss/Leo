# -*- coding: utf-8 -*-
"""
Merge de la base de emergencia (21-12-Jaeger.accdb) a PuntoDeVenta (SQL Server).

Trae las 74 ventas del 19-21 dic 2026, sus 87 lineas de detalle, VentasCajero,
VentasPagos, los 3 cortes cerrados (Cortes + histocortes), el turno abierto
(tabla Corte), los 88 movimientos de Kardex de esos dias, descuenta el
inventario vendido y deja Folios/Fech en el consecutivo correcto.

Los folios de emergencia (VR11184-VR11257) ya existen en la base nueva con
otras ventas, asi que se renumeran a VR17599-VR17672. Los cortes 474-476 se
renumeran a 646-648.
"""
import re
import sys
import datetime
import pyodbc

ACCESS = r"C:\Jaeger Soft\21-12-Jaeger.accdb"
PWD = "75941232"
SQL_CS = (r"DRIVER={ODBC Driver 17 for SQL Server};SERVER=.\SQLEXPRESS;"
          r"DATABASE=PuntoDeVenta;Trusted_Connection=yes;TrustServerCertificate=yes;")

INICIO = "2026-12-19 00:00"
FOLIO_BASE = 17599          # Folios.FolioContado actual
CORTE_BASE = 646            # max(histocortes.Id) + 1
MAPA_CORTES = {474: CORTE_BASE, 475: CORTE_BASE + 1, 476: CORTE_BASE + 2}

aplicar = "--y" in sys.argv

acc = pyodbc.connect(r"DRIVER={Microsoft Access Driver (*.mdb, *.accdb)};"
                     rf"DBQ={ACCESS};PWD={PWD};", autocommit=True, readonly=True)
ca = acc.cursor()
sql = pyodbc.connect(SQL_CS)
cs = sql.cursor()

# ------------------------------------------------------------------ lectura
ca.execute("SELECT Id, Monto, Fecha, Folio, Estatus, Descuento, Pago FROM Ventas "
           "WHERE Fecha >= #%s# ORDER BY Fecha, Id" % INICIO)
ventas = ca.fetchall()
assert len(ventas) == 74, f"esperaba 74 ventas, hay {len(ventas)}"
mapa = {}
for i, v in enumerate(ventas):
    mapa[v.Folio] = "VR%05d" % (FOLIO_BASE + i)
print("Folios:", len(mapa), mapa[ventas[0].Folio], "->", mapa[ventas[-1].Folio])

ca.execute("SELECT Id, FolioVenta, IdProducto, Cantidad, Producto, MontoTotal, IdCliente, Fecha, Utilidad "
           "FROM VentasContado WHERE FolioVenta IN (%s) ORDER BY Id" % ",".join("'%s'" % f for f in mapa))
detalle = ca.fetchall()
print("VentasContado:", len(detalle))

ca.execute("SELECT Id, IdUsuario, Usuario, FolioVenta, Total, Fecha, Cajero "
           "FROM VentasCajero WHERE FolioVenta IN (%s) ORDER BY Id" % ",".join("'%s'" % f for f in mapa))
cajeros = ca.fetchall()
print("VentasCajero:", len(cajeros))

ca.execute("SELECT Id, Concepto, Monto, FechaHora, idCorte, Tipo FROM Cortes "
           "WHERE idCorte IN ('474','475','476') ORDER BY Id")
cortes = ca.fetchall()
print("Cortes:", len(cortes))

ca.execute("SELECT Id, Monto, Fecha, Mas, Menos, Tarjeta, Utilidad, Inversion FROM histocortes "
           "WHERE Id IN (474,475,476) ORDER BY Id")
histo = ca.fetchall()
print("histocortes:", len(histo))

ca.execute("SELECT Concepto, Monto, FechaHora, Pago FROM Corte ORDER BY Id")
corte_abierto = ca.fetchall()
print("Corte (turno abierto):", len(corte_abierto))

ca.execute("SELECT IdProducto, Tipo, Descripcion, ExistenciaAntes, ExistenciaDespues, Fecha, Precio "
           "FROM Kardex WHERE Fecha >= #%s# ORDER BY Id" % INICIO)
kardex = ca.fetchall()
print("Kardex 19-21:", len(kardex))

# consumo por producto (para descontar del inventario)
consumo = {}
for d in detalle:
    pid = str(d.IdProducto)
    consumo[pid] = consumo.get(pid, 0.0) + float(d.Cantidad or 0)
print("Productos con consumo:", len(consumo))

# ------------------------------------------------------------ vista previa
print("\n== VISTA PREVIA ==")
print("Ventas a insertar:            ", len(ventas))
print("VentasContado a insertar:     ", len(detalle))
print("VentasCajero a insertar:      ", len(cajeros))
print("VentasPagos a insertar:       ", len(ventas))
print("Cortes a insertar:            ", len(cortes), "ids", MAPA_CORTES)
print("histocortes a insertar:       ", len(histo))
print("Corte abierto (reemplaza):    ", len(corte_abierto))
print("Kardex a insertar:            ", len(kardex))
print("Folios: FolioContado -> %d ; Corte -> %d" % (FOLIO_BASE + len(ventas), CORTE_BASE + len(histo)))

if not aplicar:
    print("\nVista previa: ejecuta con --y para aplicar.")
    sys.exit(0)

# ------------------------------------------------------------------ aplicar
def reescribir(texto):
    if not texto:
        return texto
    return re.sub(r"VR\d+", lambda m: mapa.get(m.group(0), m.group(0)), texto)

try:
    # respaldo del turno abierto anterior
    cs.execute("IF OBJECT_ID('Corte_PRE_MERGE_20261221','U') IS NULL "
               "SELECT * INTO Corte_PRE_MERGE_20261221 FROM Corte")
    cs.execute("IF OBJECT_ID('MergeFoliosLog','U') IS NULL "
               "CREATE TABLE MergeFoliosLog (FolioViejo nvarchar(50), FolioNuevo nvarchar(50), "
               "Fecha datetime, Monto nvarchar(50), Estatus nvarchar(50), Pago nvarchar(50))")
    cs.executemany("INSERT INTO MergeFoliosLog VALUES (?,?,?,?,?,?)",
                   [(v.Folio, mapa[v.Folio], v.Fecha, v.Monto, v.Estatus, v.Pago) for v in ventas])

    # 1. Ventas
    cs.executemany(
        "INSERT INTO Ventas (Monto, Fecha, Folio, Estatus, Descuento, Pago) VALUES (?,?,?,?,?,?)",
        [(v.Monto, v.Fecha, mapa[v.Folio], v.Estatus, v.Descuento, v.Pago) for v in ventas])

    # 2. VentasContado
    cs.executemany(
        "INSERT INTO VentasContado (FolioVenta, IdProducto, Cantidad, Producto, MontoTotal, IdCliente, Fecha, Utilidad) "
        "VALUES (?,?,?,?,?,?,?,?)",
        [(mapa[d.FolioVenta], d.IdProducto, d.Cantidad, d.Producto, d.MontoTotal, d.IdCliente, d.Fecha, d.Utilidad)
         for d in detalle])

    # 3. VentasCajero
    cs.executemany(
        "INSERT INTO VentasCajero (IdUsuario, Usuario, FolioVenta, Total, Fecha, Cajero) VALUES (?,?,?,?,?,?)",
        [(c.IdUsuario, c.Usuario, mapa[c.FolioVenta], c.Total, c.Fecha, c.Cajero) for c in cajeros])

    # 4. VentasPagos (Access no la trae; se arma con el metodo de Ventas)
    cs.executemany(
        "INSERT INTO VentasPagos (FolioVenta, MetodoPago, Monto) VALUES (?,?,?)",
        [(mapa[v.Folio], v.Pago, v.Monto) for v in ventas])

    # 5. Cortes de los 3 cortes cerrados
    cs.executemany(
        "INSERT INTO Cortes (Concepto, Monto, FechaHora, idCorte, Tipo) VALUES (?,?,?,?,?)",
        [(reescribir(c.Concepto), c.Monto, c.FechaHora, str(MAPA_CORTES[int(c.idCorte)]), c.Tipo) for c in cortes])

    # 6. histocortes con id renumerado
    cs.executemany(
        "INSERT INTO histocortes (Id, Monto, Fecha, Mas, Menos, Tarjeta, Utilidad, Inversion) VALUES (?,?,?,?,?,?,?,?)",
        [(MAPA_CORTES[h.Id], h.Monto, h.Fecha, h.Mas, h.Menos, h.Tarjeta, h.Utilidad, h.Inversion) for h in histo])

    # 7. Corte: reemplazar el turno abierto por el del 21/12
    cs.execute("DELETE FROM Corte")
    cs.executemany(
        "INSERT INTO Corte (Concepto, Monto, FechaHora, Pago) VALUES (?,?,?,?)",
        [(reescribir(c.Concepto), c.Monto, c.FechaHora, c.Pago) for c in corte_abierto])

    # 8. Kardex
    cs.executemany(
        "INSERT INTO Kardex (IdProducto, Tipo, Descripcion, ExistenciaAntes, ExistenciaDespues, Fecha, Precio) "
        "VALUES (?,?,?,?,?,?,?)",
        [(k.IdProducto, k.Tipo, reescribir(k.Descripcion), k.ExistenciaAntes, k.ExistenciaDespues, k.Fecha, k.Precio)
         for k in kardex])

    # 9. Inventario: restar lo vendido
    for pid, cant in consumo.items():
        cs.execute("UPDATE Inventario SET Existencia = CAST(Existencia AS FLOAT) - ? WHERE Id = ?", cant, pid)

    # 10. Folios
    cs.execute("UPDATE Folios SET Numero = ? WHERE Folio = 'FolioContado'", FOLIO_BASE + len(ventas))
    cs.execute("UPDATE Folios SET Numero = ? WHERE Folio = 'Corte'", CORTE_BASE + len(histo))

    # 11. Fech (turno abierto del 21/12)
    cs.execute("UPDATE Fech SET Fecha = ? WHERE Id = 1", datetime.datetime(2026, 12, 21, 9, 11))

    sql.commit()
    print("\nMERGE APLICADO OK")
except Exception as e:
    sql.rollback()
    print("ERROR, se revirtio todo:", e)
    raise

# ------------------------------------------------------------- verificacion
print("\n== DESPUES ==")
for t in ("Ventas", "VentasContado", "VentasCajero", "VentasPagos", "Cortes", "histocortes", "Corte", "Kardex"):
    cs.execute(f"SELECT COUNT(*) FROM {t}")
    print(f"{t}: {cs.fetchone()[0]}")
cs.execute("SELECT TOP 1 Folio, Fecha, Monto FROM Ventas ORDER BY Fecha DESC, Id DESC")
print("Ultima venta:", cs.fetchone())
cs.execute("SELECT Folio, Numero FROM Folios ORDER BY Folio")
print("Folios:", cs.fetchall())
cs.execute("SELECT TOP 5 Id, Fecha, Monto, Mas, Menos, Tarjeta FROM histocortes ORDER BY Id DESC")
print("histocortes nuevos:", cs.fetchall())
cs.execute("SELECT Concepto, Monto, FechaHora, Pago FROM Corte ORDER BY Id")
print("Corte (turno abierto):")
for r in cs.fetchall():
    print("  ", r)

acc.close()
sql.close()

