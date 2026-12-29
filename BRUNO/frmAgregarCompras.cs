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
    public partial class frmAgregarCompras : Form
    {
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL);
        SqlCommand cmd;
        public int folioExp;
        public frmAgregarCompras()
        {
            InitializeComponent();
        }

        private void txtId_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == Convert.ToChar(Keys.Enter))
            {
                using (frmBuscarProductos buscar = new frmBuscarProductos())
                {
                    buscar.textBox1.Text = txtId.Text;
                    buscar.compras = true;
                    if (buscar.ShowDialog() == DialogResult.OK)
                    {
                        double existenciaActual = Convert.ToDouble(txtCantidad.Text) + Convert.ToDouble(buscar.existencia);
                        dataGridView1.Rows.Add(txtCantidad.Text, buscar.producto, buscar.existencia, buscar.ID, buscar.existencia, existenciaActual);                        
                    }
                }
                txtId.Text = "";
                txtCantidad.Clear();
                txtCantidad.Focus();
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            frmAgregarInventario add = new frmAgregarInventario();
            add.Show();
        }

        private void button2_Click(object sender, EventArgs e)
        {
            conectar.Open();
            cmd = new SqlCommand("select Id from Compras ORDER BY Id DESC;", conectar);
            SqlDataReader reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                folioExp = Convert.ToInt32(reader[0].ToString());
                folioExp++;
                txtFolio.Text = folioExp + "";
            }
            using (var trans = conectar.BeginTransaction())
            {
                try
                {
                    DateTime ahora = DateTime.Now;
                    for (int i = 0; i < dataGridView1.RowCount; i++)
                    {
                        string idProd = dataGridView1[3, i].Value.ToString();
                        string nombreProd = dataGridView1[1, i].Value.ToString();
                        decimal cantAntes = Convert.ToDecimal(dataGridView1[4, i].Value);
                        decimal cantNueva = Convert.ToDecimal(dataGridView1[5, i].Value);
                        decimal delta = cantNueva - cantAntes;

                        bool manejaInventario = true;
                        decimal existenciaRealAntes = cantAntes;
                        using (var cmdSel = new SqlCommand("SELECT Existencia, ManejaInventario FROM Inventario WHERE Id = @id;", conectar, trans))
                        {
                            cmdSel.Parameters.AddWithValue("@id", idProd);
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

                        decimal existenciaRealDespues = existenciaRealAntes + delta;
                        if (manejaInventario)
                        {
                            using (var cmdUpd = new SqlCommand("UPDATE Inventario SET Existencia = Existencia + @delta WHERE Id = @id AND ManejaInventario = 1;", conectar, trans))
                            {
                                cmdUpd.Parameters.AddWithValue("@delta", delta);
                                cmdUpd.Parameters.AddWithValue("@id", idProd);
                                cmdUpd.ExecuteNonQuery();
                            }
                            using (var cmdKardex = new SqlCommand("INSERT INTO Kardex (IdProducto, Tipo, Descripcion, ExistenciaAntes, ExistenciaDespues, Fecha) VALUES (@id, 'ENTRADA', @desc, @antes, @despues, @fecha);", conectar, trans))
                            {
                                cmdKardex.Parameters.AddWithValue("@id", idProd);
                                cmdKardex.Parameters.AddWithValue("@desc", "COMPRA DE ARTICULO FOLIO: " + txtFolio.Text);
                                cmdKardex.Parameters.AddWithValue("@antes", existenciaRealAntes);
                                cmdKardex.Parameters.AddWithValue("@despues", existenciaRealDespues);
                                cmdKardex.Parameters.AddWithValue("@fecha", ahora);
                                cmdKardex.ExecuteNonQuery();
                            }
                        }

                        using (var cmdCompC = new SqlCommand("INSERT INTO ComprasC (FolioCompra, IdProducto, CantidadAnterior, CantidadActual, Producto, Fecha) VALUES (@folio, @id, @antes, @actual, @prod, @fecha);", conectar, trans))
                        {
                            cmdCompC.Parameters.AddWithValue("@folio", txtFolio.Text);
                            cmdCompC.Parameters.AddWithValue("@id", idProd);
                            cmdCompC.Parameters.AddWithValue("@antes", existenciaRealAntes);
                            cmdCompC.Parameters.AddWithValue("@actual", existenciaRealDespues);
                            cmdCompC.Parameters.AddWithValue("@prod", nombreProd);
                            cmdCompC.Parameters.AddWithValue("@fecha", ahora);
                            cmdCompC.ExecuteNonQuery();
                        }
                    }

                    using (var cmdComp = new SqlCommand("INSERT INTO Compras (Fecha, Folio, Tipo) VALUES (@fecha, @folio, 'COMPRA');", conectar, trans))
                    {
                        cmdComp.Parameters.AddWithValue("@fecha", ahora);
                        cmdComp.Parameters.AddWithValue("@folio", txtFolio.Text);
                        cmdComp.ExecuteNonQuery();
                    }

                    trans.Commit();
                }
                catch (Exception ex)
                {
                    trans.Rollback();
                    conectar.Close();
                    MessageBox.Show("Error al guardar la compra: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }
            MessageBox.Show("Compra realizada con exito", "COMPRA REALIZADA", MessageBoxButtons.OK, MessageBoxIcon.Information);
            this.Close();            
            frmCompras vent = new frmCompras();
            vent.Show();
        }

        private void txtCantidad_Leave(object sender, EventArgs e)
        {
            try
            {
                if (Convert.ToDouble(txtCantidad.Text) > 0)
                {

                }
                else
                {
                    MessageBox.Show("No puede ingresar valores negativos, favor de verificar", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    txtCantidad.Clear();
                    txtCantidad.Focus();
                }
            }
            catch (Exception)
            { }
        }

        private void txtCantidad_KeyPress(object sender, KeyPressEventArgs e)
        {
            CultureInfo cc = System.Threading.Thread.CurrentThread.CurrentCulture;
            if (char.IsNumber(e.KeyChar) || e.KeyChar.ToString() == cc.NumberFormat.NumberDecimalSeparator)
                e.Handled = false;
            else
                e.Handled = true;
        }
    }
}
