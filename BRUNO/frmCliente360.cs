using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace JaegerSoft
{
    public class frmCliente360 : frmBase
    {
        public string usuario = "";
        public string IdClienteInicial = "";

        private TextBox txtBuscar;
        private Button btnBuscar;
        private DataGridView dgvClientes;
        private Label lblNombre;
        private Label lblContacto;
        private Label lblAdeudo;
        private Label lblLimite;
        private Label lblApartadosPend;
        private TabControl tabExpediente;
        private DataGridView dgvVentasCredito;
        private DataGridView dgvAbonos;
        private DataGridView dgvApartados;
        private DataGridView dgvConsignas;
        private DataGridView dgvCotizaciones;

        private string _idClienteActual = "";

        public frmCliente360()
        {
            ConstruirUI();
        }

        private void ConstruirUI()
        {
            this.Text = "Expediente Cliente 360°";
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Size = new Size(1180, 720);
            this.MinimumSize = new Size(960, 600);

            // Panel superior de búsqueda global
            Panel pnlBuscar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 52,
                Padding = new Padding(12, 10, 12, 8),
                BackColor = Color.FromArgb(24, 28, 36)
            };

            Label lblBuscar = new Label
            {
                Text = "Buscar cliente (Nombre / Teléfono / RFC / Id):",
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(12, 16),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold)
            };

            txtBuscar = new TextBox
            {
                Location = new Point(340, 12),
                Width = 320,
                Font = new Font("Segoe UI", 10F)
            };
            txtBuscar.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    BuscarClientes();
                }
            };

            btnBuscar = new Button
            {
                Text = "Buscar",
                Location = new Point(672, 11),
                Width = 110,
                Height = 28
            };
            btnBuscar.Click += (s, e) => BuscarClientes();

            EstilizarTextBox(txtBuscar);
            EstilizarBotonPrimario(btnBuscar);

            pnlBuscar.Controls.Add(lblBuscar);
            pnlBuscar.Controls.Add(txtBuscar);
            pnlBuscar.Controls.Add(btnBuscar);

            // Split horizontal: arriba lista de clientes, abajo expediente 360°
            SplitContainer split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 165,
                SplitterWidth = 6
            };

            dgvClientes = CrearGrid();
            dgvClientes.SelectionChanged += DgvClientes_SelectionChanged;
            split.Panel1.Controls.Add(dgvClientes);

            // Resumen del cliente seleccionado
            Panel pnlResumen = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                Padding = new Padding(12, 8, 12, 8),
                BackColor = Color.FromArgb(30, 36, 48)
            };

            lblNombre = new Label
            {
                Text = "Selecciona un cliente",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                Location = new Point(12, 8),
                AutoSize = true
            };

            lblContacto = new Label
            {
                Text = "Tel: —  |  RFC: —  |  Correo: —",
                ForeColor = Color.LightGray,
                Font = new Font("Segoe UI", 9F),
                Location = new Point(14, 38),
                AutoSize = true
            };

            lblAdeudo = new Label
            {
                Text = "Adeudo: $0.00",
                ForeColor = Color.FromArgb(248, 113, 113),
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(680, 12),
                AutoSize = true
            };

            lblLimite = new Label
            {
                Text = "Límite: $0.00",
                ForeColor = Color.FromArgb(147, 197, 253),
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(680, 38),
                AutoSize = true
            };

            lblApartadosPend = new Label
            {
                Text = "Apartados por cobrar: $0.00",
                ForeColor = Color.FromArgb(251, 191, 36),
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(880, 12),
                AutoSize = true
            };

            pnlResumen.Controls.Add(lblNombre);
            pnlResumen.Controls.Add(lblContacto);
            pnlResumen.Controls.Add(lblAdeudo);
            pnlResumen.Controls.Add(lblLimite);
            pnlResumen.Controls.Add(lblApartadosPend);

            // Pestañas del expediente
            tabExpediente = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5F)
            };

            dgvVentasCredito = CrearGrid();
            dgvAbonos = CrearGrid();
            dgvApartados = CrearGrid();
            dgvConsignas = CrearGrid();
            dgvCotizaciones = CrearGrid();

            tabExpediente.TabPages.Add(CrearTab("Ventas Crédito", dgvVentasCredito));
            tabExpediente.TabPages.Add(CrearTab("Abonos", dgvAbonos));
            tabExpediente.TabPages.Add(CrearTab("Apartados", dgvApartados));
            tabExpediente.TabPages.Add(CrearTab("Consignaciones", dgvConsignas));
            tabExpediente.TabPages.Add(CrearTab("Cotizaciones", dgvCotizaciones));

            split.Panel2.Controls.Add(tabExpediente);
            split.Panel2.Controls.Add(pnlResumen);

            this.Controls.Add(split);
            this.Controls.Add(pnlBuscar);

            this.Load += FrmCliente360_Load;
        }

        private DataGridView CrearGrid()
        {
            var dgv = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            EstilizarDataGridView(dgv);
            return dgv;
        }

        private TabPage CrearTab(string titulo, DataGridView dgv)
        {
            var tab = new TabPage(titulo);
            tab.Controls.Add(dgv);
            return tab;
        }

        private void FrmCliente360_Load(object sender, EventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(IdClienteInicial))
            {
                BuscarClientes(IdClienteInicial);
            }
            else
            {
                BuscarClientes();
            }
        }

        private void BuscarClientes(string idExacto = "")
        {
            try
            {
                DataTable dt = new DataTable();
                using (var con = new SqlConnection(Conexion.CadSQL))
                {
                    con.Open();
                    string sql;
                    using (var cmd = new SqlCommand())
                    {
                        cmd.Connection = con;
                        if (!string.IsNullOrWhiteSpace(idExacto))
                        {
                            sql = @"SELECT Id, Nombre, Telefono, RFC, Correo, Adeudo, Limite, Estatus
                                    FROM Clientes
                                    WHERE Id = @id;";
                            cmd.Parameters.AddWithValue("@id", idExacto);
                        }
                        else if (string.IsNullOrWhiteSpace(txtBuscar.Text))
                        {
                            sql = @"SELECT TOP 100 Id, Nombre, Telefono, RFC, Correo, Adeudo, Limite, Estatus
                                    FROM Clientes
                                    ORDER BY Nombre;";
                        }
                        else
                        {
                            sql = @"SELECT TOP 100 Id, Nombre, Telefono, RFC, Correo, Adeudo, Limite, Estatus
                                    FROM Clientes
                                    WHERE Nombre LIKE @filtro
                                       OR Telefono LIKE @filtro
                                       OR RFC LIKE @filtro
                                       OR CAST(Id AS NVARCHAR(50)) = @exacto
                                    ORDER BY Nombre;";
                            cmd.Parameters.AddWithValue("@filtro", "%" + txtBuscar.Text.Trim() + "%");
                            cmd.Parameters.AddWithValue("@exacto", txtBuscar.Text.Trim());
                        }
                        cmd.CommandText = sql;
                        using (var da = new SqlDataAdapter(cmd))
                        {
                            da.Fill(dt);
                        }
                    }
                }

                dgvClientes.DataSource = dt;
                if (dt.Rows.Count > 0)
                {
                    dgvClientes.Rows[0].Selected = true;
                    CargarExpedienteDesdeFila(dgvClientes.Rows[0]);
                }
                else
                {
                    LimpiarExpediente();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al buscar clientes: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void DgvClientes_SelectionChanged(object sender, EventArgs e)
        {
            if (dgvClientes.CurrentRow == null || dgvClientes.CurrentRow.IsNewRow)
                return;

            string id = dgvClientes.CurrentRow.Cells["Id"].Value?.ToString() ?? "";
            if (string.IsNullOrEmpty(id) || id == _idClienteActual)
                return;

            CargarExpedienteDesdeFila(dgvClientes.CurrentRow);
        }

        private void CargarExpedienteDesdeFila(DataGridViewRow row)
        {
            _idClienteActual = row.Cells["Id"].Value?.ToString() ?? "";
            string nombre = row.Cells["Nombre"].Value?.ToString() ?? "";
            string tel = row.Cells["Telefono"].Value?.ToString() ?? "—";
            string rfc = row.Cells["RFC"].Value?.ToString() ?? "—";
            string correo = row.Cells["Correo"].Value?.ToString() ?? "—";
            decimal adeudo = ParseDecimal(row.Cells["Adeudo"].Value);
            decimal limite = ParseDecimal(row.Cells["Limite"].Value);

            lblNombre.Text = nombre;
            lblContacto.Text = $"Tel: {tel}  |  RFC: {rfc}  |  Correo: {correo}";
            lblAdeudo.Text = $"Adeudo: {adeudo.ToString("C2", CultureInfo.CurrentCulture)}";
            lblLimite.Text = $"Límite: {limite.ToString("C2", CultureInfo.CurrentCulture)}";

            decimal totalApartadosRestante = 0;

            using (var con = new SqlConnection(Conexion.CadSQL))
            {
                con.Open();

                dgvVentasCredito.DataSource = EjecutarTablaSegura(con,
                    "SELECT Folio, Fecha, Monto, Saldo, Estatus FROM Ventas2 WHERE IdCliente = @id ORDER BY Fecha DESC;",
                    _idClienteActual);

                dgvAbonos.DataSource = EjecutarTablaSegura(con,
                    "SELECT Fecha, Abono, FolioVenta, Restante FROM Abonos WHERE IdCliente = @id ORDER BY Fecha DESC;",
                    _idClienteActual);

                DataTable dtApartados = EjecutarTablaSegura(con,
                    "SELECT Folio, Fecha, MontoTotal, Abono, Restante FROM Apartados WHERE IdCliente = @id ORDER BY Fecha DESC;",
                    _idClienteActual);
                dgvApartados.DataSource = dtApartados;
                foreach (DataRow r in dtApartados.Rows)
                    totalApartadosRestante += ParseDecimal(r["Restante"]);

                dgvConsignas.DataSource = EjecutarTablaSegura(con,
                    "SELECT ProductoId, EnConsigna, Vendidos, PrecioCongelado FROM ConsignaCliente WHERE ClienteId = @id;",
                    _idClienteActual);

                dgvCotizaciones.DataSource = EjecutarTablaSegura(con,
                    "SELECT Id, Fecha, Total, Estatus FROM Cotizaciones WHERE IdCliente = @id ORDER BY Fecha DESC;",
                    _idClienteActual);
            }

            lblApartadosPend.Text = $"Apartados por cobrar: {totalApartadosRestante.ToString("C2", CultureInfo.CurrentCulture)}";
        }

        private DataTable EjecutarTablaSegura(SqlConnection con, string sql, string idCliente)
        {
            var dt = new DataTable();
            try
            {
                using (var cmd = new SqlCommand(sql, con))
                {
                    cmd.Parameters.AddWithValue("@id", idCliente);
                    using (var da = new SqlDataAdapter(cmd))
                    {
                        da.Fill(dt);
                    }
                }
            }
            catch
            {
                // Si alguna tabla opcional (ej. módulo web) no existe en el entorno, devuelve tabla vacía.
            }
            return dt;
        }

        private void LimpiarExpediente()
        {
            _idClienteActual = "";
            lblNombre.Text = "Sin resultados";
            lblContacto.Text = "Tel: —  |  RFC: —  |  Correo: —";
            lblAdeudo.Text = "Adeudo: $0.00";
            lblLimite.Text = "Límite: $0.00";
            lblApartadosPend.Text = "Apartados por cobrar: $0.00";
            dgvVentasCredito.DataSource = null;
            dgvAbonos.DataSource = null;
            dgvApartados.DataSource = null;
            dgvConsignas.DataSource = null;
            dgvCotizaciones.DataSource = null;
        }

        private decimal ParseDecimal(object val)
        {
            if (val == null || val == DBNull.Value) return 0;
            decimal d;
            decimal.TryParse(val.ToString().Replace("$", "").Replace(",", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out d);
            return d;
        }
    }
}
