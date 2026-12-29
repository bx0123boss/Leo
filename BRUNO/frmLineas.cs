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
    public partial class frmLineas : Form
    {
        private DataSet ds;
        //SqlConnection conectar = new SqlConnection(@"Provider=Microsoft.ACE.OLEDB.12.0;Data Source=\\192.168.9.101\Jaeger Soft\Joyeria.accdb");
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL); 
        SqlDataAdapter da;
        SqlCommand cmd;

        public frmLineas()
        {
            InitializeComponent();
        }

        private void frmLineas_Load(object sender, EventArgs e)
        {
            ds = new DataSet();
            conectar.Open();
            da = new SqlDataAdapter("select * from Linea;", conectar);
            da.Fill(ds, "Id");
            dataGridView1.DataSource = ds.Tables["Id"];
            //dataGridView1.Columns[0].Visible = false;
        }

        private void button3_Click(object sender, EventArgs e)
        {
            DialogResult dialogResult = MessageBox.Show("¿Estas seguro de elimiar la Linea?", "Alto!", MessageBoxButtons.YesNo);
            if (dialogResult == DialogResult.Yes)
            {
                cmd = new SqlCommand("DELETE FROM Linea WHERE Linea = @linea;", conectar);
                cmd.Parameters.AddWithValue("@linea", dataGridView1[0, dataGridView1.CurrentRow.Index].Value.ToString());
                cmd.ExecuteNonQuery();
                MessageBox.Show("Se ha eliminado la Linea con exito", "Lineas", MessageBoxButtons.OK, MessageBoxIcon.Information);
                ds = new DataSet();
                da = new SqlDataAdapter("select * from Linea;", conectar);
                da.Fill(ds, "Id");
                dataGridView1.DataSource = ds.Tables["Id"];
                dataGridView1.Columns[0].Visible = false;
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            frmAgregarLinea lineas = new frmAgregarLinea();
            lineas.Show();
            this.Close();
        }

        private void button2_Click(object sender, EventArgs e)
        {
            frmAgregarLinea agregar = new frmAgregarLinea();
            agregar.Text = "Editar";
            agregar.line = dataGridView1[0, dataGridView1.CurrentRow.Index].Value.ToString();
            agregar.txtLinea.Text = dataGridView1[0, dataGridView1.CurrentRow.Index].Value.ToString();
            agregar.txtNumero.Text = dataGridView1[1, dataGridView1.CurrentRow.Index].Value.ToString();
            agregar.valor = Convert.ToDouble(dataGridView1[1, dataGridView1.CurrentRow.Index].Value.ToString());
            agregar.Show();
            this.Close();
        }
    }
}
