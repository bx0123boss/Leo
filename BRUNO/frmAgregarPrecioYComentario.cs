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
    public partial class frmAgregarPrecioYComentario : Form
    {
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL); 
        //SqlConnection conectar = new SqlConnection(@"Provider=Microsoft.ACE.OLEDB.12.0;Data Source=\\192.168.9.101\Jaeger Soft\Joyeria.accdb");
        SqlCommand cmd;
        public frmAgregarPrecioYComentario()
        {
            InitializeComponent();
            conectar.Open();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            cmd = new SqlCommand("UPDATE Servicios SET Comentarios = @comentarios, CostoReal = @costoReal WHERE Folio = @folio;", conectar);
            cmd.Parameters.AddWithValue("@comentarios", txtComentario.Text);
            cmd.Parameters.AddWithValue("@costoReal", txtFinal.Text);
            cmd.Parameters.AddWithValue("@folio", lblFolio.Text);
            //MessageBox.Show("UPDATE Servicios set Comentarios='" + txtComentario.Text + "', CostoReal='" + txtFinal.Text + "' where Folio='" + lblFolio.Text + "';");
            cmd.ExecuteNonQuery();
            MessageBox.Show("Se han agregado los comentarios y el precio final con exito", "AGREGADO", MessageBoxButtons.OK, MessageBoxIcon.Information);
            this.Close();
        }

        private void frmAgregarPrecioYComentario_FormClosing(object sender, FormClosingEventArgs e)
        {
            frmServicios servi = new frmServicios();
            servi.Show();
        }
    }
}
