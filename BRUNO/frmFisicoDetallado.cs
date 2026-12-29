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
    public partial class frmFisicoDetallado : Form
    {
        private DataSet ds;
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL);
        //SqlConnection conectar = new SqlConnection(@"Provider=Microsoft.ACE.OLEDB.12.0;Data Source=\\192.168.9.101\Jaeger Soft\Joyeria.accdb");
        SqlDataAdapter da;
        SqlCommand cmd;
        public string fisico = "";

        public frmFisicoDetallado()
        {
            InitializeComponent();
        }

        private void frmFisicoDetallado_Load(object sender, EventArgs e)
        {
            ds = new DataSet();
            conectar.Open();
            da = new SqlDataAdapter("select * from FisicoDetallado where IdFisico='" + fisico + "';", conectar);
            da.Fill(ds, "Id");
            dataGridView1.DataSource = ds.Tables["Id"];
            dataGridView1.Columns[0].Visible = false;
            dataGridView1.Columns[6].Visible = false;
        }

        private void frmFisicoDetallado_FormClosing(object sender, FormClosingEventArgs e)
        {
            frmInventariosFisicos inv = new frmInventariosFisicos();
            inv.Show();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            for (int i = 0; i < dataGridView1.RowCount; i++)
            {
                cmd = new SqlCommand("UPDATE inventario SET Existencia = @existencia WHERE Id = @id;", conectar);
                cmd.Parameters.AddWithValue("@existencia", dataGridView1[3, i].Value.ToString());
                cmd.Parameters.AddWithValue("@id", dataGridView1[1, i].Value.ToString());
                cmd.ExecuteNonQuery();
            }
            MessageBox.Show("El inventario se restauro con exito", "Exito!", MessageBoxButtons.OK, MessageBoxIcon.Information);
            this.Close();
        }

        private void dataGridView1_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (dataGridView1.Columns[e.ColumnIndex].Name == "Diferencia" || e.ColumnIndex == 5)
            {
                if (e.Value != null && decimal.TryParse(e.Value.ToString(), out decimal dif))
                {
                    if (dif < 0)
                    {
                        dataGridView1.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.FromArgb(255, 200, 200);
                    }
                    else if (dif > 0)
                    {
                        dataGridView1.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.FromArgb(255, 255, 200);
                    }
                    else
                    {
                        dataGridView1.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.FromArgb(200, 255, 200);
                    }
                }
            }
        }
    }
}
