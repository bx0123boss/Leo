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
    public partial class frmAbonoProveedor : frmBase
    {
        private DataSet ds;
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL);
        SqlDataAdapter da;
        public string id;
        SqlCommand cmd;
        public double pesos, dolar, oro;

        public frmAbonoProveedor()
        {
            InitializeComponent();
        }

        private void comboBox2_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (comboBox2.Text == "PESOS (MX)")
            {
                lblPesos.Text = "" + (Convert.ToDouble(lblPesos.Text) - Convert.ToDouble(txtMonto.Text));
                txtMonto.Clear();
                comboBox2.SelectedIndex = 0;
                txtMonto.Focus();
            }
            else if (comboBox2.Text == "DOLAR (EU)")
            {
                lblDolares.Text = "" + (Convert.ToDouble(lblDolares.Text) - Convert.ToDouble(txtMonto.Text));
                txtMonto.Clear();
                comboBox2.SelectedIndex = 0;
                txtMonto.Focus();
            }
            else if (comboBox2.Text == "ORO (GRAMOS)")
            {
                lblOro.Text = "" + (Convert.ToDouble(lblOro.Text) - Convert.ToDouble(txtMonto.Text));
                txtMonto.Clear();
                comboBox2.SelectedIndex = 0;
                txtMonto.Focus();
            }
        }

        private void frmAbonoProveedor_Load(object sender, EventArgs e)
        {
            ds = new DataSet();
            conectar.Open();
            da = new SqlDataAdapter("select * from AbonosProveedores where idProveedor='" + id + "' order by Id desc;", conectar);
            da.Fill(ds, "Id");
            dataGridView2.DataSource = ds.Tables["Id"];
            dataGridView2.Columns[0].Visible = false;
            dataGridView2.Columns[1].Visible = false;
            EstilizarBotonPrimario(button1);
            EstilizarTextBox(txtMonto);
            EstilizarTextBox(textBox1);
        }

        private void button1_Click(object sender, EventArgs e)
        {
            if (Convert.ToDouble(lblPesos.Text) != pesos)
            {
                //PESOS
                cmd = new SqlCommand("INSERT INTO AbonosProveedores (idProveedor, Fecha, Monto, AdeudoActual) VALUES (@idProveedor, @fecha, @monto, @adeudoActual);", conectar);
                cmd.Parameters.AddWithValue("@idProveedor", id);
                cmd.Parameters.AddWithValue("@fecha", DateTime.Now);
                cmd.Parameters.AddWithValue("@monto", pesos - Convert.ToDouble(lblPesos.Text));
                cmd.Parameters.AddWithValue("@adeudoActual", lblActual.Text);
                cmd.ExecuteNonQuery();
            }
            if (Convert.ToDouble(lblDolares.Text) != dolar)
            {
                //DOLAR
                cmd = new SqlCommand("INSERT INTO AbonosProveedores (idProveedor, Fecha, Monto, AdeudoActual) VALUES (@idProveedor, @fecha, @monto, @adeudoActual);", conectar);
                cmd.Parameters.AddWithValue("@idProveedor", id);
                cmd.Parameters.AddWithValue("@fecha", DateTime.Now);
                cmd.Parameters.AddWithValue("@monto", dolar - Convert.ToDouble(lblDolares.Text));
                cmd.Parameters.AddWithValue("@adeudoActual", lblActual.Text);
                cmd.ExecuteNonQuery();
            }
            if (Convert.ToDouble(lblOro.Text) != oro)
            {
                //ORO
                cmd = new SqlCommand("INSERT INTO AbonosProveedores (idProveedor, Fecha, Monto, AdeudoActual) VALUES (@idProveedor, @fecha, @monto, @adeudoActual);", conectar);
                cmd.Parameters.AddWithValue("@idProveedor", id);
                cmd.Parameters.AddWithValue("@fecha", DateTime.Now);
                cmd.Parameters.AddWithValue("@monto", oro - Convert.ToDouble(lblOro.Text));
                cmd.Parameters.AddWithValue("@adeudoActual", lblActual.Text);
                cmd.ExecuteNonQuery();
            }
            cmd = new SqlCommand("UPDATE Proveedores SET AdeudoActual = @actual, AdeudoPesos = @pesos, AdeudoDolares = @dolares, AdeudoOro = @oro WHERE Id = @id;", conectar);
            cmd.Parameters.AddWithValue("@actual", lblActual.Text);
            cmd.Parameters.AddWithValue("@pesos", lblPesos.Text);
            cmd.Parameters.AddWithValue("@dolares", lblDolares.Text);
            cmd.Parameters.AddWithValue("@oro", lblOro.Text);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.ExecuteNonQuery();
            MessageBox.Show("Se ha agregado el adeudo con exito", "AGREGADO", MessageBoxButtons.OK, MessageBoxIcon.Information);
            conectar.Close();
            ds = new DataSet();
            conectar.Open();
            da = new SqlDataAdapter("select * from AbonosProveedores where idProveedor='" + id + "' order by Id desc;", conectar);
            da.Fill(ds, "Id");
            dataGridView2.DataSource = ds.Tables["Id"];
            dataGridView2.Columns[0].Visible = false;
            dataGridView2.Columns[1].Visible = false;
            button1.Enabled = false;
        }

        private void frmAbonoProveedor_FormClosing(object sender, FormClosingEventArgs e)
        {
            frmProveedores prov = new frmProveedores();
            prov.Show();
        }

        private void textBox1_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == Convert.ToChar(Keys.Enter))
            {
                textBox2.Focus();
            }
        }

        private void textBox2_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == Convert.ToChar(Keys.Enter))
            {
                lblActual.Text = "" + (Convert.ToDouble(lblPesos.Text) + (Convert.ToDouble(lblOro.Text) * Convert.ToDouble(textBox2.Text)) + (Convert.ToDouble(lblDolares.Text) * Convert.ToDouble(textBox1.Text)));
            } 
        }

        private void txtAbono_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsNumber(e.KeyChar) && !char.IsWhiteSpace(e.KeyChar) && e.KeyChar != '\b')
            {
                e.Handled = true;
            }
        }

        private void txtAbono_Leave(object sender, EventArgs e)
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
            }
        }

        private void button2_Click(object sender, EventArgs e)
        {
            cmd = new SqlCommand("INSERT INTO AbonosProveedores (idProveedor, Fecha, Monto, AdeudoActual) VALUES (@idProveedor, @fecha, @monto, @adeudoActual);", conectar);
            cmd.Parameters.AddWithValue("@idProveedor", lblID.Text);
            cmd.Parameters.AddWithValue("@fecha", DateTime.Now);
            cmd.Parameters.AddWithValue("@monto", txtAbono.Text);
            cmd.Parameters.AddWithValue("@adeudoActual", txtRestante.Text);
            cmd.ExecuteNonQuery();
            cmd = new SqlCommand("UPDATE Proveedores SET Adeudo = @adeudo WHERE Id = @id;", conectar);
            cmd.Parameters.AddWithValue("@adeudo", txtRestante.Text);
            cmd.Parameters.AddWithValue("@id", lblID.Text);
            cmd.ExecuteNonQuery();
            MessageBox.Show("Se ha abonado con exito", "EXITO", MessageBoxButtons.OK, MessageBoxIcon.Information);
            this.Close();
        }
    }
}
