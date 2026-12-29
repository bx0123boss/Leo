using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;

namespace JaegerSoft
{
    public partial class frmRendimientoCajeros : frmBase
    {
        public String usuario = "";
        private bool cargando = false;

        public frmRendimientoCajeros()
        {
            InitializeComponent();
        }

        private void frmRendimientoCajeros_Load(object sender, EventArgs e)
        {
            EstilizarComboBox(cmbAgrupar);
            EstilizarBotonPrimario(btnBuscar);
            EstilizarDataGridView(dgvUsuarios);
            EstilizarDataGridView(dgvHoras);
            EstilizarDataGridView(dgvDetalle);

            cargando = true;
            cmbAgrupar.Items.Clear();
            cmbAgrupar.Items.Add("Vendedor (Usuario)");
            cmbAgrupar.Items.Add("Cajero");
            cmbAgrupar.SelectedIndex = 0;

            dtpDesde.Value = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
            dtpHasta.Value = DateTime.Now;
            cargando = false;

            CargarDatos();
        }

        private void CargarDatos()
        {
            DateTime fechaInicio = dtpDesde.Value.Date;
            DateTime fechaFin = dtpHasta.Value.Date.AddDays(1).AddSeconds(-1);

            if (fechaInicio > fechaFin)
            {
                MessageBox.Show("La fecha inicial no puede ser mayor que la fecha final.", "Atención", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            bool porCajero = cmbAgrupar.SelectedIndex == 1;
            string agrupador = porCajero ? "Cajero" : "Usuario";
            string encabezadoGrupo = porCajero ? "Cajero" : "Vendedor";

            try
            {
                DataSet ds = new DataSet();
                using (SqlConnection conectar = new SqlConnection(Conexion.CadSQL))
                {
                    conectar.Open();

                    string cte = ConstruirCte(agrupador);

                    string queryUsuarios = cte + @"
SELECT " + agrupador + @" AS Agrupador,
       " + Metricas + @"
FROM VentasBase
GROUP BY " + agrupador + @"
ORDER BY TotalVendido DESC";

                    string queryHoras = cte + @"
SELECT Hora, Franja,
       " + Metricas + @"
FROM VentasBase
GROUP BY Hora, Franja
ORDER BY Hora";

                    string queryDetalle = cte + @"
SELECT " + agrupador + @" AS Agrupador, Hora, Franja,
       " + Metricas + @"
FROM VentasBase
GROUP BY " + agrupador + @", Hora, Franja
ORDER BY Agrupador, Hora";

                    CargarTabla(conectar, queryUsuarios, ds, "Usuarios", fechaInicio, fechaFin);
                    CargarTabla(conectar, queryHoras, ds, "Horas", fechaInicio, fechaFin);
                    CargarTabla(conectar, queryDetalle, ds, "Detalle", fechaInicio, fechaFin);
                }

                dgvUsuarios.DataSource = ds.Tables["Usuarios"];
                dgvHoras.DataSource = ds.Tables["Horas"];
                dgvDetalle.DataSource = ds.Tables["Detalle"];

                FormatearGrilla(dgvUsuarios, encabezadoGrupo);
                FormatearGrilla(dgvHoras, encabezadoGrupo);
                FormatearGrilla(dgvDetalle, encabezadoGrupo);

                ActualizarResumen(ds.Tables["Horas"]);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al consultar el rendimiento: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private const string Metricas = @"
       SUM(CASE WHEN EsCancelada = 0 THEN Total ELSE 0 END) AS TotalVendido,
       SUM(CASE WHEN EsCancelada = 0 THEN 1 ELSE 0 END) AS Tickets,
       CAST(CASE WHEN SUM(CASE WHEN EsCancelada = 0 THEN 1 ELSE 0 END) = 0 THEN 0
                 ELSE SUM(CASE WHEN EsCancelada = 0 THEN Total ELSE 0 END) / SUM(CASE WHEN EsCancelada = 0 THEN 1 ELSE 0 END)
            END AS DECIMAL(18,2)) AS TicketPromedio,
       SUM(EsCancelada) AS Cancelaciones";

        private string ConstruirCte(string agrupador)
        {
            return @"
;WITH VentasBase AS (
    SELECT
        ISNULL(NULLIF(LTRIM(RTRIM(VC.Usuario)), ''), 'Sin usuario') AS Usuario,
        ISNULL(NULLIF(LTRIM(RTRIM(VC.Cajero)), ''), 'Sin cajero') AS Cajero,
        DATEPART(HOUR, V.Fecha) AS Hora,
        CAST(DATEPART(HOUR, V.Fecha) AS VARCHAR(2)) + ':00 - ' +
        CAST(DATEPART(HOUR, V.Fecha) + 1 AS VARCHAR(2)) + ':00' AS Franja,
        COALESCE(
            TRY_CAST(REPLACE(REPLACE(ISNULL(VC.Total, ''), '$', ''), ',', '') AS DECIMAL(18,2)),
            TRY_CAST(REPLACE(REPLACE(ISNULL(V.Monto, ''), '$', ''), ',', '') AS DECIMAL(18,2)),
            0
        ) AS Total,
        CASE WHEN UPPER(ISNULL(V.Estatus, '')) = 'CANCELADO' THEN 1 ELSE 0 END AS EsCancelada
    FROM VentasCajero VC
    INNER JOIN Ventas V ON V.Folio = VC.FolioVenta
    WHERE V.Fecha >= @fInicio AND V.Fecha <= @fFin
)
";
        }

        private void CargarTabla(SqlConnection conectar, string query, DataSet ds, string nombreTabla, DateTime fechaInicio, DateTime fechaFin)
        {
            using (SqlCommand cmd = new SqlCommand(query, conectar))
            {
                cmd.Parameters.AddWithValue("@fInicio", fechaInicio);
                cmd.Parameters.AddWithValue("@fFin", fechaFin);

                using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                {
                    da.Fill(ds, nombreTabla);
                }
            }
        }

        private void FormatearGrilla(DataGridView dgv, string encabezadoGrupo)
        {
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgv.ReadOnly = true;
            dgv.AllowUserToAddRows = false;
            dgv.AllowUserToDeleteRows = false;

            if (dgv.Columns["Hora"] != null) dgv.Columns["Hora"].Visible = false;

            ConfigurarColumna(dgv, "Agrupador", encabezadoGrupo, 26);
            ConfigurarColumna(dgv, "Franja", "Franja Horaria", 24);
            ConfigurarColumna(dgv, "TotalVendido", "Total Vendido", 20);
            ConfigurarColumna(dgv, "Tickets", "Tickets", 12);
            ConfigurarColumna(dgv, "TicketPromedio", "Ticket Promedio", 16);
            ConfigurarColumna(dgv, "Cancelaciones", "Cancelaciones", 13);

            if (dgv.Columns["TotalVendido"] != null) dgv.Columns["TotalVendido"].DefaultCellStyle.Format = "C2";
            if (dgv.Columns["TicketPromedio"] != null) dgv.Columns["TicketPromedio"].DefaultCellStyle.Format = "C2";
            if (dgv.Columns["Tickets"] != null) dgv.Columns["Tickets"].DefaultCellStyle.Format = "N0";
            if (dgv.Columns["Cancelaciones"] != null) dgv.Columns["Cancelaciones"].DefaultCellStyle.Format = "N0";
        }

        private void ConfigurarColumna(DataGridView dgv, string nombre, string encabezado, int peso)
        {
            DataGridViewColumn col = dgv.Columns[nombre];
            if (col == null) return;
            col.HeaderText = encabezado;
            col.FillWeight = peso;
            col.MinimumWidth = 70;
        }

        private void ActualizarResumen(DataTable dtHoras)
        {
            decimal totalVendido = 0;
            int tickets = 0;
            int cancelaciones = 0;
            decimal maxHora = 0;
            string horaPico = "Sin ventas";

            foreach (DataRow row in dtHoras.Rows)
            {
                decimal totalHora = row["TotalVendido"] == DBNull.Value ? 0 : Convert.ToDecimal(row["TotalVendido"]);
                totalVendido += totalHora;
                tickets += row["Tickets"] == DBNull.Value ? 0 : Convert.ToInt32(row["Tickets"]);
                cancelaciones += row["Cancelaciones"] == DBNull.Value ? 0 : Convert.ToInt32(row["Cancelaciones"]);

                if (totalHora > maxHora)
                {
                    maxHora = totalHora;
                    horaPico = row["Franja"] == DBNull.Value ? "" : row["Franja"].ToString();
                }
            }

            decimal ticketPromedio = tickets > 0 ? totalVendido / tickets : 0;

            lblKpi.Text = string.Format(
                "Total vendido: {0:C2}   •   Tickets: {1:N0}   •   Ticket promedio: {2:C2}   •   Cancelaciones: {3:N0}   •   Hora pico: {4}",
                totalVendido, tickets, ticketPromedio, cancelaciones, horaPico);

            ResaltarHoraPico(dtHoras, maxHora);
        }

        private void ResaltarHoraPico(DataTable dtHoras, decimal maxHora)
        {
            foreach (DataGridViewRow row in dgvHoras.Rows)
            {
                row.DefaultCellStyle.BackColor = Color.Empty;
                row.DefaultCellStyle.ForeColor = Color.Empty;
            }

            if (maxHora <= 0) return;

            foreach (DataGridViewRow row in dgvHoras.Rows)
            {
                object valor = row.Cells["Hora"].Value;
                if (valor == null || valor == DBNull.Value) continue;

                int hora = Convert.ToInt32(valor);
                foreach (DataRow dataRow in dtHoras.Rows)
                {
                    if (Convert.ToInt32(dataRow["Hora"]) == hora &&
                        dataRow["TotalVendido"] != DBNull.Value &&
                        Convert.ToDecimal(dataRow["TotalVendido"]) == maxHora)
                    {
                        row.DefaultCellStyle.BackColor = Color.FromArgb(45, 110, 70);
                        row.DefaultCellStyle.ForeColor = Color.White;
                        break;
                    }
                }
            }
        }

        private void btnBuscar_Click(object sender, EventArgs e)
        {
            CargarDatos();
        }

        private void cmbAgrupar_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!cargando && cmbAgrupar.SelectedIndex >= 0) CargarDatos();
        }
    }
}
