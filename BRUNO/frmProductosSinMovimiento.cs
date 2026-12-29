using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;

namespace JaegerSoft
{
    public partial class frmProductosSinMovimiento : frmBase
    {
        public String usuario = "";
        private bool cargando = false;

        public frmProductosSinMovimiento()
        {
            InitializeComponent();
        }

        private void frmProductosSinMovimiento_Load(object sender, EventArgs e)
        {
            EstilizarComboBox(cmbDias);
            EstilizarComboBox(cmbCategoria);
            EstilizarCheckBox(chkIncluirSinVenta);
            EstilizarBotonPrimario(btnBuscar);
            EstilizarDataGridView(dgvProductos);

            cargando = true;
            cmbDias.Items.Clear();
            cmbDias.Items.Add("30");
            cmbDias.Items.Add("60");
            cmbDias.Items.Add("90");
            cmbDias.SelectedIndex = 0;

            CargarCategorias();
            cargando = false;
            CargarDatos();
        }

        private void CargarCategorias()
        {
            try
            {
                using (SqlConnection conectar = new SqlConnection(Conexion.CadSQL))
                {
                    conectar.Open();
                    string queryCat = "SELECT DISTINCT Categoria FROM Inventario WHERE Categoria IS NOT NULL AND Categoria <> '' ORDER BY Categoria";
                    using (SqlCommand cmd = new SqlCommand(queryCat, conectar))
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        cmbCategoria.Items.Clear();
                        cmbCategoria.Items.Add("TODAS");
                        while (reader.Read())
                        {
                            cmbCategoria.Items.Add(reader["Categoria"].ToString());
                        }
                    }
                }

                if (cmbCategoria.Items.Count > 0)
                {
                    cmbCategoria.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al cargar categorías: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void CargarDatos()
        {
            if (cmbDias.SelectedItem == null) return;

            int dias;
            if (!int.TryParse(cmbDias.SelectedItem.ToString(), out dias) || dias <= 0)
            {
                MessageBox.Show("Selecciona una cantidad de días válida.", "Atención", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                string query = @"SELECT I.Id, I.Nombre, I.Categoria, I.Unidad,
                                        I.Existencia, I.PrecioVenta, I.PrecioVentaMayoreo,
                                        I.FechaUltimaVenta, I.FechaUltimaCompra,
                                        DATEDIFF(DAY, I.FechaUltimaVenta, GETDATE()) AS DiasSinVenta,
                                        (ISNULL(I.Existencia, 0) * ISNULL(I.PrecioVenta, 0)) AS ValorInventario
                                 FROM Inventario I
                                 WHERE ISNULL(I.ManejaInventario, 0) = 1
                                   AND ISNULL(I.Existencia, 0) > 0
                                   AND (
                                        (I.FechaUltimaVenta IS NOT NULL AND DATEDIFF(DAY, I.FechaUltimaVenta, GETDATE()) >= @dias)
                                        OR (I.FechaUltimaVenta IS NULL AND @incluirSinVenta = 1)
                                   )";

                if (!string.IsNullOrEmpty(cmbCategoria.Text) && cmbCategoria.Text != "TODAS")
                {
                    query += " AND I.Categoria = @categoria";
                }

                query += " ORDER BY I.FechaUltimaVenta ASC, ValorInventario DESC";

                DataTable dt = new DataTable();
                using (SqlConnection conectar = new SqlConnection(Conexion.CadSQL))
                {
                    conectar.Open();
                    using (SqlCommand cmd = new SqlCommand(query, conectar))
                    {
                        cmd.Parameters.AddWithValue("@dias", dias);
                        cmd.Parameters.AddWithValue("@incluirSinVenta", chkIncluirSinVenta.Checked ? 1 : 0);
                        if (!string.IsNullOrEmpty(cmbCategoria.Text) && cmbCategoria.Text != "TODAS")
                        {
                            cmd.Parameters.AddWithValue("@categoria", cmbCategoria.Text);
                        }

                        using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                        {
                            da.Fill(dt);
                        }
                    }
                }

                dgvProductos.DataSource = dt;
                ConfigurarColumnas();
                ActualizarResumen(dt, dias);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al consultar productos sin movimiento: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ConfigurarColumnas()
        {
            dgvProductos.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvProductos.AllowUserToAddRows = false;
            dgvProductos.AllowUserToDeleteRows = false;
            dgvProductos.ReadOnly = true;

            ConfigurarColumna("Id", "Código", 9);
            ConfigurarColumna("Nombre", "Producto", 26);
            ConfigurarColumna("Categoria", "Categoría", 14);
            ConfigurarColumna("Unidad", "Unidad", 8);
            ConfigurarColumna("Existencia", "Existencia", 9);
            ConfigurarColumna("PrecioVenta", "Precio Venta", 10);
            ConfigurarColumna("PrecioVentaMayoreo", "Precio Mayoreo", 10);
            ConfigurarColumna("FechaUltimaVenta", "Última Venta", 11);
            ConfigurarColumna("FechaUltimaCompra", "Última Compra", 11);
            ConfigurarColumna("DiasSinVenta", "Días Sin Venta", 9);
            ConfigurarColumna("ValorInventario", "Valor Inventario", 12);

            if (dgvProductos.Columns["Existencia"] != null)
                dgvProductos.Columns["Existencia"].DefaultCellStyle.Format = "N2";
            if (dgvProductos.Columns["PrecioVenta"] != null)
                dgvProductos.Columns["PrecioVenta"].DefaultCellStyle.Format = "C2";
            if (dgvProductos.Columns["PrecioVentaMayoreo"] != null)
                dgvProductos.Columns["PrecioVentaMayoreo"].DefaultCellStyle.Format = "C2";
            if (dgvProductos.Columns["ValorInventario"] != null)
                dgvProductos.Columns["ValorInventario"].DefaultCellStyle.Format = "C2";
        }

        private void ConfigurarColumna(string nombre, string encabezado, int peso)
        {
            DataGridViewColumn col = dgvProductos.Columns[nombre];
            if (col == null) return;
            col.HeaderText = encabezado;
            col.FillWeight = peso;
            col.MinimumWidth = 70;
        }

        private void ActualizarResumen(DataTable dt, int dias)
        {
            int cantidad = dt.Rows.Count;
            decimal valorInmovilizado = 0;
            foreach (DataRow row in dt.Rows)
            {
                if (row["ValorInventario"] != DBNull.Value)
                    valorInmovilizado += Convert.ToDecimal(row["ValorInventario"]);
            }

            lblResumen.Text = string.Format(
                "{0} producto(s) sin venta en los últimos {1} días  •  Valor inmovilizado: {2:C2}",
                cantidad, dias, valorInmovilizado);
        }

        private void btnBuscar_Click(object sender, EventArgs e)
        {
            CargarDatos();
        }

        private void cmbDias_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!cargando && cmbDias.SelectedIndex >= 0) CargarDatos();
        }

        private void cmbCategoria_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!cargando && cmbCategoria.SelectedIndex >= 0) CargarDatos();
        }

        private void chkIncluirSinVenta_CheckedChanged(object sender, EventArgs e)
        {
            if (!cargando) CargarDatos();
        }

        private void dgvProductos_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

            string nombreColumna = dgvProductos.Columns[e.ColumnIndex].Name;

            if (nombreColumna == "FechaUltimaVenta" || nombreColumna == "FechaUltimaCompra")
            {
                if (e.Value == null || e.Value == DBNull.Value)
                {
                    e.Value = "Sin registro";
                    e.FormattingApplied = true;
                }
                else if (e.Value is DateTime)
                {
                    e.Value = ((DateTime)e.Value).ToString("dd/MM/yyyy");
                    e.FormattingApplied = true;
                }
            }
            else if (nombreColumna == "DiasSinVenta" && (e.Value == null || e.Value == DBNull.Value))
            {
                e.Value = "—";
                e.FormattingApplied = true;
            }
        }
    }
}
