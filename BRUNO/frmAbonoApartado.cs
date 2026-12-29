using LibPrintTicket;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace JaegerSoft
{
    public partial class frmAbonoApartado : frmBase
    {
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL);             
        //SqlConnection conectar = new SqlConnection(@"Provider=Microsoft.ACE.OLEDB.12.0;Data Source=\\192.168.9.101\Jaeger Soft\Joyeria.accdb");
        SqlCommand cmd;
        public double abonado;
        public int idCliente;
        public frmAbonoApartado()
        {
            InitializeComponent();
        }

        private void frmAbonoApartado_Load(object sender, EventArgs e)
        {
            cmbPago.SelectedIndex = 0; 
            conectar.Open();
            EstilizarTextBox(txtAbono);
            EstilizarTextBox(txtAdeudo);
            EstilizarTextBox(txtRestante);
            EstilizarComboBox(cmbPago);
            EstilizarBotonPrimario(button1);
        }

        private void txtAbono_Layout(object sender, LayoutEventArgs e)
        {
            

        }

        private void txtAbono_Leave(object sender, EventArgs e)
        {
            try
            {
                if ((Convert.ToDouble(txtAdeudo.Text) - Convert.ToDouble(txtAbono.Text)) < 0)
                {
                    MessageBox.Show("Ingrese una cantidad valida", "ALTO", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    txtAbono.Clear();
                    txtAbono.Focus();
                }
                else
                {
                    txtRestante.Text = "" + (Convert.ToDouble(txtAdeudo.Text) - Convert.ToDouble(txtAbono.Text));
                    abonado = abonado + Convert.ToDouble(txtAbono.Text);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ingrese una cantidad valida", "ALTO", MessageBoxButtons.OK, MessageBoxIcon.Error);
                txtAbono.Clear();
                txtAbono.Focus();
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            Ticket ticket = new Ticket();
            ticket.MaxChar = 34;
            ticket.FontSize = 9;
            ticket.HeaderImage = Image.FromFile("C:\\Jaeger Soft\\logo.jpg");
            ticket.AddHeaderLine("********  NOTA DE ABONO  *******");
            //jalar datos de ticket
            for (int i = 0; i < Conexion.datosTicket.Length; i++)
            {
                ticket.AddHeaderLine(Conexion.datosTicket[i]);
            }
            ticket.AddHeaderLine("METODO DE PAGO:");
            ticket.AddHeaderLine(cmbPago.Text);
            ticket.AddHeaderLine("FOLIO: " + lblFolio.Text);
            ticket.AddSubHeaderLine("FECHA Y HORA:");
            ticket.AddSubHeaderLine(DateTime.Now.ToShortDateString() + " " + DateTime.Now.ToShortTimeString());
            ticket.AddItem("", "ADEUDO", "$" + txtAdeudo.Text);
            ticket.AddItem("", "ABONO", "$" + txtAbono.Text);
            ticket.AddItem("", "S. INSOLUTO", "$" + txtRestante.Text);
            using (var cmdUpd = new SqlCommand("UPDATE Apartados SET Restante = @restante, Abono = @abono WHERE Id = @id;", conectar))
            {
                cmdUpd.Parameters.AddWithValue("@restante", txtRestante.Text);
                cmdUpd.Parameters.AddWithValue("@abono", abonado);
                cmdUpd.Parameters.AddWithValue("@id", lblID.Text);
                cmdUpd.ExecuteNonQuery();
            }
            using (var cmdCorte = new SqlCommand("INSERT INTO Corte (Concepto, Monto, FechaHora, Pago) VALUES (@concepto, @monto, @fechaHora, @pago);", conectar))
            {
                cmdCorte.Parameters.AddWithValue("@concepto", "Abono a cuenta de Apartado con Folio:  " + lblFolio.Text);
                cmdCorte.Parameters.AddWithValue("@monto", txtAbono.Text);
                cmdCorte.Parameters.AddWithValue("@fechaHora", DateTime.Now);
                cmdCorte.Parameters.AddWithValue("@pago", cmbPago.Text);
                cmdCorte.ExecuteNonQuery();
            }
            using (var cmdAbono = new SqlCommand("INSERT INTO AbonosApartado (Abono, idCliente, Fecha, Folio) VALUES (@abono, @idCliente, @fecha, @folio);", conectar))
            {
                cmdAbono.Parameters.AddWithValue("@abono", txtAbono.Text);
                cmdAbono.Parameters.AddWithValue("@idCliente", idCliente);
                cmdAbono.Parameters.AddWithValue("@fecha", DateTime.Now);
                cmdAbono.Parameters.AddWithValue("@folio", lblFolio.Text);
                cmdAbono.ExecuteNonQuery();
            }
            ticket.PrintTicket(Conexion.impresora);
            MessageBox.Show("Se ha abonado con exito", "EXITO", MessageBoxButtons.OK, MessageBoxIcon.Information);
            frmApartados apart = new frmApartados();
            apart.Show();
            this.Close();
        }

        private void txtAbono_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!(char.IsNumber(e.KeyChar)) && (e.KeyChar != (char)Keys.Back))
            {
                MessageBox.Show("Solo se permiten numeros", "Advertencia", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
                e.Handled = true;
                return;
            }
        }
    }
}
