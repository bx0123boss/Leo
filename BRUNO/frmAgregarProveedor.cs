using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Data.SqlClient;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace JaegerSoft
{
    public partial class frmAgregarProveedor : Form
    {
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL); 
        //SqlConnection conectar = new SqlConnection(@"Provider=Microsoft.ACE.OLEDB.12.0;Data Source=\\192.168.9.101\Jaeger Soft\Joyeria.accdb");
        SqlCommand cmd;
        public bool buscar = false;
        public string Nombre { get; set; }
        public frmAgregarProveedor()
        {
            InitializeComponent();
            conectar.Open();
        }

        private void label7_Click(object sender, EventArgs e)
        {

        }

        private void button1_Click(object sender, EventArgs e)
        {

            if (this.Text == "Agregar")
            {
                cmd = new SqlCommand("INSERT INTO Proveedores (Nombre, RFC, Direccion, Telefono, Correo, Referencia, Clave, Adeudo) VALUES (@nombre, @rfc, @dir, @tel, @correo, @ref, @clave, '0');", conectar);
                cmd.Parameters.AddWithValue("@nombre", txtNombre.Text);
                cmd.Parameters.AddWithValue("@rfc", txtRFC.Text);
                cmd.Parameters.AddWithValue("@dir", txtDireccion.Text);
                cmd.Parameters.AddWithValue("@tel", txtTelefono.Text);
                cmd.Parameters.AddWithValue("@correo", txtCorreo.Text);
                cmd.Parameters.AddWithValue("@ref", txtReferencia.Text);
                cmd.Parameters.AddWithValue("@clave", textBox1.Text);
                cmd.ExecuteNonQuery();
                MessageBox.Show("Se ha agregado el cliente con exito", "AGREGADO", MessageBoxButtons.OK, MessageBoxIcon.Information);
                if (buscar)
                {
                     Nombre = txtNombre.Text;
                    this.DialogResult = System.Windows.Forms.DialogResult.OK;
                }
                else
                {
                    this.Close();
                    frmProveedores cliente = new frmProveedores();
                    cliente.Show();
                }
            }
            else
            {
                cmd = new SqlCommand("UPDATE Proveedores SET Nombre = @nombre, Telefono = @tel, Direccion = @dir, Referencia = @ref, RFC = @rfc, Correo = @correo, Clave = @clave WHERE Id = @id;", conectar);
                cmd.Parameters.AddWithValue("@nombre", txtNombre.Text);
                cmd.Parameters.AddWithValue("@tel", txtTelefono.Text);
                cmd.Parameters.AddWithValue("@dir", txtDireccion.Text);
                cmd.Parameters.AddWithValue("@ref", txtReferencia.Text);
                cmd.Parameters.AddWithValue("@rfc", txtRFC.Text);
                cmd.Parameters.AddWithValue("@correo", txtCorreo.Text);
                cmd.Parameters.AddWithValue("@clave", textBox1.Text);
                cmd.Parameters.AddWithValue("@id", lblID.Text);
                cmd.ExecuteNonQuery();
                MessageBox.Show("Se ha actualizado el cliente con exito", "AGREGADO", MessageBoxButtons.OK, MessageBoxIcon.Information);
                this.Close();
            }
           
        }

        private void frmAgregarProveedor_Load(object sender, EventArgs e)
        {

        }

        private void frmAgregarProveedor_FormClosing(object sender, FormClosingEventArgs e)
        {
        }

        private void txtTelefono_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsNumber(e.KeyChar) && !char.IsWhiteSpace(e.KeyChar) && e.KeyChar != '\b')
            {
                e.Handled = true;
            }
        }
    }
}
