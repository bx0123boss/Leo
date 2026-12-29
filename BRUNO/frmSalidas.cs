using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace JaegerSoft
{
    public partial class frmSalidas : Form
    {
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL); 
        //SqlConnection conectar = new SqlConnection(@"Provider=Microsoft.ACE.OLEDB.12.0;Data Source=\\192.168.9.101\Jaeger Soft\Joyeria.accdb");
        SqlCommand cmd;
        public string usuario;

        public frmSalidas()
        {
            InitializeComponent();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtIngreso.Text) || string.IsNullOrWhiteSpace(txtConcepto.Text))
            {
                MessageBox.Show("Por favor complete todos los campos.", "Atención", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            else
            {
                if (!decimal.TryParse(txtIngreso.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out decimal monto) || monto <= 0)
                {
                    MessageBox.Show("Ingrese un monto válido mayor a cero.", "Atención", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string concepto = "Salida en caja por concepto: " + txtConcepto.Text.Trim();
                try
                {
                    using (var con = new SqlConnection(Conexion.CadSQL))
                    {
                        con.Open();
                        using (var cmdInsert = new SqlCommand(
                            "INSERT INTO Corte (Concepto, Monto, FechaHora, Pago) VALUES (@concepto, @monto, @fechaHora, @pago);", con))
                        {
                            cmdInsert.Parameters.AddWithValue("@concepto", concepto);
                            cmdInsert.Parameters.AddWithValue("@monto", -monto);
                            cmdInsert.Parameters.AddWithValue("@fechaHora", DateTime.Now);
                            cmdInsert.Parameters.AddWithValue("@pago", "01=EFECTIVO");
                            cmdInsert.ExecuteNonQuery();
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error al registrar el retiro: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                // =========================================================
                // IMPRESIÓN DEL COMPROBANTE DE RETIRO CON LA CLASE GENÉRICA
                // =========================================================
                DialogResult printResult = MessageBox.Show("¿Desea imprimir el comprobante de retiro?", "Imprimir", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (printResult == DialogResult.Yes)
                {
                    GenericTicketPrinter ticket = new GenericTicketPrinter("", 280);

                    ticket.AddTitle("COMPROBANTE DE EGRESO")
                          .AddText("RETIRO DE CAJA CHICA", true, System.Drawing.StringAlignment.Center)
                          .AddLine()
                          .AddRow("FECHA:", DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"))
                          .AddRow("USUARIO:", !string.IsNullOrEmpty(usuario) ? usuario : "CAJERO")
                          .AddLine()
                          .AddText("CONCEPTO:", true)
                          .AddText(txtConcepto.Text.Trim())
                          .AddSpace(5)
                          .AddRow("MONTO RETIRADO:", $"${monto:N2}", true)
                          .AddLine()
                          .AddSpace(10)
                          // CAMPOS PARA LLENAR A LAPICERO
                          .AddFillField("RECIBI CONFORME (NOMBRE):")
                          .AddSpace(15)
                          .AddFillField("FIRMA DE CONFORMIDAD:")
                          .AddSpace(10)
                          .AddText("Conserve este comprobante para su arqueo.", false, System.Drawing.StringAlignment.Center);

                    ticket.Print(Conexion.impresora);
                }
                MessageBox.Show("Se ha retirado efectivo con exito", "EFECTIVO RETIRADO", MessageBoxButtons.OK, MessageBoxIcon.Information);
                this.Close();
            }
        }

        private void frmSalidas_FormClosing(object sender, FormClosingEventArgs e)
        {
            //frmPrincipal pri = new frmPrincipal();
            //pri.Show();
        }

        private void txtIngreso_KeyPress(object sender, KeyPressEventArgs e)
        {
            CultureInfo cc = System.Threading.Thread.CurrentThread.CurrentCulture;
            if (char.IsNumber(e.KeyChar) || e.KeyChar.ToString() == cc.NumberFormat.NumberDecimalSeparator || Convert.ToInt32(e.KeyChar) == 8)
                e.Handled = false;
            else
                e.Handled = true;
        }

        private void frmSalidas_Load(object sender, EventArgs e)
        {
            AbrirTeclado();
        }
        private void AbrirTeclado()
        {
            string RutaTeclado = @"C:\Jaeger Soft\FreeVK.exe";
            try
            {
                if (File.Exists(RutaTeclado))
                {
                    // Verifica si el proceso YA está corriendo para evitar abrir múltiples instancias
                    if (Process.GetProcessesByName("FreeVK").Length == 0)
                    {
                        Process.Start(RutaTeclado);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error al abrir el teclado: " + ex.Message);
            }
        }
    }
}
