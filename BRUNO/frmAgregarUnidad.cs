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
    public partial class frmAgregarUnidad : Form
    {
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL);
        SqlCommand cmd;
        public string id;

        public frmAgregarUnidad()
        {
            InitializeComponent();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            
            if (this.Text == "Agregar Unidad")
            {
                if (txtNombre.Text != "" && txtAbrev.Text != "")
                {
                    conectar.Open();
                    cmd = new SqlCommand("INSERT INTO Unidades (Nombre, Abreviatura) VALUES (@nombre, @abrev);", conectar);
                    cmd.Parameters.AddWithValue("@nombre", txtNombre.Text);
                    cmd.Parameters.AddWithValue("@abrev", txtAbrev.Text);
                    cmd.ExecuteNonQuery();
                    MessageBox.Show("Se ha agregado la unidad con exito", "AGREGADO", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    frmUnidades a = new frmUnidades();
                    a.Show();
                    this.Close();
                }
            }
            else
            {
                if (txtNombre.Text != "" && txtAbrev.Text != "")
                {
                    conectar.Open();
                    cmd = new SqlCommand("UPDATE Unidades SET Nombre = @nombre, Abreviatura = @abrev WHERE Id = @id;", conectar);
                    cmd.Parameters.AddWithValue("@nombre", txtNombre.Text);
                    cmd.Parameters.AddWithValue("@abrev", txtAbrev.Text);
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.ExecuteNonQuery();
                    MessageBox.Show("Se ha editado la unidad con exito", "EDITAR", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    frmUnidades a = new frmUnidades();
                    a.Show();
                    this.Close();
                }
            }
            
        }
    }
}
