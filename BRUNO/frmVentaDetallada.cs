using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Data.SqlClient;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace JaegerSoft
{
    public partial class frmVentaDetallada : frmBase
    {
        private DataSet ds;
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL);
        SqlDataAdapter da;
        SqlCommand cmd;
        double existenciasTotales = 0;
        public String usuario = "";
        public decimal monto;

        // Variables para la integración con Consignas
        public bool esConsigna = false;
        public string folioRealConsulta = "";

        // NUEVO: Variables a nivel de clase para retener los datos y enviarlos a la impresión
        private string datosExtraImpresion = "";
        private string observacionesImpresion = "";

        public frmVentaDetallada()
        {
            InitializeComponent();
        }

        public frmVentaDetallada(string folio)
        {
            InitializeComponent();
            esConsigna = true;
            lblFolio.Text = folio;
            lblFolio.Visible = true;
            label2.Visible = true;

            try
            {
                using (SqlConnection con = new SqlConnection(Conexion.CadSQL))
                {
                    con.Open();
                    string query = "SELECT Monto, Fecha, Estatus, Descuento, Pago FROM Ventas WHERE Folio = @folio";
                    using (SqlCommand cmdVenta = new SqlCommand(query, con))
                    {
                        cmdVenta.Parameters.AddWithValue("@folio", folio);
                        using (SqlDataReader reader = cmdVenta.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                decimal montoTotal = Convert.ToDecimal(reader["Monto"]);
                                decimal descuento = reader["Descuento"] != DBNull.Value ? Convert.ToDecimal(reader["Descuento"]) : 0;
                                string estatus = reader["Estatus"].ToString();

                                lblMonto.Text = $"{montoTotal:C}";
                                this.monto = montoTotal;

                                lblDescuento.Text = $"{descuento:C}";
                                lblPago.Text = reader["Pago"].ToString();
                                lblFecha.Text = reader["Fecha"].ToString();

                                if (estatus == "CANCELADO")
                                {
                                    button1.Visible = false;
                                    button2.Visible = false;
                                }
                                else
                                {
                                    button1.Visible = true;
                                    button2.Visible = true;
                                }
                            }
                            else
                            {
                                MessageBox.Show("No se encontraron los datos generales de la venta.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al cargar los datos de la venta: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void frmVentaDetallada_Load(object sender, EventArgs e)
        {
            EstilizarDataGridView(this.dataGridView1);
            EstilizarBotonPeligro(this.button1);
            EstilizarBotonPrimario(this.button2);
            dataGridView1.ReadOnly = true;
            ds = new DataSet();
            conectar.Open();

            // --- LÓGICA PARA ELEGIR QUÉ FOLIO USAR PARA BUSCAR ---
            string folioBaseDatos = string.IsNullOrEmpty(folioRealConsulta) ? lblFolio.Text : folioRealConsulta;

            da = new SqlDataAdapter("select * from VentasContado where FolioVenta='" + folioBaseDatos + "';", conectar);
            da.Fill(ds, "Id");
            dataGridView1.DataSource = ds.Tables["Id"];

            dataGridView1.Columns[0].Visible = false;
            dataGridView1.Columns[1].Visible = false;
            dataGridView1.Columns[2].Visible = false;
            dataGridView1.Columns[6].Visible = false;

            if (usuario == "Invitado")
            {
                button1.Hide();
            }

            if (dataGridView1.Rows.Count > 0)
            {
                cmd = new SqlCommand("SELECT * FROM Clientes WHERE Id = @id;", conectar);
                cmd.Parameters.AddWithValue("@id", dataGridView1[6, 0].Value.ToString());
                SqlDataReader reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    lblCliente.Text = Convert.ToString(reader[1].ToString());
                    lblDireccion.Text = Convert.ToString(reader[3].ToString());
                }
                else
                {
                    lblCliente.Text = "PUBLICO EN GENERAL";
                }
                reader.Close();
            }

            string querySQLServer = "SELECT TOP 1 Datos, Observaciones FROM Cotizaciones WHERE Observaciones LIKE @Busqueda";

            using (SqlConnection conn = new SqlConnection(Conexion.CadSQL))
            {
                conn.Open();
                using (SqlCommand cmd = new SqlCommand(querySQLServer, conn))
                {
                    cmd.Parameters.AddWithValue("@Busqueda", "%FOLIO: " + lblFolio.Text + "%");

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            string losDatosExtraGuardados = reader["Datos"].ToString();
                            string lasObservacionesOriginales = reader["Observaciones"].ToString();

                            // Limpiar la etiqueta artificial de VENTA DESDE COTIZACIÓN
                            if (lasObservacionesOriginales.Contains("[VENTA REALIZADA FOLIO:"))
                            {
                                int index = lasObservacionesOriginales.IndexOf("[VENTA REALIZADA FOLIO:");
                                lasObservacionesOriginales = lasObservacionesOriginales.Substring(0, index).Trim();
                                if (lasObservacionesOriginales.EndsWith("|")) lasObservacionesOriginales = lasObservacionesOriginales.TrimEnd('|').Trim();
                            }

                            // NUEVO: Limpiar la etiqueta de HISTORIAL OCULTO extrayendo lo que está después del ";"
                            if (lasObservacionesOriginales.StartsWith("HISTORIAL OCULTO"))
                            {
                                if (lasObservacionesOriginales.Contains(";"))
                                {
                                    // Separar por el ; y tomar todo lo de la derecha (el comentario)
                                    int indexPuntoComa = lasObservacionesOriginales.IndexOf(";");
                                    lasObservacionesOriginales = lasObservacionesOriginales.Substring(indexPuntoComa + 1).Trim();
                                }
                                else
                                {
                                    // Si no trae ; significa que no hay comentario y solo es la bandera
                                    lasObservacionesOriginales = "";
                                }
                            }

                            // Asignamos a las variables de clase para poder reimprimir
                            datosExtraImpresion = losDatosExtraGuardados;
                            observacionesImpresion = lasObservacionesOriginales;

                            // Formateo visual
                            if (!string.IsNullOrEmpty(datosExtraImpresion))
                            {
                                string textoVisual = datosExtraImpresion.Replace(";", "   |   ");
                                lblDatosCotizacion.Text = textoVisual;
                                lblDatosCotizacion.Visible = true;
                            }

                            if (!string.IsNullOrEmpty(observacionesImpresion))
                            {
                                label9.Text = "Observaciones: " + observacionesImpresion;
                                label9.Visible = true;
                            }
                            else
                            {
                                label9.Text = "";
                                label9.Visible = false;
                            }
                        }
                    }
                }
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            DialogResult dialogResult = MessageBox.Show("¿Estas seguro de cancelar la venta?", "Alto!", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (dialogResult == DialogResult.Yes)
            {
                string folioCancelar = lblFolio.Text;

                // =========================================================================
                // 1. VERIFICAR SI ESTA VENTA FUE UNA LIQUIDACIÓN DE CONSIGNA
                // =========================================================================
                bool esVentaConsignaLocal = false;
                cmd = new SqlCommand("SELECT COUNT(*) FROM ConsignaMovimientos WHERE ReferenciaVentaId = @folio;", conectar);
                cmd.Parameters.AddWithValue("@folio", folioCancelar);
                if (Convert.ToInt32(cmd.ExecuteScalar()) > 0)
                {
                    esVentaConsignaLocal = true;
                }

                if (esVentaConsignaLocal)
                {
                    // ---> LÓGICA DE CANCELACIÓN PARA CONSIGNA <---

                    // A) Leemos todos los movimientos que generó este folio
                    DataTable dtMovs = new DataTable();
                    cmd = new SqlCommand("SELECT ClienteId, ProductoId, Cantidad, PrecioVigente FROM ConsignaMovimientos WHERE ReferenciaVentaId = @folio;", conectar);
                    cmd.Parameters.AddWithValue("@folio", folioCancelar);
                    SqlDataAdapter daMovs = new SqlDataAdapter(cmd);
                    daMovs.Fill(dtMovs);

                    foreach (DataRow row in dtMovs.Rows)
                    {
                        int cId = Convert.ToInt32(row["ClienteId"]);
                        string pId = row["ProductoId"].ToString();
                        int cant = Convert.ToInt32(row["Cantidad"]);
                        decimal precio = Convert.ToDecimal(row["PrecioVigente"]);

                        // B) Rebotamos los saldos al cliente (Regresan a EnConsigna, se restan de Vendidos)
                        cmd = new SqlCommand("UPDATE ConsignaCliente SET EnConsigna = EnConsigna + @cant1, Vendidos = Vendidos - @cant2 WHERE ClienteId = @cId AND ProductoId = @pId AND PrecioCongelado = @precio", conectar);
                        cmd.Parameters.AddWithValue("@cant1", cant);
                        cmd.Parameters.AddWithValue("@cant2", cant);
                        cmd.Parameters.AddWithValue("@cId", cId);
                        cmd.Parameters.AddWithValue("@pId", pId);
                        cmd.Parameters.AddWithValue("@precio", precio);
                        cmd.ExecuteNonQuery();

                        // C) Dejamos rastro en el Kardex de la Consigna
                        cmd = new SqlCommand("INSERT INTO ConsignaMovimientos (ClienteId, ProductoId, TipoMovimiento, Cantidad, PrecioVigente, Fecha, ReferenciaVentaId) VALUES (@cId, @pId, 'CANCELACION', @cant, @precio, GETDATE(), @folioCan)", conectar);
                        cmd.Parameters.AddWithValue("@cId", cId);
                        cmd.Parameters.AddWithValue("@pId", pId);
                        cmd.Parameters.AddWithValue("@cant", cant);
                        cmd.Parameters.AddWithValue("@precio", precio);
                        cmd.Parameters.AddWithValue("@folioCan", folioCancelar);
                        cmd.ExecuteNonQuery();
                    }

                    // D) Borramos los totales en VentasContado
                    for (int i = 0; i < dataGridView1.RowCount; i++)
                    {
                        cmd = new SqlCommand("UPDATE VentasContado SET MontoTotal = '0', Utilidad = '0' WHERE Id = @id;", conectar);
                        cmd.Parameters.AddWithValue("@id", dataGridView1[0, i].Value.ToString());
                        cmd.ExecuteNonQuery();
                    }
                }
                else
                {
                    // ---> LÓGICA ORIGINAL PARA VENTA NORMAL (Rebota a inventario tienda) <---
                    for (int i = 0; i < dataGridView1.RowCount; i++)
                    {
                        cmd = new SqlCommand("SELECT * FROM Inventario WHERE Id = @id;", conectar);
                        cmd.Parameters.AddWithValue("@id", dataGridView1[2, i].Value.ToString());
                        SqlDataReader reader = cmd.ExecuteReader();
                        if (reader.Read())
                        {
                            existenciasTotales = Convert.ToDouble(dataGridView1[3, i].Value.ToString()) + Convert.ToDouble(Convert.ToString(reader[4].ToString()));

                            bool manejaInventario = true;
                            if (reader["ManejaInventario"] != DBNull.Value)
                            {
                                manejaInventario = Convert.ToBoolean(reader["ManejaInventario"]);
                            }

                            if (manejaInventario)
                            {
                                cmd = new SqlCommand("UPDATE Inventario SET Existencia = @existencia WHERE Id = @id AND ManejaInventario = 1;", conectar);
                                cmd.Parameters.AddWithValue("@existencia", existenciasTotales);
                                cmd.Parameters.AddWithValue("@id", dataGridView1[2, i].Value.ToString());
                                cmd.ExecuteNonQuery();
                            }

                            cmd = new SqlCommand("UPDATE VentasContado SET MontoTotal = '0', Utilidad = '0' WHERE Id = @id;", conectar);
                        cmd.Parameters.AddWithValue("@id", dataGridView1[0, i].Value.ToString());
                            cmd.ExecuteNonQuery();

                            if (manejaInventario)
                            {
                                cmd = new SqlCommand("INSERT INTO Kardex (IdProducto, Tipo, Descripcion, ExistenciaAntes, ExistenciaDespues, Fecha) VALUES (@id, 'ENTRADA', @desc, @antes, @despues, @fecha);", conectar);
                                cmd.Parameters.AddWithValue("@id", dataGridView1[2, i].Value.ToString());
                                cmd.Parameters.AddWithValue("@desc", "CANCELACION DE VENTA FOLIO: " + lblFolio.Text);
                                cmd.Parameters.AddWithValue("@antes", Convert.ToString(reader[4].ToString()));
                                cmd.Parameters.AddWithValue("@despues", existenciasTotales);
                                cmd.Parameters.AddWithValue("@fecha", DateTime.Now);
                                cmd.ExecuteNonQuery();
                            }
                        }
                        reader.Close();
                    }
                }

                // =========================================================================
                // 2. ACTUALIZAR ESTADO A 'CANCELADO' Y REVERTIR CORTES (COMÚN PARA AMBOS)
                // =========================================================================
                cmd = new SqlCommand("UPDATE Ventas SET Estatus = 'CANCELADO' WHERE Folio = @folio;", conectar);
                cmd.Parameters.AddWithValue("@folio", folioCancelar);
                cmd.ExecuteNonQuery();

                // Buscamos si existen los pagos originales de este ticket en el Corte de hoy
                cmd = new SqlCommand("SELECT Monto, Pago FROM Corte WHERE Concepto = @concepto;", conectar);
                cmd.Parameters.AddWithValue("@concepto", "Venta a contado folio " + folioCancelar);
                SqlDataReader readerCorte = cmd.ExecuteReader();

                bool encontroPagosEnCorte = false;
                List<Tuple<double, string>> pagosARevertir = new List<Tuple<double, string>>();

                while (readerCorte.Read())
                {
                    encontroPagosEnCorte = true;
                    double montoOriginal = Convert.ToDouble(readerCorte["Monto"]);
                    string pagoOriginal = readerCorte["Pago"].ToString();
                    pagosARevertir.Add(new Tuple<double, string>(montoOriginal, pagoOriginal));
                }
                readerCorte.Close();

                if (encontroPagosEnCorte)
                {
                    foreach (var pago in pagosARevertir)
                    {
                        cmd = new SqlCommand("INSERT INTO Corte (Concepto, Monto, FechaHora, Pago) VALUES (@concepto, @monto, @fechaHora, @pago);", conectar);
                        cmd.Parameters.AddWithValue("@concepto", "Cancelacion de la venta a contado folio " + folioCancelar);
                        cmd.Parameters.AddWithValue("@monto", pago.Item1 * -1);
                        cmd.Parameters.AddWithValue("@fechaHora", DateTime.Now);
                        cmd.Parameters.AddWithValue("@pago", pago.Item2);
                        cmd.ExecuteNonQuery();
                    }
                }
                else
                {
                    string metodoReembolso = lblPago.Text;
                    if (metodoReembolso == "MIXTO")
                    {
                        metodoReembolso = "01=EFECTIVO";
                    }

                    cmd = new SqlCommand("INSERT INTO Corte (Concepto, Monto, FechaHora, Pago) VALUES (@concepto, @monto, @fechaHora, @pago);", conectar);
                    cmd.Parameters.AddWithValue("@concepto", "Cancelacion de la venta a contado folio " + folioCancelar);
                    cmd.Parameters.AddWithValue("@monto", -monto);
                    cmd.Parameters.AddWithValue("@fechaHora", DateTime.Now);
                    cmd.Parameters.AddWithValue("@pago", metodoReembolso);
                    cmd.ExecuteNonQuery();
                }

                MessageBox.Show("VENTA CANCELADA CON EXITO", "CANCELADA!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                this.Close();
            }
        }

        private void frmVentaDetallada_FormClosing(object sender, FormClosingEventArgs e)
        {
            // Evitamos que abra el reporte de ventas general si venimos del módulo de consigna
            if (esConsigna) return;

            frmReporteVentas repor = new frmReporteVentas();
            repor.Show();
        }

        private void button2_Click(object sender, EventArgs e)
        {
            List<Producto> productos = new List<Producto>();

            for (int i = 0; i < dataGridView1.RowCount; i++)
            {
                productos.Add(new Producto
                {
                    Nombre = dataGridView1[4, i].Value.ToString(),
                    Cantidad = Convert.ToDouble(dataGridView1[3, i].Value.ToString()),
                    PrecioUnitario = Convert.ToDouble(dataGridView1[5, i].Value.ToString()) / Convert.ToDouble(dataGridView1[3, i].Value.ToString()),
                    Total = Convert.ToDouble(dataGridView1[5, i].Value.ToString()),
                });
            }

            string GetNumericValue(string input)
            {
                return Regex.Replace(input, @"[^\d.-]", "");
            }

            double total = Convert.ToDouble(GetNumericValue(lblMonto.Text));
            Dictionary<string, double> totales = new Dictionary<string, double>();
            totales.Add("Subtotal", total / 1.16);
            totales.Add("IVA", (total / 1.16) * 0.16);
            totales.Add("Total", total);

            if (Conexion.impresionMediaCarta)
            {
                try
                {
                    TicketMediaCarta pdfTicket = new TicketMediaCarta(
                         productos,
                         lblFolio.Text,
                         0,
                         total,
                         lblCliente.Text,
                         dataGridView1[6, 0].Value.ToString(),
                         lblPago.Text,
                         datosExtraImpresion,       // NUEVO: Se mandan los datos extra
                         observacionesImpresion,    // NUEVO: Se mandan las observaciones limpias
                         Conexion.lugar,
                         Conexion.logoPath,
                         Conexion.datosTicket,
                         Conexion.pieDeTicket
                     );

                    pdfTicket.ImprimirDirectamente(Conexion.impresora);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error al imprimir PDF Media Carta: " + ex.Message);
                }
            }
            else
            {
                // NUEVO: Se mandan los datos a la impresión térmica de 80mm
                TicketPrinter ticketPrinter = new TicketPrinter(
                    Conexion.datosTicket,
                    Conexion.pieDeTicket,
                    Conexion.logoPath,
                    productos,
                    lblFolio.Text,
                    datosExtraImpresion,       // Datos Extra
                    observacionesImpresion,    // Observaciones (Comentario)
                    0,
                    false,
                    totales,
                    lblPago.Text);
                if (Conexion.Ticket)
                    ticketPrinter.ImprimirTicket();
            }
        }

        private void dataGridView1_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (dataGridView1.Columns[e.ColumnIndex].Name == "MontoTotal" || dataGridView1.Columns[e.ColumnIndex].Name == "Utilidad")
            {
                if (e.Value != null && decimal.TryParse(e.Value.ToString(), out decimal value))
                {
                    e.Value = value.ToString("C2");
                    e.FormattingApplied = true;
                }
            }
        }
    }
}
