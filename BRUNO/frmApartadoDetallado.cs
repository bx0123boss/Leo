using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;

namespace JaegerSoft
{
    public partial class frmApartadoDetallado : frmBase // Heredamos de frmBase para los estilos
    {
        private DataSet ds;
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL);
        //SqlConnection conectar = new SqlConnection(@"Provider=Microsoft.ACE.OLEDB.12.0;Data Source=\\192.168.9.101\Jaeger Soft\Joyeria.accdb");
        SqlDataAdapter da;
        SqlCommand cmd;
        double existenciasTotales = 0;
        public String usuario = "";
        string nombreCliente = "PUBLICO EN GENERAL";

        // Métodos con los que realmente se abonó el apartado (según los movimientos de Corte)
        private readonly Dictionary<string, double> metodosAbonados = new Dictionary<string, double>();

        private static readonly string[] OpcionesMetodo = {
            "01=EFECTIVO",
            "02=CHEQUE NOMINATIVO",
            "03=TRANFERENCIA ELECTRONICA DE FONDOS",
            "04=TARJETA DE CREDITO",
            "28=TARJETA DE DEBITO",
            "05=MONEDERO ELECTRONICO",
            "06=DINERO ELECTRONICO",
            "08=VALES DE DESPENSA",
            "99=POR DEFINIR"
        };

        public frmApartadoDetallado()
        {
            InitializeComponent();
            AplicarEstilos();
        }

        private void AplicarEstilos()
        {
            EstilizarDataGridView(this.dataGridView1);
            EstilizarBotonPeligro(this.button1);  // Cancelar
            EstilizarBotonPrimario(this.button2); // Reimprimir Ticket
        }

        private void frmApartadoDetallado_Load(object sender, EventArgs e)
        {
            ds = new DataSet();
            conectar.Open();
            da = new SqlDataAdapter("select * from VentasApartados where FolioVenta='" + lblFolio.Text + "';", conectar);
            da.Fill(ds, "Id");
            dataGridView1.DataSource = ds.Tables["Id"];
            dataGridView1.Columns[0].Visible = false;
            dataGridView1.Columns[1].Visible = false;
            dataGridView1.Columns[2].Visible = false;
            dataGridView1.Columns[6].Visible = false;
            dataGridView1.Columns[7].Visible = false;
            this.dataGridView1.ReadOnly = true;
            this.dataGridView1.AllowUserToAddRows = false;
            this.dataGridView1.AllowUserToDeleteRows = false;

            lblMonto.Text = "" + (Convert.ToDouble(lblRestante.Text) + Convert.ToDouble(lblAbonado.Text));

            CargarMetodoDevolucion();

            if (usuario == "Invitado")
            {
                button1.Hide();
            }

            // Buscamos el nombre del cliente para la impresión del ticket
            if (dataGridView1.RowCount > 0)
            {
                string idCliente = dataGridView1.Rows[0].Cells[6].Value.ToString();
                cmd = new SqlCommand("SELECT Nombre FROM Clientes WHERE Id = @id;", conectar);
                cmd.Parameters.AddWithValue("@id", idCliente);
                try
                {
                    object res = cmd.ExecuteScalar();
                    if (res != null) nombreCliente = res.ToString();
                }
                catch { }
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            DialogResult dialogResult = MessageBox.Show("¿Estas seguro de cancelar el apartado?", "Alto!", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (dialogResult == DialogResult.Yes)
            {
                for (int i = 0; i < dataGridView1.RowCount; i++)
                {
                    if (dataGridView1[8, i].Value.ToString() == "DESCONTADO DE INVENTARIO")
                    {
                        cmd = new SqlCommand("SELECT Existencia FROM Inventario WHERE Id = @id;", conectar);
                        cmd.Parameters.AddWithValue("@id", dataGridView1[2, i].Value.ToString());
                        SqlDataReader reader = cmd.ExecuteReader();
                        if (reader.Read())
                        {
                            existenciasTotales = Convert.ToDouble(dataGridView1[3, i].Value.ToString()) + Convert.ToDouble(Convert.ToString(reader[0].ToString()));
                            cmd = new SqlCommand("UPDATE Inventario SET Existencia = @existencia WHERE Id = @id;", conectar);
                            cmd.Parameters.AddWithValue("@existencia", existenciasTotales);
                            cmd.Parameters.AddWithValue("@id", dataGridView1[2, i].Value.ToString());
                            cmd.ExecuteNonQuery();
                        }
                    }
                    cmd = new SqlCommand("UPDATE VentasApartados SET Estatus = 'CANCELADO' WHERE Id = @id;", conectar);
                    cmd.Parameters.AddWithValue("@id", dataGridView1[0, i].Value.ToString());
                    cmd.ExecuteNonQuery();
                }

                cmd = new SqlCommand("DELETE FROM Apartados WHERE Folio = @folio;", conectar);
                cmd.Parameters.AddWithValue("@folio", lblFolio.Text);
                cmd.ExecuteNonQuery();

                // Devolución: se registra con el MISMO método con el que se abonó el apartado
                // (si se abonó con varios, se reparte en la misma proporción).
                double montoDevolucion = Convert.ToDouble(lblAbonado.Text);
                foreach (var devolucion in CalcularDevolucion(montoDevolucion))
                {
                    RegistrarDevolucionEnCorte(devolucion.Key, devolucion.Value);
                }

                MessageBox.Show("APARTADO CANCELADO CON EXITO", "CANCELADA!", MessageBoxButtons.OK, MessageBoxIcon.Information);

                frmApartados apart = new frmApartados();
                apart.usuario = this.usuario;
                apart.Show();
                this.Close();
            }
        }

        /// <summary>
        /// Lee de la tabla Corte los abonos registrados para este apartado y determina
        /// con qué método(s) se pagó. No se supone nada: si no hay abonos registrados
        /// (por ejemplo, porque el corte anterior ya se cerró), el cajero debe elegirlo.
        /// </summary>
        private void CargarMetodoDevolucion()
        {
            metodosAbonados.Clear();

            string folio = lblFolio.Text.Trim();
            string q = @"
                SELECT ISNULL(NULLIF(LTRIM(RTRIM(Pago)), ''), '(SIN MÉTODO)') AS Metodo,
                       SUM(ABS(Monto)) AS Monto
                FROM Corte
                WHERE Concepto LIKE 'Abono del apartado con folio ' + @folio + '%'
                   OR Concepto LIKE 'Abono a cuenta de Apartado con Folio:%' + @folio + '%'
                GROUP BY ISNULL(NULLIF(LTRIM(RTRIM(Pago)), ''), '(SIN MÉTODO)')";

            try
            {
                using (var con = new SqlConnection(Conexion.CadSQL))
                using (var cmdAbonos = new SqlCommand(q, con))
                {
                    cmdAbonos.Parameters.AddWithValue("@folio", folio);
                    con.Open();
                    using (SqlDataReader reader = cmdAbonos.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            string metodo = reader.GetValue(0).ToString();
                            // Los abonos sin método no sirven para decidir la devolución
                            if (metodo == "(SIN MÉTODO)" || metodo.Trim() == "") continue;

                            if (!metodosAbonados.ContainsKey(metodo))
                                metodosAbonados.Add(metodo, Convert.ToDouble(reader.GetValue(1)));
                        }
                    }
                }
            }
            catch { /* si falla la lectura, se resuelve con el combo */ }

            cmbMetodo.Items.Clear();
            cmbMetodo.Items.AddRange(OpcionesMetodo);

            if (metodosAbonados.Count == 1)
            {
                string unico = new List<string>(metodosAbonados.Keys)[0];
                int idx = cmbMetodo.Items.IndexOf(unico);
                if (idx < 0)
                {
                    cmbMetodo.Items.Add(unico);
                    idx = cmbMetodo.Items.Count - 1;
                }
                cmbMetodo.SelectedIndex = idx;
                cmbMetodo.Enabled = false;
                labelMetodo.Text = "MÉTODO DE DEVOLUCIÓN (según el abono):";
            }
            else if (metodosAbonados.Count > 1)
            {
                cmbMetodo.Items.Add("MIXTO (reparto según abonos)");
                cmbMetodo.SelectedIndex = cmbMetodo.Items.Count - 1;
                cmbMetodo.Enabled = false;
                labelMetodo.Text = "MÉTODO DE DEVOLUCIÓN (pago mixto):";
            }
            else
            {
                cmbMetodo.SelectedIndex = 0;
                cmbMetodo.Enabled = true;
                labelMetodo.Text = "MÉTODO DE DEVOLUCIÓN (sin abonos en el corte):";
            }
        }

        /// <summary>
        /// Reparte el monto a devolver entre los métodos con los que se abonó el apartado,
        /// en la misma proporción. Si no hay historial, usa el método elegido en el combo.
        /// </summary>
        private Dictionary<string, double> CalcularDevolucion(double monto)
        {
            var resultado = new Dictionary<string, double>();
            if (monto <= 0) return resultado;

            if (metodosAbonados.Count == 0)
            {
                resultado[cmbMetodo.Text] = monto;
                return resultado;
            }

            double sumaAbonada = 0;
            foreach (var v in metodosAbonados.Values) sumaAbonada += v;

            if (sumaAbonada <= 0)
            {
                resultado[cmbMetodo.Text] = monto;
                return resultado;
            }

            if (metodosAbonados.Count == 1)
            {
                resultado[new List<string>(metodosAbonados.Keys)[0]] = monto;
                return resultado;
            }

            double acumulado = 0;
            int i = 0;
            foreach (var par in metodosAbonados)
            {
                i++;
                double parte = (i == metodosAbonados.Count)
                    ? monto - acumulado
                    : Math.Round(monto * par.Value / sumaAbonada, 2);

                if (parte > 0)
                {
                    resultado[par.Key] = parte;
                    acumulado += parte;
                }
            }
            return resultado;
        }

        /// <summary>
        /// Registra la devolución en Corte con el método con el que se abonó.
        /// </summary>
        private void RegistrarDevolucionEnCorte(string metodo, double monto)
        {
            using (var con = new SqlConnection(Conexion.CadSQL))
            using (var cmdDevolucion = new SqlCommand(
                "insert into Corte(Concepto,Monto,FechaHora,Pago) values(@concepto,@monto,@fecha,@pago)", con))
            {
                cmdDevolucion.Parameters.AddWithValue("@concepto", "Cancelacion del apartado folio " + lblFolio.Text.Trim());
                cmdDevolucion.Parameters.AddWithValue("@monto", -monto);
                cmdDevolucion.Parameters.AddWithValue("@fecha", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                cmdDevolucion.Parameters.AddWithValue("@pago", metodo);
                con.Open();
                cmdDevolucion.ExecuteNonQuery();
            }
        }

        private void button2_Click(object sender, EventArgs e)
        {
            List<Producto> productos = new List<Producto>();
            double totalMonto = Convert.ToDouble(lblMonto.Text);
            double abonado = Convert.ToDouble(lblAbonado.Text);
            double restante = Convert.ToDouble(lblRestante.Text);

            for (int i = 0; i < dataGridView1.RowCount; i++)
            {
                double cantidad = Convert.ToDouble(dataGridView1[3, i].Value);
                double totalProd = Convert.ToDouble(dataGridView1[5, i].Value);
                double precioUnitario = cantidad > 0 ? totalProd / cantidad : totalProd;

                productos.Add(new Producto
                {
                    Cantidad = cantidad,
                    Nombre = dataGridView1[4, i].Value.ToString(),
                    PrecioUnitario = precioUnitario,
                    Total = totalProd
                });
            }

            Dictionary<string, double> totales = new Dictionary<string, double>();
            totales.Add("Total", totalMonto);
            totales.Add("Abonado", abonado);
            totales.Add("Restante", restante);

            if (Conexion.impresionMediaCarta)
            {
                try
                {
                    string idCliente = dataGridView1.RowCount > 0 ? dataGridView1.Rows[0].Cells[6].Value.ToString() : "0";

                    TicketMediaCarta pdfTicket = new TicketMediaCarta(
                            productos,
                            lblFolio.Text,
                            0, // Sin descuento calculado aquí explícitamente
                            totalMonto,
                            nombreCliente,
                            idCliente,
                            "EFECTIVO", // Método de Pago
                            "", // Datos
                            "REIMPRESIÓN APARTADO", // Observaciones
                            Conexion.lugar,
                            Conexion.logoPath,    // Logo
                            Conexion.datosTicket, // Encabezado
                            Conexion.pieDeTicket  // Pie de página
                        );

                    pdfTicket.ImprimirDirectamente(Conexion.impresora);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error al imprimir PDF Media Carta: " + ex.Message);
                }
            }
            else if (Conexion.Ticket)
            {
                TicketPrinter ticketPrinter = new TicketPrinter(Conexion.datosTicket, Conexion.pieDeTicket, Conexion.logoPath, productos, lblFolio.Text, "", nombreCliente, totalMonto, false, totales, "EFECTIVO");
                ticketPrinter.ImprimirTicket();
            }
        }
    }
}