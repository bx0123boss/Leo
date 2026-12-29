using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace JaegerSoft
{
    public partial class frmDetallesPoliza : Form
    {
        private DataSet ds;
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL);
        SqlDataAdapter da;
        SqlCommand cmd;
        double existenciasTotales = 0;
        public string Id;
        public int que;
        public string usuario = "";
        public frmDetallesPoliza()
        {
            InitializeComponent();
        }

        private void frmDetallesPoliza_Load(object sender, EventArgs e)
        {
            ds = new DataSet();
            conectar.Open();
            if (que == 2)
            {
                da = new SqlDataAdapter("select * from productosPoliza2 where IdPoliza='" + Id + "';", conectar);
            }
            else
                da = new SqlDataAdapter("select * from productosPoliza where FolioPoliza='" + lblFolio.Text + "';", conectar);
            da.Fill(ds, "Id");
            dataGridView1.DataSource = ds.Tables["Id"];
            dataGridView1.Columns[7].Visible = false;
            if (usuario == "Invitado")
            {
                button1.Hide();
            }
            if (lblExtra.Text==".00")
            {
                lblExtra.Text = "0.00";
            }
            string[] fecha = lblFechaPoli.Text.Split(' ');
            lblFechaPoli.Text = fecha[0];
            //string extra = lblExtra.Text;
            //lblExtra.Text = extra.ToString();
            //lblTotal.Text = "";
        }

        private void button1_Click(object sender, EventArgs e)
        {
             DialogResult dialogResult = MessageBox.Show("¿Estas seguro de cancelar la poliza?", "Alto!", MessageBoxButtons.YesNo);
             if (dialogResult == DialogResult.Yes)
             {
                 for (int i = 0; i < dataGridView1.RowCount; i++)
                 {
                     cmd = new SqlCommand("INSERT INTO productosPoliza2 VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @id);", conectar);
                     for (int c = 0; c <= 6; c++)
                         cmd.Parameters.AddWithValue("@p" + c, dataGridView1[c, i].Value);
                     cmd.Parameters.AddWithValue("@id", Id);
                     cmd.ExecuteNonQuery();

                     cmd = new SqlCommand("SELECT * FROM Inventario WHERE Id = @id;", conectar);
                     cmd.Parameters.AddWithValue("@id", dataGridView1[0, i].Value.ToString());
                     SqlDataReader reader = cmd.ExecuteReader();
                     if (reader.Read())
                     {
                         existenciasTotales = Convert.ToDouble(Convert.ToString(reader[4].ToString())) - Convert.ToDouble(dataGridView1[2, i].Value.ToString());
                         cmd = new SqlCommand("UPDATE Inventario SET Existencia = @existencia WHERE Id = @id;", conectar);
                         cmd.Parameters.AddWithValue("@existencia", existenciasTotales);
                         cmd.Parameters.AddWithValue("@id", dataGridView1[0, i].Value.ToString());
                         cmd.ExecuteNonQuery();
                         cmd = new SqlCommand("INSERT INTO Kardex (IdProducto, Tipo, Descripcion, ExistenciaAntes, ExistenciaDespues, Fecha) VALUES (@idProd, 'SALIDA', @desc, @antes, @despues, @fecha);", conectar);
                         cmd.Parameters.AddWithValue("@idProd", dataGridView1[2, i].Value.ToString());
                         cmd.Parameters.AddWithValue("@desc", "CANCELACION DE COMPRA FOLIO: " + lblFolio.Text);
                         cmd.Parameters.AddWithValue("@antes", Convert.ToString(reader[4].ToString()));
                         cmd.Parameters.AddWithValue("@despues", existenciasTotales);
                         cmd.Parameters.AddWithValue("@fecha", DateTime.Now);
                         cmd.ExecuteNonQuery();
                     }
                 }
                 cmd = new SqlCommand("INSERT INTO Poliza2 VALUES (@folio, @fechaPoli, @fecha, @monto, @extra, @id);", conectar);
                 cmd.Parameters.AddWithValue("@folio", lblFolio.Text);
                 cmd.Parameters.AddWithValue("@fechaPoli", lblFechaPoli.Text);
                 cmd.Parameters.AddWithValue("@fecha", DateTime.Now);
                 cmd.Parameters.AddWithValue("@monto", lblMonto.Text);
                 cmd.Parameters.AddWithValue("@extra", lblExtra.Text);
                 cmd.Parameters.AddWithValue("@id", Id);
                 cmd.ExecuteNonQuery();
                 //cmd = new SqlCommand("delete from productosPoliza where FolioPoliza='" + dataGridView1[7, 0].Value.ToString() + "';", conectar);
                 //cmd.ExecuteNonQuery();
                 cmd = new SqlCommand("DELETE FROM Poliza WHERE Folio = @folio;", conectar);
                 cmd.Parameters.AddWithValue("@folio", lblFolio.Text);
                 cmd.ExecuteNonQuery();
                 cmd = new SqlCommand("DELETE FROM productosPoliza WHERE FolioPoliza = @folio;", conectar);
                 cmd.Parameters.AddWithValue("@folio", lblFolio.Text);
                 cmd.ExecuteNonQuery();
                 MessageBox.Show("Poliza eliminada correctamente!", "Poliza", MessageBoxButtons.OK, MessageBoxIcon.Information);
                 this.Close();
             }
        }
    }
}
