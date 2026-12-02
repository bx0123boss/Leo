# Revisión de `frmCorte.cs` y del grid de Categorías Agrupadas

**Fecha de la revisión:** 26/11/2026 · Turno abierto 07:16:54 · Corte parcial analizado hasta 17:27
**Alcance:** únicamente `BRUNO/frmCorte.cs` (grid `dgvCategoriasAgrupadas` incluido). Base: `PuntoDeVenta` en `.\SQLEXPRESS`.

---

## 1. Estado real del turno (medido en SQL)

| Concepto | Valor |
|---|---|
| Apertura de caja | $500 |
| Ventas efectivo (119 líneas) | $6,640 |
| Ventas tarjeta (16 líneas) | $1,713 |
| Ventas transferencia (2 líneas) | $610 |
| **Total pagos registrados en `Corte`** | **$8,963** |
| Salidas de caja (7 movimientos) | $1,675 |
| Cancelaciones (apartados A0000–A0003, `Pago = NULL`) | $3 |
| Comisión tarjeta (`Tarjeta.Porcentaje`) | 0.00 % → $0 |
| Efectivo en caja mostrado por `frmCorte` | $5,465 |
| **Categorías individuales (`dataGridView6`)** | **$9,452** |
| **Grupos (`dgvCategoriasAgrupadas`)** | **$9,452** |
| **Descuadre categorías vs pagos** | **$489** |

Los dos grids de categorías **sí cuadran entre sí** (9,452 = 9,452). Lo que no cuadra es el total de categorías contra el total de pagos del corte: **$489 de diferencia**.

### Origen exacto de los $489 (no es un bug de `frmCorte`)

13 folios del turno donde `Ventas.Monto` ≠ suma de pagos registrados en `Corte`/`VentasPagos`:

| Folio | Venta | Pagos registrados | Diferencia | Pago |
|---|---|---|---|---|
| VR2715 | 33 | 0 | 33 | Efectivo |
| VR2720 | 28 | 0 | 28 | Efectivo |
| VR2745 | 13 | 0 | 13 | Efectivo |
| VR2771 | 67 | 0 | 67 | Efectivo |
| VR2772 | 21 | 0 | 21 | Efectivo |
| VR2778 | 58 | 0 | 58 | Efectivo |
| VR2784 | 78 | 0 | 78 | Efectivo |
| VR2773 | 146 | 92 | 54 | Efectivo |
| VR2774 | 66 | 52 | 14 | Efectivo |
| VR2775 | 57 | 14 | 43 | Efectivo |
| VR2776 | 165 | 130 | 35 | Efectivo |
| VR2790 | 213 | 206 | 7 | Efectivo |
| VR2800 | 62 | 24 | 38 | Efectivo |
| | | **Total** | **489** | |

En los 7 primeros el ticket existe y está `COBRADO`, pero no quedó **ninguna** línea en `Corte` ni en `VentasPagos`. En los 6 restantes `Corte` y `VentasPagos` coinciden entre sí pero son **menores** que `Ventas.Monto` y que la suma de `VentasContado`.

Conclusión: el descuadre nace al **cobrar** (`frmPago`/`frmVentas` guardan un importe de pago distinto al total vendido), no al leer el corte. `frmCorte` solo refleja fielmente lo que hay en `Corte` (8,963) mientras las categorías se calculan desde `VentasContado` (9,452).

---

## 2. Hallazgos en `frmCorte.cs`

### 2.1 Críticos (afectan el cuadre)

**H1 · Ninguna consulta de `Corte` filtra por turno (líneas 254–337).**
Las 8 consultas (`dgvCorte`, cancelaciones, entradas, salidas, tarjeta, transferencia, otros, abonos) leen `SELECT * FROM Corte` completo. Solo funciona porque `button1` hace `truncate table Corte` al cerrar. Si el cierre falla a medias (excepción tras los `INSERT INTO Cortes`), el siguiente corte **duplica** todos los movimientos. `dgvFolios` sí filtra por fecha, así que quedan dos universos distintos en el mismo formulario.

**H2 · `dgvOtrosPagos` mezcla cancelaciones (línea 327).**
El filtro excluye `Abono%`, `Entrada...` y `Salida...`, pero **no** `Cancelacion%`. Hoy no se nota porque todas las cancelaciones tienen `Pago = NULL` (excluidas por `NOT IN`), pero en cuanto se cancele una venta con tarjeta o vales, el reembolso se **sumará** como venta en lugar de restarse.

**H3 · `tn` no aplica la fórmula validada (línea 642).**
```csharp
decimal tn = Convert.ToDecimal(mas) + tarjetaSinComision + comisionTarjeta + Convert.ToDecimal(trans) + Convert.ToDecimal(otros);
```
Suma la tarjeta **bruta** (neto + comisión = bruto) y **no resta** `cancelacionesTarjeta` ni las cancelaciones de otros métodos. Debería ser:
```
tn = (mas - cancelEfectivo) + (tarjeta - comision) + trans + otros - cancelOtros
```
Con `Porcentaje = 0` y sin cancelaciones hoy coincide por casualidad ($8,963). Con comisión distinta de 0 el total queda inflado exactamente en la comisión.

**H4 · Cancelaciones con `Pago = NULL` son invisibles (hoy: −$3).**
`frmApartadoDetallado` inserta `insert into Corte(Concepto,Monto) Values('Cancelacion de la apartado...', -monto)` sin `FechaHora` ni `Pago`. Esos 4 registros:
- no entran a `dgvCancelEfectivo` (`Pago` no coincide),
- no entran a `dgvOtrosPagos` (`NULL NOT IN (...)` es UNKNOWN),
- no se descuentan de `lblECaja`.

Resultado: la caja física se muestra en **$5,465** cuando debería ser **$5,462**.

**H5 · `lblIVA` + `lblNoIva` no suman el total (líneas 643–644).**
```csharp
decimal subtotal = tn / 1.16m;
decimal iva = tn * 0.16m;   // ← incorrecto
```
Hoy: subtotal $7,726.72 + IVA $1,434.08 = **$9,160.80** ≠ $8,963. El IVA correcto es `tn - tn/1.16` ($1,236.28), y ambos deben sumar `tn`.

**H6 · Se guarda basura en `histocortes.Monto` (línea 909).**
Se inserta `lblTotal.Text`, que viene formateado como moneda. Los datos lo confirman:
```
Id 16 | Monto $11,505.00 | Mas 9866 | Menos -3130 | Tarjeta 2139
```
`histocortes.Monto` es texto con `$` y comas → cualquier `SUM(Monto)` posterior en `frmHistorialCortes` / `frmCortePorFechas` falla o da resultados erróneos.

**H7 · `histocortes.Mas/Menos` no reproducen `lblECaja` (líneas 908–909).**
- `Mas = apertura + mas + entradas` → mezcla fondo inicial con ventas: hoy $7,140.
- `Menos = -(salidas + cancelaciones)` donde `cancelaciones = efectivo + tarjeta` → resta de la caja física una cancelación que se hizo con tarjeta (no salió efectivo).
- No resta `cancelacionesEfectivo` en `Mas` ni las de otros métodos.
Hoy los números salen por coincidencia ($7,140 − $1,675); con cualquier cancelación se descuadra.

### 2.2 Medios

**H8 · Fecha de apertura tomada de `Fech`, no de `Corte` (líneas 243–249, 339–345).**
`fechaApertura` se lee de `Fech.Fecha` y se re-parsea con `DateTime.TryParse` desde un `string`; si falla, cae a `DateTime.Now.Date` (medianoche) sin avisar. Además `frmAbrirCaja` actualiza `Fech` en `FormClosing` y solo inserta `APERTURA DE CAJA` si el monto no está vacío ni es "0": es posible tener fecha de apertura sin apertura real (o al revés). La fuente correcta es `SELECT MIN(FechaHora) FROM Corte WHERE Concepto='APERTURA DE CAJA'`, y comparar `DateTime`, no cadenas.

Hoy `Fech.Fecha` = 26/11/2026 07:16:54 = apertura real, así que **el desfase de fecha (hipótesis 1 del plan) no se está produciendo en este turno**.

**H9 · `Convert.ToSingle` para importes (líneas 484, 494, 504, 526, 530, 534, 538).**
`float` de 32 bits pierde centavos con totales altos. Debería ser `decimal` en todo el archivo (`mas`, `tarjeta`, `trans`, `otros`, `salidas`, `cancelaciones*`).

**H10 · Filas de `Corte` sin `Pago` quedan fuera de todo el desglose.**
`ANTICIPO DE SERVICIO FOLIO…` (`frmAgregarServicio`) y `COBRO DE SERVICIO FOLIO…` (`frmServicios`) se insertan sin `Pago`. No aparecen en efectivo, tarjeta, transferencia **ni** otros, pero sí mueven la caja. Hoy no hay ninguna, pero es un hueco estructural.

**H11 · Abonos sin `Pago` caen en "otros" (líneas 516–539).**
Si `dataGridView5[4,i]` es `NULL`, `tipoPago = ""` → `else` → `otros += valor`, aunque haya sido efectivo (afecta caja física y método de pago).

**H12 · `dgvFolios` puede romper el cierre (líneas 786–799).**
`row.Cells["Pago"].Value.ToString()` lanza `NullReferenceException` si `Ventas.Pago` es `NULL`; y si el pago es `MIXTO`, cae en `otrosB` (el `else`), quedando fuera de efectivo/tarjeta en `histocortesB`.

**H13 · Cierre sin transacción (líneas 859–921).**
Los `INSERT INTO Cortes` / `histocortes` / `truncate table Corte` se ejecutan sueltos. Cualquier excepción intermedia deja el turno a medio cerrar y sin forma limpia de reintentar.

**H14 · Columna "Seleccionar" duplicada (líneas 593–598).**
Se hace `dgvFolios.Columns.Insert(0, checkColumn)` en cada `Load`; al recargar el formulario aparecen columnas repetidas.

### 2.3 Menores / observaciones

- **H15** `dgvCorte` manda a `salidas` cualquier línea negativa (línea 423) que no sea salida/abono/cancelación; en la práctica no ocurre, pero mezcla conceptos.
- **H16** `porcentaje` se queda en 0 sin aviso si `Tarjeta` no tiene `Id = 1` (línea 234–241): la comisión desaparece en silencio.
- **H17** `dgvEntradas` incluye `APERTURA DE CAJA`; si hubiera dos aperturas, se suman ambas (líneas 450–467).
- **H18** No hay `using`/`Dispose` de `conectar`, `da` ni `cmd` (a diferencia de `Conexion.cs`, que sí lo hace). El formulario abre la conexión una sola vez y la deja abierta hasta `Application.Exit()`.
- **H19** Interpolación de fechas y conceptos en el SQL (líneas 344–406, 588, 909): funciona, pero conviene parametrizar.
- **H20** El plan sospechaba inconsistencia `Monto/Pago` vs `Total/FormaPago`: **en esta base no existe**. `Corte` tiene `Id, Concepto, Monto, FechaHora, Pago` y todos los `SELECT *` mapean `[1]=Concepto, [2]=Monto, [4]=Pago` correctamente. Ítems 4.4 del plan: sin acción.
- **H21** `Corte.Monto` es `int` (pesos enteros). Hoy no rompe el cuadre porque todo se vende en enteros, pero impide manejar centavos.
- **H22** `dataGridView1`/utilidades (líneas 555–570): solo suma líneas con `Utilidad > 0`, por lo que `inversion = total - utilidad` queda subestimada cuando hay líneas con utilidad ≤ 0.

---

## 3. El grid de Categorías Agrupadas (`dgvCategoriasAgrupadas`)

### 3.1 Cómo está hoy (líneas 368–410)

```sql
SELECT Grupo, Piezas, Total FROM (
  SELECT ISNULL(g.Nombre,'Sin Grupo') AS Grupo, SUM(vc.Cantidad), SUM(vc.MontoTotal), 0 AS Orden
  FROM VentasContado vc
  INNER JOIN ventas v            ON v.Folio = vc.FolioVenta
  INNER JOIN INVENTARIO i        ON vc.IdProducto = i.Id
  LEFT  JOIN Categorias c        ON c.Nombre = i.Categoria
  LEFT  JOIN GruposCategoriasDetalle d ON c.Id = d.IdCategoria
  LEFT  JOIN GruposCategorias g  ON d.IdGrupo = g.IdGrupo AND g.Activo = 1
  WHERE v.Estatus='Cobrado' AND v.Fecha BETWEEN … GROUP BY ISNULL(g.Nombre,'Sin Grupo')
  UNION ALL  -- fila TOTAL GENERAL (misma consulta, sin GROUP BY)
) AS Resumen ORDER BY Orden ASC, Total DESC
```

### 3.2 Resultado real de hoy

| Grupo | Piezas | Total |
|---|---|---|
| Sin Grupo | 689 | $8,811 |
| CAFÉ | 11 | $641 |
| **TOTAL GENERAL** | **700** | **$9,452** |

El 93 % de las ventas cae en **"Sin Grupo"**. No es un error de suma (los dos grids coinciden), es un problema de **datos y de diseño del JOIN**:

### 3.3 Causa raíz nº 1: el grupo `ALIMENTOS` está **inactivo**

```
IdGrupo 1 = CAFÉ      Activo = 1
IdGrupo 2 = ALIMENTOS Activo = 0   ← aquí están Laminado, Galletería, Muffins, Feité
```

Por el `AND g.Activo = 1` del `LEFT JOIN`, sus ventas se resuelven con `g.Nombre = NULL` y caen en "Sin Grupo". Solo CAFÉ (641) se agrupa de verdad.

Si `ALIMENTOS` estuviera activo el grid mostraría: **CAFÉ $641 · ALIMENTOS $3,028 · Sin Grupo $5,783**.

Además, categorías sin ninguna asignación: `Pan tradicional` ($2,817), `Salado` ($1,251), `Familiar` ($880), `Pays y repostería` ($835), `Complementos`, `TEMPORADA`.

### 3.4 Causa raíz nº 2: el grupo se resuelve **por nombre de categoría**

`LEFT JOIN Categorias c ON c.Nombre = i.Categoria` — sin `IdCategoria`. Hay nombres que ya divergen:

| En `VentasContado.Categoria` | En `Categorias` | En `INVENTARIO` |
|---|---|---|
| `Bebidas en base espresso calientes` | no existe (`Bebidas en base espresso`) | — |
| — | no existe | `Bebidas base leche frías` |
| — | no existe | `Bebidas en base espresso frías` |

Cualquier venta de esos productos cae en "Sin Grupo" aunque su categoría "hermana" sí tenga grupo. Y si se renombra una categoría en el catálogo, **todo el historial** cambia de grupo, mientras `dataGridView6` sigue mostrando el nombre guardado en la venta → los dos grids dejan de cuadrar.

### 3.5 Causa raíz nº 3: `INNER JOIN INVENTARIO`

`dataGridView6` **no** hace `JOIN` con `INVENTARIO`; el de grupos **sí**. Si un producto se borra del catálogo (o se vende "varios" con `IdProducto` inválido), su importe desaparece del grid de grupos y `TOTAL GENERAL` deja de coincidir con el de categorías individuales. Hoy: 0 huérfanos, así que no se manifiesta; mañana sí. **Hay que pasarlo a `LEFT JOIN`** con `COALESCE(NULLIF(i.Categoria,''), NULLIF(vc.Categoria,''), 'SIN CATEGORIA')`.

### 3.6 Otras diferencias con el grid individual

| | `dataGridView6` | `dgvCategoriasAgrupadas` |
|---|---|---|
| Rango de fechas | `VentasContado.Fecha` | `Ventas.Fecha` |
| Filtro de estatus | `FolioVenta IN (SELECT Folio FROM Ventas WHERE Estatus='COBRADO')` | `v.Estatus='Cobrado'` |
| Categoría | `VentasContado.Categoria` (texto de la venta) | `INVENTARIO.Categoria` (texto actual del catálogo) |
| Join inventario | no | `INNER` |
| Fila de total | la genera SQL (`UNION ALL`) | la genera SQL (`UNION ALL`) |

Hoy ambas fechas coinciden al segundo en todos los folios, pero son **dos escrituras distintas** (`VentasContado` línea 546 y `Ventas` línea 594 de `frmVentas.cs`) con dos `DateTime.Now` separados: una venta a las 23:59:59 puede quedar en un día para un grid y en otro para el otro.

`'Cobrado'` vs `'COBRADO'` funciona solo por la collation case-insensitive por defecto.

### 3.7 Riesgos que **no** se materializan

- **Doble conteo por categoría en 2 grupos:** estructuralmente imposible gracias al índice único `UQ_Categoria_UnicoGrupo` en `GruposCategoriasDetalle`. Sin ese índice, el `LEFT JOIN` multiplicaría filas (hoy 80 líneas pasarían por el join de detalle). Vale la pena dejar el `DISTINCT`/validación o al menos saber que ese índice es el que sostiene el cuadre.
- **Duplicados de categoría por nombre:** 0 (el chequeo D del plan no devuelve filas).
- **Productos huérfanos:** 0.

### 3.8 Corrección propuesta para el grid de grupos

Una sola consulta, alineada con el grid individual y con el total de pagos:

```sql
DECLARE @FA DATETIME = (SELECT MIN(FechaHora) FROM Corte WHERE Concepto='APERTURA DE CAJA');
DECLARE @FF DATETIME = GETDATE();

WITH Lineas AS (
    SELECT
        COALESCE(NULLIF(i.Categoria,''), NULLIF(vc.Categoria,''), 'SIN CATEGORIA') AS Categoria,
        vc.Cantidad, vc.MontoTotal
    FROM VentasContado vc
    INNER JOIN Ventas v ON v.Folio = vc.FolioVenta
    LEFT  JOIN INVENTARIO i ON i.Id = vc.IdProducto
    WHERE UPPER(v.Estatus) = 'COBRADO' AND vc.Fecha >= @FA AND vc.Fecha <= @FF
)
SELECT
    ISNULL(g.Nombre, 'Sin Grupo') AS Grupo,
    SUM(l.Cantidad)  AS Piezas,
    SUM(l.MontoTotal) AS Total
FROM Lineas l
LEFT JOIN Categorias c               ON c.Nombre = l.Categoria
LEFT JOIN GruposCategoriasDetalle d  ON d.IdCategoria = c.Id
LEFT JOIN GruposCategorias g         ON g.IdGrupo = d.IdGrupo   -- sin filtro Activo
GROUP BY ISNULL(g.Nombre, 'Sin Grupo')
UNION ALL
SELECT 'TOTAL GENERAL', SUM(l.Cantidad), SUM(l.MontoTotal) FROM Lineas l
ORDER BY 1;
```

Cambios: `INNER → LEFT JOIN INVENTARIO`, filtro por `VentasContado.Fecha` (igual que el individual), `UPPER()` explícito, y **quitar `g.Activo = 1`** (o decidir explícitamente qué hacer con grupos inactivos). Si se mantiene el filtro de activos, el grid seguirá mostrando 93 % en "Sin Grupo".

---

## 4. Qué arreglar y en qué orden

1. **Datos:** activar `ALIMENTOS` y asignar grupo a `Pan tradicional`, `Salado`, `Familiar`, `Pays y repostería`, `Complementos`, `TEMPORADA`. Sin esto el grid de grupos no sirve aunque el código esté perfecto.
2. **`frmCorte.cs`:** H1 (filtro por turno), H2 (cancelaciones fuera de otros), H3 (`tn`), H4 (cancelaciones sin método), H5 (IVA), H6 (`histocortes.Monto` numérico), H7 (`Mas/Menos`).
3. **Grid de grupos:** reemplazar el query por el de 3.8 (LEFT JOIN inventario + misma fecha que el individual + criterio de grupo inactivo).
4. ~~**Cobro:** investigar por qué se cobra un importe distinto al total de la venta~~ → **resuelto**, ver sección 5.

---

## 5. Causa raíz del descuadre Ventas ↔ Corte (26/11/2026)

### 5.1 El descuadre no viene de `frmCorte` ni de `frmVentas`

Todas las ventas del turno se capturaron en el **POS web**, no en el escritorio:

| Prueba | Resultado |
|---|---|
| `VentasCajero.Usuario` de los 144 folios | `cajero 1` — valor hardcodeado en `VentasPos.razor:1471`; ese usuario no existe en `Usuarios` |
| `Corte.Pago` de las líneas de venta | `Efectivo` / `Tarjeta` / `Transferencia` (nombres del `<select>` web). `frmPago` solo produce códigos `01=EFECTIVO`, `04=TARJETA…` |
| Líneas `01=EFECTIVO` del turno | las 7 son `Salida en caja…`, ninguna es venta |

`frmVentas` inserta `pago.Value` (bruto) y `total` sin volver a tocar el cambio; `frmPago` mixto resta el cambio **una sola vez** sobre los importes brutos. Ese flujo es correcto y no generó ninguna venta hoy.

### 5.2 El bug: cambio restado dos veces en el flujo web de contado

`VentasPos.razor:1474-1479` envía el detalle **ya neto** en pago simple:

```csharp
PagosDetalle = esPagoMixto
    ? new Dictionary<string, double>(pagosRealizados)   // bruto (mixto)
    : new Dictionary<string, double> { { metodoPagoSeleccionado, TotalCalculado } };  // neto
```

y a la vez `Cambio = CambioCalculado = montoRecibido - TotalCalculado` (`VentasPos.razor:711/1463`).

`VentaService.ProcesarVentaContado` restaba ese cambio otra vez del detalle (`VentaService.cs:446-453`). Resultado: `Corte = Total - Cambio`; si el cambio superaba el total, `Math.Max(0,…)` lo dejaba en 0 y el `if (p.Value > 0)` omitía la línea por completo (sin fila en `Corte` ni en `VentasPagos`).

Traza de VR2800: total 62, cajero teclea billete de $100 → cambio 38 → detalle `{Efectivo: 62}` → 62 − 38 = **24**. `Ventas` guarda 62.

Verificación aritmética con los 13 folios (el faltante `Total − Corte` reconstruye el efectivo recibido en billetes redondos): VR2773 $200, VR2774 $80, VR2775 $100, VR2776 $200, VR2790 $220, VR2800 $100. Los 7 folios sin línea corresponden a cambio ≥ total (p. ej. VR2715: total 33, recibió $100).

### 5.3 Corrección aplicada (`PuntoVentaWeb/Services/VentaService.cs`)

1. El cambio solo se aplica **sobre el excedente real** del detalle: `cambioAplicar = min(req.Cambio, sumaPagos - req.Total)`. En pago simple el excedente es 0 → no se resta nada; en mixto el excedente es exactamente el cambio → comportamiento idéntico al actual.
2. Validación antes de insertar: si `Σ pagos ≠ Total` se lanza excepción y la transacción no guarda nada (ni `Ventas`, ni `VentasContado`, ni `Corte`, ni `VentasPagos`). Así `Ventas` y `Corte` no pueden volver a divergir en silencio.

Simulación de la corrección sobre los 13 folios: los 13 quedan con `Corte = Total` (VR2773 → 146, VR2774 → 66, VR2775 → 57, VR2776 → 165, VR2790 → 213, VR2800 → 62). Compila sin errores (`dotnet build`, 0 errores).

### 5.4 Pendientes derivados

- El turno de hoy conserva el hueco de $489 (no se toca la BD, por decisión).
- `Corte.Monto` es `int`: si algún día se cobran centavos, la conversión redondea y el corte puede desviarse ±$1. Considerar `DECIMAL(18,2)`.
- `PagosDetalle` en pago simple podría enviarse con `montoRecibido` (bruto) y dejar que el servicio reste el cambio; hoy no es necesario porque el servicio ya se autocorrige, pero documenta la convención: **mixto = bruto, simple = neto**.

---

## 6. Corrección aplicada en rmCorte (26/11/2026, plan de títulos y fórmulas)

### 6.1 Títulos exactos (Designer + código)

Leyendas de panel2 con prefijo de signo: + Apertura de Caja, + Ventas Efectivo, + Entradas de Caja, - Salidas de Caja, - Cancelaciones Efectivo, - Cancelaciones Otros, = Efectivo en Caja, + Ventas Tarjetas, - {n}% Comisión, + Ventas Transferencia, + Otros Pagos, = Ventas Totales. Anchos verificados: la leyenda más larga mide 184 px a Segoe UI 12 pt y los valores arrancan en x=200, así que no se empalman.

Renombrados: dgvCancelTarjeta→dgvCancelOtros, lblCancelTarjeta→lblCancelOtros, 	abPageCancelTarjeta→	abPageCancelOtros (pestaña "Canc. Otros").

### 6.2 Consultas

- dgvOtrosPagos: excluye Cancelacion%/Cancelación% y registros con Pago NULL o vacío.
- dgvCancelOtros: todas las cancelaciones con Pago no vacío y distinto de efectivo.
- dgvCancelEfectivo: cancelaciones con Pago efectivo usando LIKE '%EFECTIVO%' / '%01=%'.
- dataGridView4 (transferencias) y dataGridView3 (tarjetas): excluyen cancelaciones para no contarlas dos veces.

### 6.3 Fórmulas

`
= Ventas Totales = mas - cancelacionesEfectivo + tarjeta - comision + trans + otros - cancelacionesOtros
Subtotal = Ventas Totales / 1.16      IVA = Ventas Totales - Subtotal
= Efectivo en Caja = apertura + mas + entradas - salidas - cancelacionesEfectivo
`

lblCredito muestra el bruto; lbl5por la comisión. Ticket resumen con los 8 rubros + arqueo, importes en positivo (el signo va en el título).

### 6.4 Historial

histocortes.Monto se guarda numérico (antes ",452.00", que rompía cualquier SUM) y Menos solo incluye salidas + cancelaciones en efectivo.

### 6.5 Validación con datos reales del turno

| Rubro | Valor |
|---|---|
| + Apertura de Caja | .00 |
| + Ventas Efectivo | ,129.00 |
| + Entradas de Caja | .00 |
| - Salidas de Caja | ,675.00 |
| - Cancelaciones Efectivo | .00 |
| = Efectivo en Caja | **,954.00** |
| + Ventas Tarjetas | ,713.00 |
| - Comisión | .00 |
| + Ventas Transferencia | .00 |
| + Otros Pagos | .00 |
| - Cancelaciones Otros | .00 |
| = Ventas Totales | **,452.00** |
| Subtotal / IVA | ,148.28 / ,303.72 |

Cuadra con Ventas (,452) y con VentasPagos (,452). Compila sin errores (MSBuild, 0 errores).

### 6.6 Pendiente

Las 4 cancelaciones de apartado del turno (Pago = NULL, −) siguen sin método registrado: no entran a ningún grid ni a = Efectivo en Caja. Si esas devoluciones fueron en efectivo, la caja real es ,951 y el formulario muestra ,954. Requiere decidir cómo se captura el método en rmApartadoDetallado (hoy inserta solo Concepto y Monto, sin FechaHora).

### 6.7 Cancelaciones de apartado: método tomado del abono (no supuesto)

Apartados, Abonos y VentasApartados **no guardan forma de pago**. El único registro del método son las líneas de Corte con concepto Abono del apartado con folio XXX / Abono a cuenta de Apartado con Folio: XXX.

rmApartadoDetallado ahora:

1. Al abrir, lee de Corte los abonos del folio agrupados por Pago (CargarMetodoDevolucion).
2. Si hay **un** método, lo fija y deshabilita el combo (se ve de dónde sale).
3. Si hay **varios**, reparte la devolución en la misma proporción en que se abonó (CalcularDevolucion), usando el monto de lblAbonado.
4. Si **no hay historial** (abonos de un turno ya cerrado, como los 4 apartados cancelados hoy), habilita un combo cmbMetodo para que el cajero elija: no se asume nada.
5. Inserta una fila de Corte por método, con FechaHora y signo negativo (RegistrarDevolucionEnCorte).

Verificado con datos sintéticos en transacción revertida:

| Folio de prueba | Abonos en Corte | Detección |
|---|---|---|
| A0009 | Efectivo 150 + Tarjeta 25 + sin método 10 | 2 métodos → reparto proporcional (el "sin método" se descarta) |
| A0010 |  1=EFECTIVO 30 (concepto con espacios Folio:  A0010) | 1 método detectado |

Los 4 registros con Pago = NULL que ya existen en el turno () se quedaron así: sus abonos no están en Corte, así que no hay de dónde jalarlo.

---

## 7. Mismo ajuste aplicado al historial (rmDetalleCorte)

rmDetalleCorte reconstruye el corte desde la tabla Cortes (archivo histórico), con Tipo en lugar de Pago y Monto como **nvarchar**. Se aplicaron exactamente las mismas reglas que en el corte vivo:

### 7.1 Títulos (Designer)

+ Apertura de Caja, + Ventas Efectivo, + Entradas de Caja, - Salidas de Caja, - Cancelaciones Efectivo, - Cancelaciones Otros, = Efectivo en Caja, + Ventas Tarjetas, - {n}% Comisión, + Ventas Transferencia, + Otros Pagos, = Ventas Totales.

Se agregó la pareja labelCancelOtros / lblCancelOtros (antes solo existía "Cancelaciones") y se corrió el bloque 36 px para que el orden sea idéntico al del corte vivo.

### 7.2 Cuentas

| Rubro | Regla |
|---|---|
| + Ventas Efectivo | Cortes con Tipo efectivo, Monto > 0, sin Abono/Apertura/Entrada/Salida/Cancelación; más abonos en efectivo |
| - Cancelaciones Efectivo | Concepto LIKE 'Cancelacion%' y Tipo efectivo (LIKE '%EFECTIVO%' / '%01=%'), en ABS |
| + Ventas Tarjetas | bruto, sin abonos ni cancelaciones |
| - Comisión | 	arjeta × porcentaje/100 |
| + Ventas Transferencia | sin abonos ni cancelaciones |
| + Otros Pagos | Tipo fuera de la lista, no vacío, sin abonos/entradas/salidas/cancelaciones |
| - Cancelaciones Otros | cancelaciones con Tipo no vacío y distinto de efectivo |
| = Ventas Totales | mas − cancelEf + tarjeta − comisión + trans + otros − cancelOtros |
| Subtotal / IVA | 	n / 1.16 y 	n − subtotal |
| = Efectivo en Caja | pertura + mas + entradas − salidas − cancelEf |

Cortes.Monto es nvarchar → las sumas de cancelaciones usan CAST(REPLACE(ISNULL(Monto,'0'),'$','') AS DECIMAL(18,2)).

### 7.3 Verificación

- **Residuo de clasificación = 0** en los 16 cortes históricos: toda fila de Cortes cae en exactamente un rubro (nada perdido ni duplicado).
- **Equivalencia vivo vs histórico**: copiando la tabla Corte a Cortes (idCorte 999) y aplicando ambas fórmulas, los 10 componentes salen idénticos en los 165 movimientos.
- Compila sin errores.

Efecto esperado: los totales históricos bajan respecto a lo impreso en su momento, por las cancelaciones (que antes no se restaban) y por la comisión (cuando Tarjeta.Porcentaje > 0). Ejemplo: corte #16 pasa de ,505 a ,450 (− de cancelaciones en efectivo).
