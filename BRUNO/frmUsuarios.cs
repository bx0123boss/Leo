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
    public partial class frmUsuarios : frmBase
    {
        private DataSet ds;
        //SqlConnection conectar = new SqlConnection(@"Provider=Microsoft.ACE.OLEDB.12.0;Data Source=\\192.168.9.101\Jaeger Soft\Joyeria.accdb");
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL);
        SqlDataAdapter da;
        SqlCommand cmd;
        public String usuario = "";

        public frmUsuarios()
        {
            InitializeComponent();
        }

        private void frmUsuarios_Load(object sender, EventArgs e)
        {
            EstilizarDataGridView(this.dataGridView1);

            EstilizarBotonPrimario(this.button1);    // Botón "Agregar"
            EstilizarBotonPeligro(this.button2);     // Botón "Eliminar"
            EstilizarBotonAdvertencia(this.button3); // Botón "Editar Contraseña"

            ds = new DataSet();
            conectar.Open();
            da = new SqlDataAdapter("select * from Usuarios;", conectar);
            da.Fill(ds, "Id");
            dataGridView1.DataSource = ds.Tables["Id"];
            dataGridView1.Columns[0].Visible = false;
            dataGridView1.Columns[2].Visible = false;
            dataGridView1.ReadOnly = true;
        }

        private void button1_Click(object sender, EventArgs e)
        {
            frmAgregarUsuario ad = new frmAgregarUsuario();
            ad.Show();
            this.Close();
        }

        private void button2_Click(object sender, EventArgs e)
        {
            if (dataGridView1[1, dataGridView1.CurrentRow.Index].Value.ToString() == "Administrador")
            {
                MessageBox.Show("NOMBRE DE USUARIO RESERVADO", "ERROR", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            else
            {
                DialogResult dialogResult = MessageBox.Show("¿Estas seguro de elimiar al usuario?", "Alto!", MessageBoxButtons.YesNo, MessageBoxIcon.Hand);
                if (dialogResult == DialogResult.Yes)
                {
                    cmd = new SqlCommand("DELETE FROM Usuarios WHERE Id = @id;", conectar);
                    cmd.Parameters.AddWithValue("@id", dataGridView1[0, dataGridView1.CurrentRow.Index].Value.ToString());
                    cmd.ExecuteNonQuery();
                    MessageBox.Show("Se ha eliminado el usuario con exito", "ELIMINADO", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    ds = new DataSet();
                    da = new SqlDataAdapter("select * from Usuarios;", conectar);
                    da.Fill(ds, "Id");
                    dataGridView1.DataSource = ds.Tables["Id"];
                    dataGridView1.Columns[0].Visible = false;
                    dataGridView1.Columns[2].Visible = false;
                }
                else if (dialogResult == DialogResult.No)
                {
                    //do something else
                }
            }
        }

        private void button3_Click(object sender, EventArgs e)
        {
            frmAgregarUsuario ad = new frmAgregarUsuario();
            ad.Text = "Editar";
            ad.txtUsuario.Text = dataGridView1[1, dataGridView1.CurrentRow.Index].Value.ToString();
            ad.txtUsuario.Enabled = false;
            ad.cmbTipo.Text = dataGridView1[3, dataGridView1.CurrentRow.Index].Value.ToString();
            ad.cmbTipo.Enabled = false;
            ad.idUsuario = dataGridView1[0, dataGridView1.CurrentRow.Index].Value.ToString();
            ad.Show();
            this.Close();
        }

        private void button4_Click(object sender, EventArgs e)
        {
            frmAsignarPermisos ad = new frmAsignarPermisos();
            ad.NombreUsuarioSeleccionado = dataGridView1[1, dataGridView1.CurrentRow.Index].Value.ToString();
            ad.IdUsuarioSeleccionado = dataGridView1[0, dataGridView1.CurrentRow.Index].Value.ToString();
            ad.ShowDialog();
        }
    }
}
