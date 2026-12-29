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
    public partial class frmUnidades : Form
    {
        private DataSet ds;
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL);
        SqlDataAdapter da;
        SqlCommand cmd;
        public frmUnidades()
        {
            InitializeComponent();
        }

        private void frmUnidades_Load(object sender, EventArgs e)
        {
            ds = new DataSet();
            conectar.Open();
            da = new SqlDataAdapter("select * from Unidades;", conectar);
            da.Fill(ds, "Id");
            dataGridView1.DataSource = ds.Tables["Id"];
            dataGridView1.Columns[0].Visible = false;
        }

        private void button1_Click(object sender, EventArgs e)
        {
            frmAgregarUnidad un = new frmAgregarUnidad();
            un.Show();
            this.Close();
        }

        private void button2_Click(object sender, EventArgs e)
        {
            frmAgregarUnidad un = new frmAgregarUnidad();
            un.id = dataGridView1[0, dataGridView1.CurrentRow.Index].Value.ToString();
            un.txtNombre.Text = dataGridView1[1, dataGridView1.CurrentRow.Index].Value.ToString();
            un.txtAbrev.Text = dataGridView1[2, dataGridView1.CurrentRow.Index].Value.ToString();
            un.Text = "Editar Unidad";
            un.Show();
            this.Close();
        }

        private void button3_Click(object sender, EventArgs e)
        {
            DialogResult dialogResult = MessageBox.Show("¿Estas seguro de elimiar la unidad de medida?", "Alto!", MessageBoxButtons.YesNo);
            if (dialogResult == DialogResult.Yes)
            {
                cmd = new SqlCommand("UPDATE Inventario SET Uni = 'NA' WHERE Uni = @uni;", conectar);
                cmd.Parameters.AddWithValue("@uni", dataGridView1[1, dataGridView1.CurrentRow.Index].Value.ToString());
                cmd.ExecuteNonQuery();
                cmd = new SqlCommand("DELETE FROM Unidades WHERE Id = @id;", conectar);
                cmd.Parameters.AddWithValue("@id", dataGridView1[0, dataGridView1.CurrentRow.Index].Value.ToString());
                cmd.ExecuteNonQuery();
                MessageBox.Show("Se ha eliminado la unidad de medida con exito", "ELIMINADO", MessageBoxButtons.OK, MessageBoxIcon.Information);
                ds = new DataSet();
                da = new SqlDataAdapter("select * from Unidades;", conectar);
                da.Fill(ds, "Id");
                dataGridView1.DataSource = ds.Tables["Id"];
                dataGridView1.Columns[0].Visible = false;
            }
        }
    }
}
