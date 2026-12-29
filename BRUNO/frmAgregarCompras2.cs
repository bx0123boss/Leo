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
    public partial class frmAgregarCompras2 : Form
    {
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL);
        public string usuario = "";
        SqlCommand cmd;

        public frmAgregarCompras2()
        {
            InitializeComponent();
        }

        private void frmAgregarCompras2_Load(object sender, EventArgs e)
        {
            conectar.Open();
            DataTable dt = new DataTable();
            cmd = new SqlCommand("Select Id from Compras2;", conectar);
            SqlDataAdapter da = new SqlDataAdapter(cmd);
            da.Fill(dt);
            comboBox1.DisplayMember = "Id";
            comboBox1.ValueMember = "Id";
            comboBox1.DataSource = dt;
            cmd = new SqlCommand("select Id,Nombre,Existencia from Inventario;", conectar);
            SqlDataReader reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                dataGridView1.Rows.Add(reader[0].ToString(), reader[1].ToString(), reader[2].ToString(), "0", reader[2].ToString());
            }
            cmbProveedor.SelectedIndex = 0;
            lblUser.Text = usuario;
        }

        private void dataGridView1_CellValidating(object sender, DataGridViewCellValidatingEventArgs e)
        {
            DataGridViewColumn col = dataGridView1.Columns[e.ColumnIndex] as DataGridViewColumn;
            char punto = '.';

            if (col.Name == "Movimiento")
            {
                DataGridViewTextBoxCell cell = dataGridView1[e.ColumnIndex, e.RowIndex] as DataGridViewTextBoxCell;
                if (cell != null)
                {
                    char[] chars = e.FormattedValue.ToString().ToCharArray();
                    foreach (char c in chars)
                    {
                        if (c == punto)
                        {

                        }
                        else if (char.IsDigit(c) == false)
                        {
                            MessageBox.Show("Solo puedes introducir números", "Alto", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            e.Cancel = true;

                            break;
                        }
                    }
                }
            }
        }

        private void dataGridView1_CellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            double valorActual = Convert.ToDouble(dataGridView1[2, e.RowIndex].Value.ToString());
            double valor = Convert.ToDouble(dataGridView1[3, e.RowIndex].Value.ToString());
            double valorNuevo = 0;
            switch (cmbProveedor.SelectedIndex)
            {
                case 0:
                    valorNuevo = valorActual + valor;
                    break;
                case 1:
                    valorNuevo = valorActual - valor;
                    break;
                case 2:
                    valorNuevo = valorActual + valor;
                    break;
            }
            dataGridView1[4, e.RowIndex].Value = valorNuevo;
        }

        private void cmbProveedor_SelectedIndexChanged(object sender, EventArgs e)
        {
            for (int i = 0; i < dataGridView1.RowCount; i++)
            {
                double valorActual = Convert.ToDouble(dataGridView1[2, i].Value.ToString());
                double valor = Convert.ToDouble(dataGridView1[3, i].Value.ToString());
                double valorNuevo = 0;
                switch (cmbProveedor.SelectedIndex)
                {
                    case 0:
                        valorNuevo = valorActual + valor;
                        break;
                    case 1:
                        valorNuevo = valorActual - valor;
                        break;
                    case 2:
                        valorNuevo = valorActual + valor;
                        break;
                }
                dataGridView1[4, i].Value = valorNuevo;
            }
            if (cmbProveedor.SelectedIndex == 0)
            {
                comboBox1.Visible = false;
                label1.Visible = false;
            }
            else
            {
                comboBox1.Visible = true;
                label1.Visible = true;
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            string movimiento = cmbProveedor.Text;
            string relacion = "";
            if (cmbProveedor.SelectedIndex != 0)
            {
                relacion = comboBox1.Text;
            }
            cmd = new SqlCommand("INSERT INTO Compras2 (Movimiento, Fecha, Capturo, Relacion) VALUES (@mov, @fecha, @capturo, @relacion);", conectar);
            cmd.Parameters.AddWithValue("@mov", movimiento);
            cmd.Parameters.AddWithValue("@fecha", DateTime.Now);
            cmd.Parameters.AddWithValue("@capturo", usuario);
            cmd.Parameters.AddWithValue("@relacion", relacion);
            cmd.ExecuteNonQuery();
            string idInsertado = "";
            cmd = new SqlCommand("select @@IDENTITY;", conectar);
            SqlDataReader reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                idInsertado = reader[0].ToString();
            }
            using (var trans = conectar.BeginTransaction())
            {
                try
                {
                    DateTime ahora = DateTime.Now;
                    for (int i = 0; i < dataGridView1.RowCount; i++)
                    {
                        string id = dataGridView1[0, i].Value.ToString();
                        string nombre = dataGridView1[1, i].Value.ToString();
                        decimal mov = Convert.ToDecimal(dataGridView1[3, i].Value);

                        bool manejaInventario = true;
                        decimal existenciaRealAntes = Convert.ToDecimal(dataGridView1[2, i].Value);
                        using (var cmdSel = new SqlCommand("SELECT Existencia, ManejaInventario FROM Inventario WHERE Id = @id;", conectar, trans))
                        {
                            cmdSel.Parameters.AddWithValue("@id", id);
                            using (var rd = cmdSel.ExecuteReader())
                            {
                                if (rd.Read())
                                {
                                    existenciaRealAntes = Convert.ToDecimal(rd["Existencia"]);
                                    if (rd["ManejaInventario"] != DBNull.Value)
                                        manejaInventario = Convert.ToBoolean(rd["ManejaInventario"]);
                                }
                            }
                        }

                        decimal existenciaRealDespues = existenciaRealAntes + mov;
                        if (manejaInventario)
                        {
                            using (var cmdUpd = new SqlCommand("UPDATE Inventario SET Existencia = Existencia + @mov WHERE Id = @id AND ManejaInventario = 1;", conectar, trans))
                            {
                                cmdUpd.Parameters.AddWithValue("@mov", mov);
                                cmdUpd.Parameters.AddWithValue("@id", id);
                                cmdUpd.ExecuteNonQuery();
                            }
                            using (var cmdKardex = new SqlCommand("INSERT INTO Kardex (IdProducto, Tipo, Descripcion, ExistenciaAntes, ExistenciaDespues, Fecha, Precio) VALUES (@id, 'ENTRADA', @desc, @antes, @despues, @fecha, 'NA');", conectar, trans))
                            {
                                cmdKardex.Parameters.AddWithValue("@id", id);
                                cmdKardex.Parameters.AddWithValue("@desc", "EXISTENCIA POR: " + movimiento + ", FOLIO: " + idInsertado);
                                cmdKardex.Parameters.AddWithValue("@antes", existenciaRealAntes);
                                cmdKardex.Parameters.AddWithValue("@despues", existenciaRealDespues);
                                cmdKardex.Parameters.AddWithValue("@fecha", ahora);
                                cmdKardex.ExecuteNonQuery();
                            }
                        }

                        using (var cmdMov = new SqlCommand("INSERT INTO ComprasMovimientos (Folio, IdProducto, Nombre, ExistenciasAntiguas, Movimiento, ExistenciasActuales, Tipo, Fecha) VALUES (@folio, @id, @nombre, @antes, @mov, @actual, @tipo, @fecha);", conectar, trans))
                        {
                            cmdMov.Parameters.AddWithValue("@folio", idInsertado);
                            cmdMov.Parameters.AddWithValue("@id", id);
                            cmdMov.Parameters.AddWithValue("@nombre", nombre);
                            cmdMov.Parameters.AddWithValue("@antes", existenciaRealAntes);
                            cmdMov.Parameters.AddWithValue("@mov", mov);
                            cmdMov.Parameters.AddWithValue("@actual", existenciaRealDespues);
                            cmdMov.Parameters.AddWithValue("@tipo", movimiento);
                            cmdMov.Parameters.AddWithValue("@fecha", ahora);
                            cmdMov.ExecuteNonQuery();
                        }
                    }

                    trans.Commit();
                }
                catch (Exception ex)
                {
                    trans.Rollback();
                    conectar.Close();
                    MessageBox.Show("Error al registrar el movimiento de inventario: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }
            MessageBox.Show("SE HA AGREGADO AL INVENTARIO CON EXITO", "CERRAR ORDEN", MessageBoxButtons.OK, MessageBoxIcon.Information);
            frmCompras com = new frmCompras();
            com.Show();
            com.usuario = usuario;
            this.Close();
        }

        public void formato(string id, double cant)
        {
            cmd = new SqlCommand("SELECT * FROM invent WHERE idArticulo = @id;", conectar);
            cmd.Parameters.AddWithValue("@id", id);
            SqlDataReader reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                string salida = "";
                string set = "";
                switch (cmbProveedor.SelectedIndex)
                {
                    case 0:
                        salida = "" + (Convert.ToDouble(Convert.ToString(reader[3].ToString())) + cant);
                        set = "entrada";
                        break;
                    case 1:
                        salida = "" + (Convert.ToDouble(Convert.ToString(reader[3].ToString())) - cant);
                        set = "salida";
                        break;
                    case 2:
                        salida = "" + (Convert.ToDouble(Convert.ToString(reader[3].ToString())) + cant);
                        set = "entrada";
                        break;
                }
                cmd = new SqlCommand("UPDATE invent set " + set + "='" + salida + "' Where idArticulo=" + id + ";", conectar);
                cmd.ExecuteNonQuery();
            }
        }
    }
}
