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
    public partial class frmListaPendientes : Form
    {
        private DataSet ds;
        //SqlConnection conectar = new SqlConnection(@"Provider=Microsoft.ACE.OLEDB.12.0;Data Source=\\192.168.9.101\Jaeger Soft\Joyeria.accdb");
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL); 
        SqlDataAdapter da;
        SqlCommand cmd;
        public frmListaPendientes()
        {
            InitializeComponent();
        }

        private void frmListaPendientes_Load(object sender, EventArgs e)
        {
            ds = new DataSet();
            conectar.Open();
            da = new SqlDataAdapter("select * from VentasApartados where Estatus='PENDIENTE';", conectar);
            da.Fill(ds, "Id");
            dataGridView1.DataSource = ds.Tables["Id"];
            dataGridView1.Columns[0].Visible = false;
            dataGridView1.Columns[2].Visible = false;
            dataGridView1.Columns[5].Visible = false;
            dataGridView1.Columns[6].Visible = false;
            dataGridView1.Columns[8].Visible = false;
        }

        private void frmListaPendientes_FormClosing(object sender, FormClosingEventArgs e)
        {
            frmApartados part = new frmApartados();
            part.Show();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            try
            {
            cmd = new SqlCommand("SELECT * FROM Inventario WHERE Id = @id;", conectar);
            cmd.Parameters.AddWithValue("@id", dataGridView1[2, dataGridView1.CurrentRow.Index].Value.ToString());
            SqlDataReader reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                double existencia = Convert.ToDouble(Convert.ToString(reader[4].ToString())) - Convert.ToDouble(dataGridView1[3, dataGridView1.CurrentRow.Index].Value.ToString());
                if (existencia >= 0)
                {
                    cmd = new SqlCommand("UPDATE Inventario SET Existencia = @existencia, FechaUltimaVenta = GETDATE() WHERE Id = @id;", conectar);
                    cmd.Parameters.AddWithValue("@existencia", existencia);
                    cmd.Parameters.AddWithValue("@id", dataGridView1[2, dataGridView1.CurrentRow.Index].Value.ToString());
                    cmd.ExecuteNonQuery();
                    cmd = new SqlCommand("UPDATE VentasApartados SET Estatus = 'DESCONTADO DE INVENTARIO' WHERE Id = @id;", conectar);
                    cmd.Parameters.AddWithValue("@id", dataGridView1[0, dataGridView1.CurrentRow.Index].Value.ToString());
                    cmd.ExecuteNonQuery();
                    cmd = new SqlCommand("INSERT INTO Kardex (IdProducto, Tipo, Descripcion, ExistenciaAntes, ExistenciaDespues, Fecha) VALUES (@idProd, 'SALIDA', @desc, @antes, @despues, @fecha);", conectar);
                    cmd.Parameters.AddWithValue("@idProd", dataGridView1[2, dataGridView1.CurrentRow.Index].Value.ToString());
                    cmd.Parameters.AddWithValue("@desc", "APARTADO DE ARTICULO FOLIO: " + dataGridView1[1, dataGridView1.CurrentRow.Index].Value.ToString());
                    cmd.Parameters.AddWithValue("@antes", Convert.ToString(reader[4].ToString()));
                    cmd.Parameters.AddWithValue("@despues", existencia);
                    cmd.Parameters.AddWithValue("@fecha", DateTime.Now);
                    cmd.ExecuteNonQuery();
                    MessageBox.Show("PRODUCTO DESCONTADO DE INVENTARIO", "DESCONTADO", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    ds = new DataSet();
                    da = new SqlDataAdapter("select * from VentasApartados where Estatus='PENDIENTE';", conectar);
                    da.Fill(ds, "Id");
                    dataGridView1.DataSource = ds.Tables["Id"];
                    dataGridView1.Columns[0].Visible = false;
                    dataGridView1.Columns[2].Visible = false;
                    dataGridView1.Columns[5].Visible = false;
                    dataGridView1.Columns[6].Visible = false;
                    dataGridView1.Columns[8].Visible = false;
                }
                else
                {
                    MessageBox.Show("El producto no tiene las exitencias necesarias para descontar este producto, verifique sus inventarios", "Alto", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            
            }
            }
            catch (Exception)
            {

            }
        }
    }
}
