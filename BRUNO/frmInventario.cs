using Microsoft.Office.Interop.Excel;
using Org.BouncyCastle.Asn1.X509;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Font = System.Drawing.Font;

namespace JaegerSoft
{
    public partial class frmInventario : frmBase
    {
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL);
        SqlCommand cmd;
        public String usuario = "Admin";

        private List<ProductoInventario> listaCompletaInventario;
        private List<ProductoInventario> listaFiltradaInventario;
        private int tamanoPagina = 30;
        private int paginaActual = 1;
        private int totalPaginas = 0;

        public class ProductoInventario
        {
            public string Id { get; set; }
            public string Nombre { get; set; }
            public decimal PrecioVentaMayoreo { get; set; }
            public decimal PrecioVenta { get; set; }

            // Stock principal
            public decimal Existencia { get; set; }
            // NUEVO: Sumatoria de stock de todos los almacenes
            public decimal ExistenciaTotal { get; set; }

            public decimal Limite { get; set; }
            public string Categoria { get; set; }
            public decimal Especial { get; set; }
            public string IVA { get; set; }
            public string Unidad { get; set; }
            public string Uni { get; set; }

            // New fields
            public string ProveedorPrincipal { get; set; }
            public DateTime? FechaUltimaCompra { get; set; }
            public DateTime? FechaUltimaVenta { get; set; }
            public double VentasMes { get; set; }
            public double VentasAnio { get; set; }
            public double StockMaximo { get; set; }
            public int DiasReposicion { get; set; }
            public bool EsInsumo { get; set; }   
            public bool EsReceta { get; set; }   

            // Calculated fields - Ahora basados en ExistenciaTotal
            public string EstadoInventario
            {
                get
                {
                    if (ExistenciaTotal < Limite) return "COMPRAR";
                    if (StockMaximo > 0 && ExistenciaTotal > (decimal)StockMaximo) return "SOBRESTOCK";
                    return "NORMAL";
                }
            }

            public string NivelRotacion
            {
                get
                {
                    if (ExistenciaTotal <= 0) return "BAJA";
                    double rotacion = VentasMes / (double)ExistenciaTotal;
                    if (rotacion >= 1.5) return "ALTA ROTACIÓN";
                    if (rotacion >= 0.5) return "MEDIA";
                    return "BAJA";
                }
            }
        }

        public class ResumenCategoria
        {
            public string Categoria { get; set; }
            public decimal TotalExistencia { get; set; }
            public decimal TotalInversion { get; set; }
            public decimal TotalVenta { get; set; }
            public decimal Utilidad { get; set; }
        }

        public frmInventario()
        {
            InitializeComponent();
            this.MinimumSize = new Size(1346, 805);
        }

        private void BtnApartados_Click(object sender, EventArgs e)
        {
            frmAgregarInventario add = new frmAgregarInventario();
            add.ShowDialog();
        }

        private void frmInventario_Load(object sender, EventArgs e)
        {
            // 1. Estilizar Controles y DataGridView2 (Estilo Base)
            EstilizarComboBox(this.comboBox2);
            EstilizarDataGridView(this.dataGridView2);
            this.dataGridView2.DataBindingComplete += DataGridView2_DataBindingComplete;
            this.dataGridView2.ReadOnly = true;
            this.dataGridView2.AllowUserToAddRows = false;
            this.dataGridView2.AllowUserToDeleteRows = false;

            EstilizarBotonPaginador(btnPrimero);
            EstilizarBotonPaginador(btnAnterior);
            EstilizarBotonPaginador(btnSiguiente);
            EstilizarBotonPaginador(btnUltimo);

            conectar.Open();
            System.Data.DataTable dt = new System.Data.DataTable();
            cmd = new SqlCommand("Select Id,Nombre from Categorias;", conectar);
            SqlDataAdapter da = new SqlDataAdapter(cmd);
            da.Fill(dt);
            comboBox2.DisplayMember = "Nombre";
            comboBox2.ValueMember = "Id";
            comboBox2.DataSource = dt;
            DataSet ds = new DataSet();

            string queryInventario = @"SELECT I.*,
                                   CASE WHEN I.EsInsumo IS NULL THEN 0 ELSE I.EsInsumo END AS EsInsumoClean,
                                   CASE WHEN I.EsReceta IS NULL THEN 0 ELSE I.EsReceta END AS EsRecetaClean,
                                   (I.Existencia + ISNULL(Totales.TotalIA, 0)) AS ExistenciaTotal
                            FROM Inventario I
                            LEFT JOIN(
                                SELECT IdProducto, SUM(Existencia) AS TotalIA
                                FROM InventarioAlmacenes
                                GROUP BY IdProducto
                            ) Totales ON I.Id = Totales.IdProducto
                            ORDER BY I.Nombre; ";

            da = new SqlDataAdapter(queryInventario, conectar);
            da.Fill(ds, "Inventario");

            // Permisos de visibilidad en interfaz
            bool tienePermisoAnalitico = Sesion.TienePermiso("VER_ANALITICO_INVENTARIO");
            btnAlmacenes.Visible = Sesion.TienePermiso("MOD_ALMACENES");
            panelAnalitico.Visible = tienePermisoAnalitico;
            panelKpiContainer.Visible = tienePermisoAnalitico;

            // 2. Convertir el DataSet (DataTable) a una List<ProductoInventario>
            listaCompletaInventario = new List<ProductoInventario>();

            if (ds.Tables.Count > 0 && ds.Tables["Inventario"].Rows.Count > 0)
            {
                foreach (DataRow row in ds.Tables["Inventario"].Rows)
                {
                    ProductoInventario prod = new ProductoInventario();

                    prod.Id = row["Id"] == DBNull.Value ? "" : row["Id"].ToString();
                    prod.Nombre = row["Nombre"] == DBNull.Value ? "" : row["Nombre"].ToString();
                    prod.PrecioVentaMayoreo = row["PrecioVentaMayoreo"] == DBNull.Value ? 0m : Convert.ToDecimal(row["PrecioVentaMayoreo"]);
                    prod.PrecioVenta = row["PrecioVenta"] == DBNull.Value ? 0m : Convert.ToDecimal(row["PrecioVenta"]);
                    prod.Existencia = row["Existencia"] == DBNull.Value ? 0m : Convert.ToDecimal(row["Existencia"]);

                    // Asignar ExistenciaTotal
                    prod.ExistenciaTotal = row.Table.Columns.Contains("ExistenciaTotal") && row["ExistenciaTotal"] != DBNull.Value ? Convert.ToDecimal(row["ExistenciaTotal"]) : prod.Existencia;

                    prod.Limite = row["Limite"] == DBNull.Value ? 0m : Convert.ToDecimal(row["Limite"]);
                    prod.Categoria = row["Categoria"] == DBNull.Value ? "" : row["Categoria"].ToString();
                    prod.Especial = row["Especial"] == DBNull.Value ? 0m : Convert.ToDecimal(row["Especial"]);
                    prod.IVA = row["IVA"] == DBNull.Value ? "" : row["IVA"].ToString();
                    prod.Unidad = row["Unidad"] == DBNull.Value ? "" : row["Unidad"].ToString();
                    prod.Uni = row["Uni"] == DBNull.Value ? "" : row["Uni"].ToString();

                    prod.ProveedorPrincipal = row.Table.Columns.Contains("ProveedorPrincipal") && row["ProveedorPrincipal"] != DBNull.Value ? row["ProveedorPrincipal"].ToString() : "";
                    prod.FechaUltimaCompra = row.Table.Columns.Contains("FechaUltimaCompra") && row["FechaUltimaCompra"] != DBNull.Value ? Convert.ToDateTime(row["FechaUltimaCompra"]) : (DateTime?)null;
                    prod.FechaUltimaVenta = row.Table.Columns.Contains("FechaUltimaVenta") && row["FechaUltimaVenta"] != DBNull.Value ? Convert.ToDateTime(row["FechaUltimaVenta"]) : (DateTime?)null;
                    prod.StockMaximo = row.Table.Columns.Contains("StockMaximo") && row["StockMaximo"] != DBNull.Value ? Convert.ToDouble(row["StockMaximo"]) : 0.0;
                    prod.DiasReposicion = row.Table.Columns.Contains("DiasReposicion") && row["DiasReposicion"] != DBNull.Value ? Convert.ToInt32(row["DiasReposicion"]) : 0;
                    prod.EsInsumo = row.Table.Columns.Contains("EsInsumoClean") ? Convert.ToBoolean(row["EsInsumoClean"]) : false;
                    prod.EsReceta = row.Table.Columns.Contains("EsRecetaClean") ? Convert.ToBoolean(row["EsRecetaClean"]) : false;

                    listaCompletaInventario.Add(prod);
                }
            }

            listaFiltradaInventario = new List<ProductoInventario>(listaCompletaInventario);


            if (tienePermisoAnalitico)
            {
                this.Resize += FrmInventario_Resize;
            }

            CargarPagina();
        }

        private void FrmInventario_Resize(object sender, EventArgs e)
        {
            if (Sesion.TienePermiso("VER_ANALITICO_INVENTARIO"))
            {
                AjustarDisenoAnalitico();
            }
        }

        private void AjustarDisenoAnalitico()
        {
            if (panelAnalitico == null || !panelAnalitico.Visible) return;

            int W = panelAnalitico.Width;
            if (W <= 0) return;

            if (lblFinancieroTitulo != null) lblFinancieroTitulo.Location = new System.Drawing.Point(20, 6);

            if (lblFinancieroInversion != null) lblFinancieroInversion.Location = new System.Drawing.Point(20, 25);
            if (lblFinancieroVenta != null) lblFinancieroVenta.Location = new System.Drawing.Point(240, 25);
            if (lblFinancieroUtilidad != null) lblFinancieroUtilidad.Location = new System.Drawing.Point(460, 25);

            if (lblFinancieroMargen != null) lblFinancieroMargen.Location = new System.Drawing.Point(20, 52);
            if (lblFinancieroInmovilizado != null) lblFinancieroInmovilizado.Location = new System.Drawing.Point(240, 52);

            int RS = (W / 2) + 20;

            if (lblRiesgoTitulo != null) lblRiesgoTitulo.Location = new System.Drawing.Point(RS, 6);

            if (lblRiesgoCriticos != null) lblRiesgoCriticos.Location = new System.Drawing.Point(RS, 25);
            if (lblRiesgoSobrestock != null) lblRiesgoSobrestock.Location = new System.Drawing.Point(RS + 240, 25);

            if (lblRiesgoRotacion != null) lblRiesgoRotacion.Location = new System.Drawing.Point(RS, 52);
            if (lblRiesgoReposicion != null) lblRiesgoReposicion.Location = new System.Drawing.Point(RS + 240, 52);
        }

        #region PAGINACION
        private void CargarPagina()
        {
            if (listaFiltradaInventario == null)
            {
                dataGridView2.DataSource = null;
                return;
            }

            if (paginaActual < 1) paginaActual = 1;
            if (paginaActual > totalPaginas && totalPaginas > 0)
                paginaActual = totalPaginas;

            var datosPaginados = listaFiltradaInventario
                .Skip((paginaActual - 1) * tamanoPagina)
                .Take(tamanoPagina)
                .ToList();

            dataGridView2.DataSource = datosPaginados;

            totalPaginas = (int)Math.Ceiling(
                (double)listaFiltradaInventario.Count / tamanoPagina);

            ActualizarControlesPaginacion();
        }

        private void UpdateKpiSafe()
        {
            if (Sesion.TienePermiso("VER_ANALITICO_INVENTARIO"))
            {
                ActualizarKpiValues();
            }
        }

        private void ActualizarControlesPaginacion()
        {
            lblEstado.Text = $"Página {paginaActual} de {totalPaginas}";

            btnPrimero.Enabled = (paginaActual > 1);
            btnAnterior.Enabled = (paginaActual > 1);

            btnSiguiente.Enabled = (paginaActual < totalPaginas);
            btnUltimo.Enabled = (paginaActual < totalPaginas);
        }

        private void btnPrimero_Click(object sender, EventArgs e)
        {
            if (paginaActual > 1)
            {
                paginaActual = 1;
                CargarDatosPaginados();
            }
        }

        private void btnAnterior_Click(object sender, EventArgs e)
        {
            if (paginaActual > 1)
            {
                paginaActual--;
                CargarDatosPaginados();
            }
        }

        private void btnSiguiente_Click(object sender, EventArgs e)
        {
            if (paginaActual < totalPaginas)
            {
                paginaActual++;
                CargarDatosPaginados();
            }
        }

        private void btnUltimo_Click(object sender, EventArgs e)
        {
            if (paginaActual < totalPaginas)
            {
                paginaActual = totalPaginas;
                CargarDatosPaginados();
            }
        }

        private void CargarDatosPaginados()
        {
            if (listaFiltradaInventario == null || listaFiltradaInventario.Count == 0)
            {
                dataGridView2.DataSource = null;
                totalPaginas = 1;
                ActualizarControlesNavegacion();
                return;
            }

            totalPaginas = (int)Math.Ceiling((double)listaFiltradaInventario.Count / tamanoPagina);

            if (paginaActual > totalPaginas) paginaActual = totalPaginas;
            if (paginaActual < 1) paginaActual = 1;

            var datosPaginados = listaFiltradaInventario
                .Skip((paginaActual - 1) * tamanoPagina)
                .Take(tamanoPagina)
                .ToList();

            dataGridView2.DataSource = datosPaginados;
            ActualizarControlesNavegacion();
        }

        private void ActualizarControlesNavegacion()
        {
            lblEstado.Text = $"Página {paginaActual} de {totalPaginas}";

            btnPrimero.Enabled = (paginaActual > 1);
            btnAnterior.Enabled = (paginaActual > 1);

            btnSiguiente.Enabled = (paginaActual < totalPaginas);
            btnUltimo.Enabled = (paginaActual < totalPaginas);
        }
        #endregion

        private void button2_Click(object sender, EventArgs e)
        {
            try
            {
                if (dataGridView2.CurrentRow != null)
                {
                    ProductoInventario prod = (ProductoInventario)dataGridView2.CurrentRow.DataBoundItem;

                    frmEditarProducto editar = new frmEditarProducto();
                    editar.usuario = usuario;
                    editar.inventario = "INVENT";
                    editar.txtID.Text = prod.Id;
                    editar.txtProducto.Text = prod.Nombre;
                    editar.txtCompra.Text = prod.PrecioVentaMayoreo.ToString(); // Mayoreo
                    editar.txtVenta.Text = prod.PrecioVenta.ToString();         // Menudeo
                    editar.txtLimite.Text = prod.Especial.ToString();           // Precio de Compra (Especial)
                    editar.cmbCategoria.Text = prod.IVA;                        // Impuesto (labeled cmbCategoria)
                    editar.comboBox1.Text = prod.Categoria;                     // Categoria (labeled comboBox1)
                    editar.txtLimiteReal.Text = prod.Limite.ToString();         // Stock Minimo (Limite)
                    editar.txtStockMaximo.Text = prod.StockMaximo.ToString();
                    editar.txtDiasReposicion.Text = prod.DiasReposicion.ToString();
                    editar.cmbProveedor.Text = prod.ProveedorPrincipal;
                    editar.categoriaSeleccionada = prod.Categoria;
                    System.Data.DataTable dt = new System.Data.DataTable();
                    cmd = new SqlCommand("Select Id,Nombre from Unidades;", conectar);
                    SqlDataAdapter da = new SqlDataAdapter(cmd);
                    da.Fill(dt);
                    editar.cmbUnidad.DisplayMember = "Nombre";
                    editar.cmbUnidad.ValueMember = "Id";
                    editar.cmbUnidad.DataSource = dt;
                    editar.cmbUnidad.SelectedValue = prod.Unidad;
                    editar.cmbUnidad.Text = prod.Uni;
                    editar.chkEsInsumo.Checked = prod.EsInsumo;
                    editar.chkEsReceta.Checked = prod.EsReceta;
                    editar.ShowDialog();
                }
            }
            catch (Exception ex)
            {
                // Silently handle
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            if (dataGridView2.CurrentRow == null)
            {
                MessageBox.Show("Por favor, seleccione un producto para eliminar.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            ProductoInventario productoSeleccionado = (ProductoInventario)dataGridView2.CurrentRow.DataBoundItem;
            string idParaEliminar = productoSeleccionado.Id;

            try
            {
                DialogResult dialogResult = MessageBox.Show("¿Estas seguro de eliminar el producto?", "Alto!", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

                if (dialogResult == DialogResult.Yes)
                {
                    string sqlInsert = @"INSERT INTO InventarioSusp 
                (Id, Nombre, PrecioVentaMayoreo, PrecioVenta, Existencia, Limite, Categoria, Especial, IVA, Unidad, Uni) 
                VALUES 
                (@Id, @Nombre, @PrecioVentaMayoreo, @PrecioVenta, @Existencia, @Limite, @Categoria, @Especial, @IVA, @Unidad, @Uni)";

                    using (SqlCommand cmdInsert = new SqlCommand(sqlInsert, conectar))
                    {
                        cmdInsert.Parameters.AddWithValue("@Id", productoSeleccionado.Id);
                        cmdInsert.Parameters.AddWithValue("@Nombre", productoSeleccionado.Nombre);
                        cmdInsert.Parameters.AddWithValue("@PrecioVentaMayoreo", productoSeleccionado.PrecioVentaMayoreo);
                        cmdInsert.Parameters.AddWithValue("@PrecioVenta", productoSeleccionado.PrecioVenta);
                        cmdInsert.Parameters.AddWithValue("@Existencia", productoSeleccionado.Existencia);
                        cmdInsert.Parameters.AddWithValue("@Limite", productoSeleccionado.Limite);
                        cmdInsert.Parameters.AddWithValue("@Categoria", productoSeleccionado.Categoria);
                        cmdInsert.Parameters.AddWithValue("@Especial", productoSeleccionado.Especial);
                        cmdInsert.Parameters.AddWithValue("@IVA", productoSeleccionado.IVA);
                        cmdInsert.Parameters.AddWithValue("@Unidad", productoSeleccionado.Unidad);
                        cmdInsert.Parameters.AddWithValue("@Uni", productoSeleccionado.Uni);

                        cmdInsert.ExecuteNonQuery();
                    }

                    string sqlDelete = "DELETE FROM Inventario WHERE Id = @Id";
                    using (SqlCommand cmdDelete = new SqlCommand(sqlDelete, conectar))
                    {
                        cmdDelete.Parameters.AddWithValue("@Id", idParaEliminar);
                        cmdDelete.ExecuteNonQuery();
                    }

                    MessageBox.Show("PRODUCTO ELIMINADO CON EXITO", "ELIMINADO", MessageBoxButtons.OK, MessageBoxIcon.Information);

                    var itemAEliminar = listaCompletaInventario.FirstOrDefault(p => p.Id == idParaEliminar);
                    if (itemAEliminar != null)
                    {
                        listaCompletaInventario.Remove(itemAEliminar);
                        listaFiltradaInventario.Remove(itemAEliminar);
                    }

                    UpdateKpiSafe();

                    paginaActual = 1;
                    CargarDatosPaginados();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al eliminar el producto: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        private void cmbTipoFiltro_SelectedIndexChanged(object sender, EventArgs e)
        {
            AplicarFiltros();
        }
        private void AplicarFiltros()
        {
            if (listaCompletaInventario == null) return;

            var filtro = listaCompletaInventario.AsEnumerable();

            if (cmbTipoFiltro.SelectedIndex == 1) // VENTA GENERAL (Oculta insumos)
            {
                filtro = filtro.Where(p => !p.EsInsumo);
            }
            else if (cmbTipoFiltro.SelectedIndex == 2) // INSUMOS / RECETAS
            {
                filtro = filtro.Where(p => p.EsInsumo || p.EsReceta);
            }
            if (checkBox1.Checked)
            {
                filtro = filtro.Where(p => p.Categoria != null &&
                                           p.Categoria == comboBox2.Text &&
                                           p.Categoria != "ACCESORIOS");
            }

            if (!string.IsNullOrWhiteSpace(textBox1.Text))
            {
                filtro = filtro.Where(p => p.Nombre != null &&
                                           p.Nombre.IndexOf(textBox1.Text, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            if (!string.IsNullOrWhiteSpace(textBox2.Text))
            {
                filtro = filtro.Where(p => p.Id != null &&
                                           p.Id.IndexOf(textBox2.Text, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            listaFiltradaInventario = filtro.ToList();
            paginaActual = 1;
            CargarDatosPaginados();
        }

        private void textBox1_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == Convert.ToChar(Keys.Enter))
            {
                AplicarFiltros();
                e.Handled = true;
            }
        }

        private void textBox2_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == Convert.ToChar(Keys.Enter))
            {
                AplicarFiltros();
                e.Handled = true;
            }
        }

        private void comboBox2_SelectedIndexChanged(object sender, EventArgs e)
        {
            AplicarFiltros();
        }

        private void checkBox1_CheckedChanged(object sender, EventArgs e)
        {
            textBox1.Enabled = !checkBox1.Checked;
            AplicarFiltros();
        }

        private void ExportarInventarioExcel(object sender, EventArgs e)
        {
            try
            {
                DialogResult respuesta = MessageBox.Show(
                    "¿Deseas separar el inventario por Categorías en hojas distintas?\n\n" +
                    "SÍ: Crea una hoja de Excel por cada categoría.\n" +
                    "NO: Exporta todo el inventario en una sola lista continua.",
                    "Opciones de Exportación",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Question);

                if (respuesta == DialogResult.Cancel) return;

                this.Cursor = Cursors.WaitCursor;
                System.Data.DataTable dtInventario = new System.Data.DataTable();
                using (SqlConnection conn = new SqlConnection(Conexion.CadSQL))
                {
                    conn.Open();
                    // Utilizamos la misma logica de sumar el TotalIA para el excel
                    string query = "SELECT I.*, (I.Existencia + IIF(IsNull(Totales.TotalIA), 0, Totales.TotalIA)) AS ExistenciaTotal " +
                                   "FROM Inventario I " +
                                   "LEFT JOIN (SELECT IdProducto, SUM(Existencia) AS TotalIA FROM InventarioAlmacenes GROUP BY IdProducto) Totales " +
                                   "ON I.Id = Totales.IdProducto " +
                                   "ORDER BY I.Categoria, I.Nombre";
                    SqlDataAdapter da = new SqlDataAdapter(query, conn);
                    da.Fill(dtInventario);
                }

                if (dtInventario.Rows.Count == 0)
                {
                    MessageBox.Show("No hay datos para exportar.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Microsoft.Office.Interop.Excel.Application excelApp = new Microsoft.Office.Interop.Excel.Application();
                Workbook workbook = excelApp.Workbooks.Add(XlSheetType.xlWorksheet);

                while (workbook.Worksheets.Count > 1)
                {
                    ((Worksheet)workbook.Worksheets[1]).Delete();
                }

                if (respuesta == DialogResult.Yes)
                {
                    var categorias = dtInventario.AsEnumerable()
                                                 .Select(row => row["Categoria"].ToString())
                                                 .Distinct()
                                                 .ToList();

                    foreach (string categoria in categorias)
                    {
                        DataRow[] filas = dtInventario.Select($"Categoria = '{categoria.Replace("'", "''")}'");
                        if (filas.Length > 0)
                        {
                            Worksheet ws;
                            if (workbook.Worksheets.Count == 1 && ((Worksheet)workbook.Worksheets[1]).Name.Contains("Hoja"))
                                ws = (Worksheet)workbook.Worksheets[1];
                            else
                                ws = (Worksheet)workbook.Worksheets.Add(After: workbook.Worksheets[workbook.Worksheets.Count]);

                            string nombreHoja = string.IsNullOrEmpty(categoria) ? "Sin Categoria" : categoria;
                            nombreHoja = nombreHoja.Replace("/", "-").Replace("*", "").Replace("?", "").Replace("[", "").Replace("]", "").Replace(":", "");
                            if (nombreHoja.Length > 30) nombreHoja = nombreHoja.Substring(0, 30);
                            try { ws.Name = nombreHoja; } catch { }

                            VolcarDatosAExcel(ws, dtInventario.Columns, filas);
                        }
                    }
                }
                else if (respuesta == DialogResult.No)
                {
                    Worksheet ws = (Worksheet)workbook.Worksheets[1];
                    ws.Name = "Inventario Completo";

                    DataRow[] todasLasFilas = dtInventario.Select();
                    VolcarDatosAExcel(ws, dtInventario.Columns, todasLasFilas);
                }
                excelApp.Visible = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al exportar: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                this.Cursor = Cursors.Default;
            }
        }

        private void VolcarDatosAExcel(Worksheet ws, DataColumnCollection columnas, DataRow[] filas)
        {
            int colIndex = 1;
            foreach (DataColumn col in columnas)
            {
                ws.Cells[1, colIndex] = col.ColumnName;
                colIndex++;
            }

            Range headerRange = ws.Range[ws.Cells[1, 1], ws.Cells[1, columnas.Count]];
            headerRange.Font.Bold = true;
            headerRange.Interior.Color = System.Drawing.ColorTranslator.ToOle(Color.LightGray);

            if (filas.Length > 0)
            {
                object[,] datosMatriz = new object[filas.Length, columnas.Count];

                for (int r = 0; r < filas.Length; r++)
                {
                    for (int c = 0; c < columnas.Count; c++)
                    {
                        if (filas[r][c] == DBNull.Value)
                            datosMatriz[r, c] = "";
                        else
                            datosMatriz[r, c] = filas[r][c].ToString();
                    }
                }

                Range startCell = ws.Cells[2, 1];
                Range endCell = ws.Cells[1 + filas.Length, columnas.Count];
                Range writeRange = ws.Range[startCell, endCell];

                writeRange.Value2 = datosMatriz;
            }

            ws.Columns.AutoFit();
        }

        private void button6_Click(object sender, EventArgs e)
        {
            if (listaCompletaInventario == null || listaCompletaInventario.Count == 0)
            {
                MessageBox.Show("No hay datos de inventario para procesar.", "Aviso",
                                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // Calculo basado en EXISTENCIA TOTAL en todos los almacenes
            var resumen = listaCompletaInventario
                .GroupBy(p => p.Categoria)
                .Select(grupo => new ResumenCategoria
                {
                    Categoria = grupo.Key,
                    TotalExistencia = grupo.Sum(p => p.ExistenciaTotal),
                    TotalVenta = grupo.Sum(p => p.ExistenciaTotal * p.PrecioVenta),
                    TotalInversion = grupo.Sum(p => p.ExistenciaTotal * p.Especial),
                    Utilidad = grupo.Sum(p => (p.ExistenciaTotal * p.PrecioVenta) - (p.ExistenciaTotal * p.Especial))
                })
                .OrderBy(r => r.Categoria)
                .ToList();
            frmDatos formularioResumen = new frmDatos(resumen);
            formularioResumen.ShowDialog();
        }

        private void button7_Click(object sender, EventArgs e)
        {
            try
            {
                if (dataGridView2.CurrentRow != null)
                {
                    ProductoInventario prod = (ProductoInventario)dataGridView2.CurrentRow.DataBoundItem;
                    frmKardex kar = new frmKardex();
                    kar.lblProducto.Text = prod.Nombre;
                    kar.idProducto = prod.Id;
                    kar.ShowDialog();
                }
            }
            catch (Exception)
            {
                // Unhandled
            }
        }

        private void button8_Click(object sender, EventArgs e)
        {
            frmPolizas comp = new frmPolizas();
            comp.usuario = usuario;
            comp.ShowDialog();
        }

        private void button4_Click_1(object sender, EventArgs e)
        {
            frmGastos gas = new frmGastos();
            gas.ShowDialog();
        }

        private void button9_Click(object sender, EventArgs e)
        {
            if (listaFiltradaInventario == null) return;

            foreach (var prod in listaFiltradaInventario)
            {
                // Si guardamos, guardamos la principal. Modificar stock de almacenes debe ser via traspasos
                cmd = new SqlCommand("UPDATE Inventario SET Existencia = @existencia WHERE Id = @id;", conectar);
                cmd.Parameters.AddWithValue("@existencia", prod.Existencia.ToString());
                cmd.Parameters.AddWithValue("@id", prod.Id);
                cmd.ExecuteNonQuery();
            }
            MessageBox.Show("Se han guardado los cambios correctamente!", "Inventario", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void button10_Click(object sender, EventArgs e)
        {
            frmUnidades UN = new frmUnidades();
            UN.ShowDialog();
        }

        private void button11_Click(object sender, EventArgs e)
        {
            frmCategorias es = new frmCategorias();
            es.ShowDialog();
        }
        private void button20_Click(object sender, EventArgs e)
        {
            frmGruposCategorias es = new frmGruposCategorias();
            es.ShowDialog();
        }

        private void button12_Click(object sender, EventArgs e)
        {
            frmSuspendidos susp = new frmSuspendidos();
            susp.ShowDialog();
        }

        private void button15_Click(object sender, EventArgs e)
        {
            if (listaFiltradaInventario == null) return;

            Microsoft.Office.Interop.Excel.Application xla = new Microsoft.Office.Interop.Excel.Application();
            Workbook wb = xla.Workbooks.Add(XlSheetType.xlWorksheet);
            Worksheet ws = (Worksheet)xla.ActiveSheet;

            xla.Visible = true;

            ws.Cells[1, 1] = "ID";
            ws.Cells[1, 2] = "Nombre";
            ws.Cells[1, 3] = "Stock Ventas";
            ws.Cells[1, 4] = "Stock Total";
            ws.Cells[1, 5] = "Limite";
            ws.Cells[1, 6] = "Fecha: " + (DateTime.Now.ToShortDateString() + " " + DateTime.Now.ToShortTimeString());
            int cont = 1;

            foreach (var prod in listaFiltradaInventario)
            {
                if (prod.ExistenciaTotal <= prod.Limite)
                {
                    cont++;
                    ws.Cells[cont, 1] = prod.Id;
                    ws.Cells[cont, 2] = prod.Nombre;
                    ws.Cells[cont, 3] = prod.Existencia.ToString();
                    ws.Cells[cont, 4] = prod.ExistenciaTotal.ToString();
                    ws.Cells[cont, 5] = prod.Limite.ToString();
                }
            }
        }

        private void button13_Click(object sender, EventArgs e)
        {
            DialogResult dialogResult = MessageBox.Show(
                "¿Desea imprimir un reporte para capturar el inventario fisico?",
                "Alto!",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (dialogResult == DialogResult.Yes)
            {
                this.Cursor = Cursors.WaitCursor;

                try
                {
                    Microsoft.Office.Interop.Excel.Application xla = new Microsoft.Office.Interop.Excel.Application();
                    Workbook wb = xla.Workbooks.Add(XlSheetType.xlWorksheet);
                    Worksheet ws = (Worksheet)xla.ActiveSheet;

                    // Encabezados
                    ws.Cells[1, 1] = "ID";
                    ws.Cells[1, 2] = "Nombre";
                    ws.Cells[1, 3] = "Existen";
                    ws.Cells[1, 4] = "Fisico";
                    ws.Range["A1", "D1"].Font.Bold = true;

                    // Forzar TODA la columna A (ID) como formato TEXTO antes de insertar los datos
                    // Así Excel respetará los ceros a la izquierda (ej. "061" no se convertirá en 61)
                    ws.Columns[1].NumberFormat = "@";

                    int cont = 1;

                    if (listaCompletaInventario != null)
                    {
                        foreach (var producto in listaCompletaInventario)
                        {
                            cont++;
                            // Anteponer un apóstrofe (') garantiza además que OLEDB lo lea siempre como texto
                            ws.Cells[cont, 1] = "'" + producto.Id;
                            ws.Cells[cont, 2] = producto.Nombre;
                            ws.Cells[cont, 3] = producto.ExistenciaTotal.ToString();
                        }
                    }

                    ws.Columns.AutoFit();
                    xla.Visible = true;

                    frmInventariosFisicos fis = new frmInventariosFisicos();
                    fis.ShowDialog();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error al generar el reporte de Excel: " + ex.Message,
                                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    this.Cursor = Cursors.Default;
                }
            }
            else
            {
                frmInventariosFisicos fis = new frmInventariosFisicos();
                fis.ShowDialog();
            }
        }

        private void button14_Click(object sender, EventArgs e)
        {
            if (listaFiltradaInventario == null) return;

            Microsoft.Office.Interop.Excel.Application xla = new Microsoft.Office.Interop.Excel.Application();
            Workbook wb = xla.Workbooks.Add(XlSheetType.xlWorksheet);
            Worksheet ws = (Worksheet)xla.ActiveSheet;

            xla.Visible = true;
            Microsoft.Office.Interop.Excel.Range formatRange;
            formatRange = ws.get_Range("A:A", System.Type.Missing);
            formatRange.NumberFormat = "####";
            formatRange.EntireColumn.ColumnWidth = 17;

            formatRange = ws.get_Range("B:B", System.Type.Missing);
            formatRange.EntireColumn.ColumnWidth = 30;

            formatRange = ws.get_Range("a1", "k1"); // Expandir una celda más a la derecha
            formatRange.Interior.Color = System.Drawing.ColorTranslator.ToOle(System.Drawing.Color.Yellow);
            formatRange.EntireRow.Font.Bold = true;

            ws.Cells[1, 1] = "ID";
            ws.Cells[1, 2] = "Nombre";
            ws.Cells[1, 3] = "Precio de Venta";
            ws.Cells[1, 4] = "Stock Ventas";
            ws.Cells[1, 5] = "Stock Total";
            ws.Cells[1, 6] = "Limite";
            ws.Cells[1, 7] = "Categoria";
            ws.Cells[1, 8] = "Precio de compra";
            ws.Cells[1, 9] = "Unidad";
            ws.Cells[1, 10] = "Fecha: " + (DateTime.Now.ToShortDateString() + " " + DateTime.Now.ToShortTimeString());
            int cont = 1;

            foreach (var prod in listaFiltradaInventario)
            {
                if (prod.ExistenciaTotal <= prod.Limite)
                {
                    cont++;
                    ws.Cells[cont, 1] = prod.Id;
                    ws.Cells[cont, 2] = prod.Nombre;
                    ws.Cells[cont, 3] = prod.PrecioVenta.ToString();
                    ws.Cells[cont, 4] = prod.Existencia.ToString();
                    ws.Cells[cont, 5] = prod.ExistenciaTotal.ToString();
                    ws.Cells[cont, 6] = prod.Limite.ToString();
                    ws.Cells[cont, 7] = prod.Categoria;
                    ws.Cells[cont, 8] = prod.Especial.ToString();
                    ws.Cells[cont, 9] = prod.Uni;
                }
            }
        }


        private void button17_Click(object sender, EventArgs e)
        {
            frmCompras2 COM = new frmCompras2();
            COM.ShowDialog();
        }

        private void dataGridView2_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (dataGridView2.Columns[e.ColumnIndex].Name == "PrecioVenta" ||
              dataGridView2.Columns[e.ColumnIndex].Name == "PrecioVentaMayoreo" ||
              dataGridView2.Columns[e.ColumnIndex].Name == "Especial")
            {
                if (e.Value != null && decimal.TryParse(e.Value.ToString(), out decimal value))
                {
                    e.Value = value.ToString("C2");
                    e.FormattingApplied = true;
                }
            }
            else if (dataGridView2.Columns[e.ColumnIndex].Name == "EstadoInventario")
            {
                if (e.Value != null)
                {
                    string val = e.Value.ToString();
                    if (val == "COMPRAR")
                    {
                        e.CellStyle.ForeColor = Color.FromArgb(231, 76, 60);
                        e.CellStyle.SelectionForeColor = Color.FromArgb(231, 76, 60);
                    }
                    else if (val == "SOBRESTOCK")
                    {
                        e.CellStyle.ForeColor = Color.FromArgb(230, 126, 34);
                        e.CellStyle.SelectionForeColor = Color.FromArgb(230, 126, 34);
                    }
                    else if (val == "NORMAL")
                    {
                        e.CellStyle.ForeColor = Color.FromArgb(46, 204, 113);
                        e.CellStyle.SelectionForeColor = Color.FromArgb(46, 204, 113);
                    }
                }
            }
            else if (dataGridView2.Columns[e.ColumnIndex].Name == "NivelRotacion")
            {
                if (e.Value != null)
                {
                    string val = e.Value.ToString();
                    if (val == "ALTA ROTACIÓN")
                    {
                        e.CellStyle.ForeColor = Color.FromArgb(46, 204, 113);
                        e.CellStyle.SelectionForeColor = Color.FromArgb(46, 204, 113);
                    }
                    else if (val == "MEDIA")
                    {
                        e.CellStyle.ForeColor = Color.FromArgb(241, 196, 15);
                        e.CellStyle.SelectionForeColor = Color.FromArgb(241, 196, 15);
                    }
                    else if (val == "BAJA")
                    {
                        e.CellStyle.ForeColor = Color.FromArgb(231, 76, 60);
                        e.CellStyle.SelectionForeColor = Color.FromArgb(231, 76, 60);
                    }
                }
            }
        }

        private void button18_Click(object sender, EventArgs e)
        {
            frmTarjeta formularioSecundario = new frmTarjeta();
            formularioSecundario.ShowDialog();
        }

        private async void frmInventario_Shown(object sender, EventArgs e)
        {
            // Lógica actual
            ActualizarTamanoPagina();

            if (tamanoPagina <= 0)
            {
                tamanoPagina = 20;
            }

            if (listaFiltradaInventario != null &&
                listaFiltradaInventario.Count > 0 &&
                tamanoPagina > 0)
            {
                totalPaginas = (int)Math.Ceiling(
                    (double)listaFiltradaInventario.Count / tamanoPagina);
            }
            else
            {
                totalPaginas = 1;
            }

            // Mostrar la pantalla inmediatamente
            CargarPagina();

            // Cargar dashboard analítico en segundo plano
            if (Sesion.TienePermiso("VER_ANALITICO_INVENTARIO"))
            {
                await Task.Run(() =>
                {
                    CargarVentasDinamicas(listaCompletaInventario);
                });

                // Ya estamos de regreso en el hilo UI
                ActualizarKpiValues();

                AjustarDisenoAnalitico();
            }
        }
        private void ActualizarTamanoPagina()
        {
            int altoFila = dataGridView2.RowTemplate.Height;
            if (altoFila <= 0) { return; }

            int altoDisponible = dataGridView2.ClientSize.Height;

            if (dataGridView2.ColumnHeadersVisible)
            {
                altoDisponible = altoDisponible - dataGridView2.ColumnHeadersHeight;
            }

            int nuevoTamano = altoDisponible / altoFila;

            if (nuevoTamano > 0)
            {
                tamanoPagina = nuevoTamano;
            }
        }

        private void CargarVentasDinamicas(List<ProductoInventario> productos)
        {
            if (productos == null || productos.Count == 0) return;

            foreach (var p in productos)
            {
                p.VentasMes = 0;
                p.VentasAnio = 0;
            }

            try
            {
                string query = @"
                    SELECT IdProducto, 
                           SUM(IIF(MONTH(Fecha) = MONTH(GETDATE()) AND YEAR(Fecha) = YEAR(GETDATE()), CantidadDouble, 0)) AS VentasMes, 
                           SUM(IIF(YEAR(Fecha) = YEAR(GETDATE()), CantidadDouble, 0)) AS VentasAnio
                    FROM (
                      SELECT IdProducto, Cantidad AS CantidadDouble, Fecha FROM VentasContado WHERE FolioVenta IN (SELECT Folio FROM Ventas WHERE Estatus <> 'CANCELADO')
                      UNION ALL
                      SELECT IdProducto, Cantidad AS CantidadDouble, Fecha FROM VentasCredito WHERE FolioVenta IN (SELECT Folio FROM Ventas2 WHERE Estatus <> 'CANCELADO')
                      UNION ALL
                      SELECT IdProducto, ISNULL(TRY_CAST(REPLACE(ISNULL(Cantidad,''),'$','') AS FLOAT), 0) AS CantidadDouble, Fecha FROM VentasApartados WHERE Estatus <> 'CANCELADO'
                    ) AS Combined
                    GROUP BY IdProducto
                ";

                bool wasClosed = (conectar.State == ConnectionState.Closed);
                if (wasClosed) conectar.Open();

                using (SqlCommand cmdSales = new SqlCommand(query, conectar))
                {
                    using (SqlDataReader reader = cmdSales.ExecuteReader())
                    {
                        var tempDict = new Dictionary<string, (double mes, double anio)>(StringComparer.OrdinalIgnoreCase);

                        while (reader.Read())
                        {
                            string idProd = reader["IdProducto"] == DBNull.Value ? "" : reader["IdProducto"].ToString().Trim();
                            if (string.IsNullOrEmpty(idProd)) continue;

                            double vMes = reader["VentasMes"] == DBNull.Value ? 0.0 : Convert.ToDouble(reader["VentasMes"]);
                            double vAnio = reader["VentasAnio"] == DBNull.Value ? 0.0 : Convert.ToDouble(reader["VentasAnio"]);

                            tempDict[idProd] = (vMes, vAnio);
                        }

                        foreach (var p in productos)
                        {
                            if (p.Id != null && tempDict.TryGetValue(p.Id.Trim(), out var sales))
                            {
                                p.VentasMes = sales.mes;
                                p.VentasAnio = sales.anio;
                            }
                        }
                    }
                }

                if (wasClosed) conectar.Close();
            }
            catch (Exception)
            {
                // Silently handle
            }
        }

        private void ActualizarKpiValues()
        {
            if (listaCompletaInventario == null || !Sesion.TienePermiso("VER_ANALITICO_INVENTARIO")) return;

            int totalArticulos = listaCompletaInventario.Count;
            int totalInsumos = listaCompletaInventario.Count(p => p.EsInsumo);
            int totalRecetas = listaCompletaInventario.Count(p => p.EsReceta);
            // Usando ExistenciaTotal
            decimal totalStock = listaCompletaInventario.Sum(p => p.ExistenciaTotal);
            int totalCategorias = listaCompletaInventario.Select(p => p.Categoria).Distinct().Count();

            if (lblKpiArticulos != null) lblKpiArticulos.Text = totalArticulos.ToString();
            if (lblKpiInsumos != null) lblKpiInsumos.Text = totalInsumos.ToString();
            if (lblKpiRecetas != null) lblKpiRecetas.Text = totalRecetas.ToString();
            if (lblKpiStock != null) lblKpiStock.Text = totalStock.ToString("N0");
            if (lblKpiCategorias != null) lblKpiCategorias.Text = totalCategorias.ToString();

            // Usando ExistenciaTotal
            decimal inversion = listaCompletaInventario.Sum(p => p.ExistenciaTotal * p.Especial);
            if (lblKpiInversion != null) lblKpiInversion.Text = inversion.ToString("C2");
            if (lblFinancieroInversion != null) lblFinancieroInversion.Text = "Inversión: " + inversion.ToString("C2");

            // Usando ExistenciaTotal
            decimal ventaPotencial = listaCompletaInventario.Sum(p => p.ExistenciaTotal * p.PrecioVenta);
            if (lblKpiVentaPotencial != null) lblKpiVentaPotencial.Text = ventaPotencial.ToString("C2");
            if (lblFinancieroVenta != null) lblFinancieroVenta.Text = "Venta Potencial: " + ventaPotencial.ToString("C2");

            // Usando ExistenciaTotal
            decimal ganancia = listaCompletaInventario.Sum(p => (p.PrecioVenta - p.Especial) * p.ExistenciaTotal);
            if (lblKpiUtilidad != null) lblKpiUtilidad.Text = ganancia.ToString("C2");
            if (lblFinancieroUtilidad != null) lblFinancieroUtilidad.Text = "Utilidad Esperada: " + ganancia.ToString("C2");

            double margen = inversion > 0 ? (double)(ganancia / inversion) * 100 : 0.0;
            if (lblKpiMargen != null) lblKpiMargen.Text = margen.ToString("F1") + "%";
            if (lblFinancieroMargen != null) lblFinancieroMargen.Text = "Margen Promedio: " + margen.ToString("F2") + "%";

            // Usando ExistenciaTotal
            int stockCriticosCount = listaCompletaInventario.Count(p => p.ExistenciaTotal <= p.Limite);
            if (lblKpiStockCritico != null)
            {
                lblKpiStockCritico.Text = stockCriticosCount.ToString();
                if (stockCriticosCount == 0) lblKpiStockCritico.ForeColor = Color.FromArgb(46, 204, 113);
                else if (stockCriticosCount <= 10) lblKpiStockCritico.ForeColor = Color.FromArgb(241, 196, 15);
                else lblKpiStockCritico.ForeColor = Color.FromArgb(231, 76, 60);
            }
            if (lblRiesgoCriticos != null) lblRiesgoCriticos.Text = "Stock Crítico: " + stockCriticosCount + " Prod.";

            // Usando ExistenciaTotal
            decimal capitalInmovilizado = listaCompletaInventario
                .Where(p => p.NivelRotacion == "BAJA")
                .Sum(p => p.ExistenciaTotal * p.Especial);
            if (lblKpiCapitalInmovilizado != null) lblKpiCapitalInmovilizado.Text = capitalInmovilizado.ToString("C2");
            if (lblFinancieroInmovilizado != null) lblFinancieroInmovilizado.Text = "Capital Inmovilizado: " + capitalInmovilizado.ToString("C2");

            // Usando ExistenciaTotal
            int sobrestockCount = listaCompletaInventario.Count(p => p.StockMaximo > 0 && p.ExistenciaTotal > (decimal)p.StockMaximo);
            if (lblRiesgoSobrestock != null) lblRiesgoSobrestock.Text = "Sobrestock: " + sobrestockCount + " Prod.";

            int bajaRotacionCount = listaCompletaInventario.Count(p => p.NivelRotacion == "BAJA");
            if (lblRiesgoRotacion != null) lblRiesgoRotacion.Text = "Baja Rotación: " + bajaRotacionCount + " Prod.";

            // Usando ExistenciaTotal
            int reposicionProxCount = listaCompletaInventario.Count(p =>
                p.ExistenciaTotal > p.Limite &&
                p.VentasMes > 0 &&
                p.DiasReposicion > 0 &&
                ((double)p.ExistenciaTotal / (p.VentasMes / 30.0)) <= p.DiasReposicion
            );
            if (lblRiesgoReposicion != null) lblRiesgoReposicion.Text = "Reposición Próx.: " + reposicionProxCount + " Prod.";
        }

        private void DataGridView2_DataBindingComplete(object sender, System.Windows.Forms.DataGridViewBindingCompleteEventArgs e)
        {
            if (dataGridView2.Columns.Count > 0)
            {
                dataGridView2.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.None;

                if (dataGridView2.Columns.Contains("Id"))
                {
                    dataGridView2.Columns["Id"].Visible = true;
                    dataGridView2.Columns["Id"].DisplayIndex = 0;
                }
                if (dataGridView2.Columns.Contains("Nombre"))
                {
                    dataGridView2.Columns["Nombre"].Visible = true;
                    dataGridView2.Columns["Nombre"].DisplayIndex = 1;
                    dataGridView2.Columns["Nombre"].MinimumWidth = 250;
                }

                foreach (System.Windows.Forms.DataGridViewColumn col in dataGridView2.Columns)
                {
                    if (col.Name == "Activo")
                    {
                        col.Visible = false;
                        continue;
                    }

                    col.HeaderCell.Style.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleCenter;

                    if (col.Name == "PrecioVenta" || col.Name == "PrecioVentaMayoreo" || col.Name == "Especial" || col.Name == "StockMaximo")
                    {
                        col.DefaultCellStyle.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleRight;
                        col.AutoSizeMode = System.Windows.Forms.DataGridViewAutoSizeColumnMode.AllCells;
                    }
                    // Agregada ExistenciaTotal en los estilos numéricos
                    else if (col.Name == "Existencia" || col.Name == "ExistenciaTotal" || col.Name == "Limite" || col.Name == "DiasReposicion" || col.Name == "VentasMes" || col.Name == "VentasAnio")
                    {
                        col.DefaultCellStyle.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleRight;
                        col.AutoSizeMode = System.Windows.Forms.DataGridViewAutoSizeColumnMode.AllCells;
                    }
                    else if (col.Name == "Id" || col.Name == "EstadoInventario" || col.Name == "NivelRotacion" || col.Name == "FechaUltimaCompra" || col.Name == "FechaUltimaVenta")
                    {
                        col.DefaultCellStyle.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleCenter;
                        col.AutoSizeMode = System.Windows.Forms.DataGridViewAutoSizeColumnMode.AllCells;
                    }
                    else if (col.Name == "Nombre")
                    {
                        col.DefaultCellStyle.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft;
                        col.AutoSizeMode = System.Windows.Forms.DataGridViewAutoSizeColumnMode.Fill;
                    }
                    else
                    {
                        col.DefaultCellStyle.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft;
                        col.AutoSizeMode = System.Windows.Forms.DataGridViewAutoSizeColumnMode.AllCells;
                    }

                    switch (col.Name)
                    {
                        case "Id": col.HeaderText = "ID/Código"; break;
                        case "Nombre": col.HeaderText = "Descripción del Producto"; break;
                        case "PrecioVentaMayoreo": col.HeaderText = "Precio Mayoreo"; break;
                        case "PrecioVenta": col.HeaderText = "Precio Público"; break;
                        case "Existencia": col.HeaderText = "Stock Ventas"; break;
                        case "ExistenciaTotal":
                            col.HeaderText = "Stock Total";
                            col.DefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
                            break;
                        case "Limite": col.HeaderText = "Mínimo/Límite"; break;
                        case "Categoria": col.HeaderText = "Categoría"; break;
                        case "Especial": col.HeaderText = "Precio Compra"; break;
                        case "IVA": col.HeaderText = "Impuesto"; break;
                        case "Unidad": col.HeaderText = "Unidad Medida"; break;
                        case "Uni": col.HeaderText = "Abrev."; break;
                        case "ProveedorPrincipal": col.HeaderText = "Proveedor Principal"; break;
                        case "FechaUltimaCompra": col.HeaderText = "Última Compra"; break;
                        case "FechaUltimaVenta": col.HeaderText = "Última Venta"; break;
                        case "StockMaximo": col.HeaderText = "Stock Máximo"; break;
                        case "DiasReposicion": col.HeaderText = "Días Reposición"; break;
                        case "EstadoInventario": col.HeaderText = "Estado Inventario"; break;
                        case "NivelRotacion": col.HeaderText = "Nivel Rotación"; break;
                    }
                }
            }
        }

        private void EstilizarBotonPaginador(System.Windows.Forms.Button btn)
        {
            btn.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btn.Font = new System.Drawing.Font("Segoe UI Semibold", 9.5F, System.Drawing.FontStyle.Bold);
            btn.FlatAppearance.BorderSize = 1;
            btn.Cursor = System.Windows.Forms.Cursors.Hand;
            btn.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;

            System.EventHandler enabledHandler = null;
            enabledHandler = (s, e) =>
            {
                if (btn.Enabled)
                {
                    btn.BackColor = System.Drawing.Color.FromArgb(45, 45, 45);
                    btn.ForeColor = System.Drawing.Color.White;
                    btn.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(70, 70, 70);
                    btn.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(60, 60, 60);
                    btn.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(30, 30, 30);
                }
                else
                {
                    btn.BackColor = System.Drawing.Color.FromArgb(25, 25, 25);
                    btn.ForeColor = System.Drawing.Color.FromArgb(80, 80, 80);
                    btn.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(40, 40, 40);
                    btn.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(25, 25, 25);
                    btn.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(25, 25, 25);
                }
            };

            btn.EnabledChanged += enabledHandler;
            enabledHandler(btn, EventArgs.Empty);
        }

        private void btnAlmacenes_Click(object sender, EventArgs e)
        {
            frmAlmacenes almacenes = new frmAlmacenes();
            almacenes.ShowDialog();
        }

        private async Task CargarDashboardAsync()
        {
            lblKpiArticulos.Text = "Cargando...";
            lblKpiStock.Text = "Cargando...";

            await Task.Run(() =>
            {
                CargarVentasDinamicas(listaCompletaInventario);
            });

            ActualizarKpiValues();
        }
        private void btnRecetas_Click(object sender, EventArgs e)
        {
            if (dataGridView2.CurrentRow != null)
            {
                ProductoInventario prod = (ProductoInventario)dataGridView2.CurrentRow.DataBoundItem;

                // Abrir el gestor de recetas pasando el ID y Nombre del pan seleccionado
                frmRecetas frm = new frmRecetas(prod.Id, prod.Nombre);
                frm.ShowDialog();

                // Opcional: Recargar pantalla al cerrar por si cambió algún costo teórico
                CargarPagina();
            }
            else
            {
                MessageBox.Show("Por favor, seleccione un producto final para gestionar su receta.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        private void btnProduccion_Click(object sender, EventArgs e)
        {
            using (frmHistorialProduccion frm = new frmHistorialProduccion())
            {
                if (dataGridView2.CurrentRow != null && dataGridView2.CurrentRow.DataBoundItem is ProductoInventario prod)
                {
                    if (prod.EsReceta)
                    {
                        frm.IdProductoSeleccionado = prod.Nombre;
                    }
                }
                frm.ShowDialog();
                CargarPagina();
            }
        }
        private void button16_Click(object sender, EventArgs e)
        {
            DialogResult result = MessageBox.Show(
                "¿Deseas generar y abrir la plantilla de Excel para la Captura Inicial?",
                "Plantilla de Captura Inicial",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question);

            if (result == DialogResult.Cancel)
            {
                return;
            }

            if (result == DialogResult.Yes)
            {
                GenerarPlantillaExcelCaptura();
            }

            // Abrir la ventana de Captura Inicial
            frmCapturaInicial cap = new frmCapturaInicial();
            cap.ShowDialog();
            this.Close();
        }

        private void GenerarPlantillaExcelCaptura()
        {
            try
            {
                this.Cursor = Cursors.WaitCursor;

                var excelApp = new Microsoft.Office.Interop.Excel.Application();
                Workbook wb = excelApp.Workbooks.Add(XlSheetType.xlWorksheet);
                Worksheet ws = (Worksheet)wb.ActiveSheet;

                ws.Name = "Hoja1"; // Nombre exacto para el SELECT de OleDb

                // 1. Encabezados
                string[] encabezados = new string[]
                {
            "Id",
            "Nombre",
            "PrecioVentaMayoreo",
            "PrecioVenta",
            "Existencia",
            "Limite",
            "Categoria",
            "PrecioCompra",
            "IVA",
            "Unidad",
            "ManejaInventario"
                };

                for (int i = 0; i < encabezados.Length; i++)
                {
                    ws.Cells[1, i + 1] = encabezados[i];
                }

                // Estilo de encabezados
                Range headerRange = ws.Range[ws.Cells[1, 1], ws.Cells[1, encabezados.Length]];
                headerRange.Font.Bold = true;
                headerRange.Interior.Color = System.Drawing.ColorTranslator.ToOle(System.Drawing.Color.FromArgb(41, 128, 185));
                headerRange.Font.Color = System.Drawing.ColorTranslator.ToOle(System.Drawing.Color.White);

                // 2. Formato de Texto en Columna 'Id' (A:A) para no perder ceros
                Range idColumn = ws.Range["A:A"];
                idColumn.NumberFormat = "@";

                // 3. Fila de Registro de Ejemplo (Fila 2)
                ws.Cells[2, 1] = "PROD001";                             // Id
                ws.Cells[2, 2] = "PRODUCTO DE EJEMPLO";                  // Nombre
                ws.Cells[2, 3] = 85.00;                                 // PrecioVentaMayoreo
                ws.Cells[2, 4] = 100.00;                                // PrecioVenta
                ws.Cells[2, 5] = 10;                                    // Existencia
                ws.Cells[2, 6] = 2;                                     // Limite
                ws.Cells[2, 7] = "GENERAL";                             // Categoria
                ws.Cells[2, 8] = 60.00;                                 // PrecioCompra (Especial)
                ws.Cells[2, 9] = true;                                  // IVA
                ws.Cells[2, 10] = "PIEZA";                              // Unidad
                ws.Cells[2, 11] = true;                                 // ManejaInventario

                // 4. Validación de datos tipo Selector Booleano (TRUE/FALSE) para IVA (I) y ManejaInventario (K)
                // Se aplica desde la fila 2 hasta la 500 para permitir agregar productos rápidamente
                string rangoBooleano = "VERDADERO, FALSO"; // O "TRUE, FALSE" segun idioma local de Excel

                Range rangoIVA = ws.Range["I2:I500"];
                rangoIVA.Validation.Delete();
                rangoIVA.Validation.Add(
                    XlDVType.xlValidateList,
                    XlDVAlertStyle.xlValidAlertStop,
                    XlFormatConditionOperator.xlBetween,
                    rangoBooleano,
                    Type.Missing
                );

                Range rangoManejaInv = ws.Range["K2:K500"];
                rangoManejaInv.Validation.Delete();
                rangoManejaInv.Validation.Add(
                    XlDVType.xlValidateList,
                    XlDVAlertStyle.xlValidAlertStop,
                    XlFormatConditionOperator.xlBetween,
                    rangoBooleano,
                    Type.Missing
                );

                // Formatos visuales adicionales
                ws.Range["C2:D500"].NumberFormat = "$#,##0.00"; // Moneda
                ws.Range["H2:H500"].NumberFormat = "$#,##0.00"; // Moneda
                ws.Range["E2:F500"].NumberFormat = "0";          // Cantidades entero

                ws.Columns.AutoFit();
                excelApp.Visible = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ocurrió un error al generar la plantilla de Excel: " + ex.Message,
                                "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                this.Cursor = Cursors.Default;
            }
        }
    }
}
