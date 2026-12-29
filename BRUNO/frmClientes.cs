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
using Microsoft.Office.Interop.Excel;
using System.Globalization;

namespace JaegerSoft
{
    public partial class frmClientes : frmBase
    {
        private DataSet ds;
        //SqlConnection conectar = new SqlConnection(@"Provider=Microsoft.ACE.OLEDB.12.0;Data Source=\\192.168.9.101\Jaeger Soft\Joyeria.accdb");
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL); 
        SqlDataAdapter da;
        SqlCommand cmd;
        public String usuario = "";

        public frmClientes()
        {
            InitializeComponent();
        }

        private void frmClientes_Load(object sender, EventArgs e)
        {
            EstilizarDataGridView(dataGridView1);
            EstilizarBotonPrimario(button1);
            EstilizarBotonPrimario(button2);
            EstilizarBotonPrimario(button3);
            EstilizarBotonPrimario(button4);
            EstilizarBotonPrimario(button5);
            EstilizarBotonPrimario(button6);
            EstilizarBotonPrimario(button8);
            EstilizarBotonPrimario(button9);
            EstilizarBotonPrimario(btnCliente360);
            EstilizarTextBox(textBox1);

            ds = new DataSet();
            conectar.Open();
            da = new SqlDataAdapter("select * from Clientes where Estatus='ACTIVO';", conectar);
            da.Fill(ds, "Id");
            dataGridView1.DataSource = ds.Tables["Id"];
            dataGridView1.Columns[0].Visible = false;
            this.dataGridView1.ReadOnly = true;
            this.dataGridView1.AllowUserToAddRows = false;
            this.dataGridView1.AllowUserToDeleteRows = false;
            double total=0;
            if (usuario == "Invitado")
            {
                lblAdeudo.Hide();
                label2.Hide();
                button3.Hide();
                dataGridView1.Columns[7].Visible = false;
                dataGridView1.Columns[8].Visible = false;
            }
            else
            {
                for (int i = 0; i < dataGridView1.RowCount; i++)
                {
                    total += Convert.ToDouble(dataGridView1[7, i].Value.ToString());
                }
                lblAdeudo.Text = "$" + total.ToString("#,#.00", CultureInfo.InvariantCulture);
            }
            if (dataGridView1.Rows.Count > 0)
            {
                dataGridView1.CurrentCell = dataGridView1.Rows[0].Cells[1];
                dataGridView1.Rows[0].Selected = true;
            }

        }

        private void btnCliente360_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow == null)
            {
                MessageBox.Show("Por favor, seleccione un cliente.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string idCli = dataGridView1[0, dataGridView1.CurrentRow.Index].Value?.ToString() ?? "";
            var frm = new frmCliente360
            {
                usuario = usuario,
                IdClienteInicial = idCli
            };
            frm.Show();
        }  



        private void button1_Click(object sender, EventArgs e)
        {
            frmAgregarClientes agregar = new frmAgregarClientes();
            agregar.Text = "Agregar";
            agregar.Show();
            this.Close();
        }

        private void dataGridView1_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {

        }

        private void textBox1_TextChanged(object sender, EventArgs e)
        {
            if (textBox1.Text == "")
            {
                ds = new DataSet();
                da = new SqlDataAdapter("select * from Clientes ORDER BY Nombre and Estatus='ACTIVO';", conectar);
                da.Fill(ds, "Id");
                dataGridView1.DataSource = ds.Tables["Id"];
                dataGridView1.Columns[0].Visible = false;
            }
            else
            {

                ds = new DataSet();
                da = new SqlDataAdapter("select * from Clientes where Estatus='ACTIVO' and Nombre LIKE '%" + textBox1.Text + "%' ORDER BY Nombre ;", conectar);
                da.Fill(ds, "Id");
                dataGridView1.DataSource = ds.Tables["Id"];
                dataGridView1.Columns[0].Visible = false;
            }
        }

        private void button3_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow == null)
            {
                MessageBox.Show("Por favor, seleccione un cliente para eliminar.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult dialogResult = MessageBox.Show("¿Estas seguro de elimiar al cliente?", "Alto!", MessageBoxButtons.YesNo);
            if (dialogResult == DialogResult.Yes)
            {
                cmd = new SqlCommand("UPDATE Clientes SET Estatus = 'SUSPENDIDO' WHERE Id = @id;", conectar);
                cmd.Parameters.AddWithValue("@id", dataGridView1[0, dataGridView1.CurrentRow.Index].Value.ToString());
                cmd.ExecuteNonQuery();
                MessageBox.Show("Se ha eliminado el cliente con exito", "ELIMINADO", MessageBoxButtons.OK, MessageBoxIcon.Information);
                ds = new DataSet();
                da = new SqlDataAdapter("select * from Clientes where Estatus='ACTIVO';", conectar);
                da.Fill(ds, "Id");
                dataGridView1.DataSource = ds.Tables["Id"];
                dataGridView1.Columns[0].Visible = false;
            }
        }

        private void button7_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow != null && dataGridView1.CurrentRow.Index >= 0)
            {
                frmHistorialAbonos histo = new frmHistorialAbonos();
                histo.lblID.Text = dataGridView1[0, dataGridView1.CurrentRow.Index].Value.ToString();
                histo.lblNombre.Text = dataGridView1[1, dataGridView1.CurrentRow.Index].Value.ToString();
                histo.Show();
                this.Hide();
            }
            else
            {
                MessageBox.Show("Por favor, seleccione un registro de la lista.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void button4_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow != null && dataGridView1.CurrentRow.Index >= 0)
            {
                frmAbonoCliente abonar = new frmAbonoCliente();
                abonar.txtAdeudo.Text = dataGridView1[7, dataGridView1.CurrentRow.Index].Value.ToString();
                abonar.lblID.Text = dataGridView1[0, dataGridView1.CurrentRow.Index].Value.ToString();
                abonar.lblCliente.Text = dataGridView1[1, dataGridView1.CurrentRow.Index].Value.ToString();
                abonar.Show();
                this.Close();
            }
            else
            {
                MessageBox.Show("Por favor, seleccione un registro de la lista.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void button2_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow != null && dataGridView1.CurrentRow.Index >= 0)
            {
                frmAgregarClientes agregar = new frmAgregarClientes();
                agregar.Text = "Editar";
                agregar.button1.Text = "Editar";
                agregar.lblID.Text = dataGridView1[0, dataGridView1.CurrentRow.Index].Value.ToString();
                agregar.txtNombre.Text = dataGridView1[1, dataGridView1.CurrentRow.Index].Value.ToString();
                agregar.txtTelefono.Text = dataGridView1[2, dataGridView1.CurrentRow.Index].Value.ToString();
                agregar.txtDireccion.Text = dataGridView1[3, dataGridView1.CurrentRow.Index].Value.ToString();
                agregar.txtReferencia.Text = dataGridView1[4, dataGridView1.CurrentRow.Index].Value.ToString();
                agregar.txtRFC.Text = dataGridView1[5, dataGridView1.CurrentRow.Index].Value.ToString();
                agregar.txtCorreo.Text = dataGridView1[6, dataGridView1.CurrentRow.Index].Value.ToString();
                agregar.textBox1.Text = dataGridView1[8, dataGridView1.CurrentRow.Index].Value.ToString();
                agregar.txtCP.Text = dataGridView1[11, dataGridView1.CurrentRow.Index].Value.ToString();
                agregar.txtRegimen.Text = dataGridView1[12, dataGridView1.CurrentRow.Index].Value.ToString();
                agregar.txtAdeudo.Enabled = false;
                agregar.Show();
                this.Close();
            }
            else
            {
                MessageBox.Show("Por favor, seleccione un apartado de la lista.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void button5_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow != null && dataGridView1.CurrentRow.Index >= 0)
            {
                frmHistorialCompras histo = new frmHistorialCompras();
                histo.lblID.Text = dataGridView1[0, dataGridView1.CurrentRow.Index].Value.ToString();
                histo.lblNombre.Text = dataGridView1[1, dataGridView1.CurrentRow.Index].Value.ToString();
                histo.adeudo = Convert.ToDouble(dataGridView1[7, dataGridView1.CurrentRow.Index].Value.ToString());
                histo.Show();
                this.Close();
            }
            else
            {
                MessageBox.Show("Por favor, seleccione un registro de la lista.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void button6_Click(object sender, EventArgs e)
        {
            Microsoft.Office.Interop.Excel.Application xla = new Microsoft.Office.Interop.Excel.Application();
            Workbook wb = xla.Workbooks.Add(XlSheetType.xlWorksheet);
            Worksheet ws = (Worksheet)xla.ActiveSheet;

            xla.Visible = true;

            ws.Cells[1, 1] = "PRODUCTO";
            ws.Cells[1, 2] = "ENTRADAS";
            ws.Cells[1, 3] = "FECHA: " + (DateTime.Now.ToShortDateString() + " " + DateTime.Now.ToShortTimeString());
            int linea = dataGridView1.RowCount;
            int cont=0;
            int hoja=0;
            do{
                 if (Convert.ToDouble(dataGridView1[7, cont].Value.ToString()) > 0)
                {
                    ws.Cells[(hoja + 2), 1] = dataGridView1[1, cont].Value.ToString();
                    ws.Cells[(hoja + 2), 2] = "$"+dataGridView1[7, cont].Value.ToString();
                    hoja++;
                }
                
                cont++;
            }while(linea>cont);
               
                
            }

        private void button8_Click(object sender, EventArgs e)
        {
        }

        private void button9_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow != null)
            {
                int idCliente = Convert.ToInt32(dataGridView1.CurrentRow.Cells["Id"].Value);
                string nombreCliente = dataGridView1.CurrentRow.Cells["Nombre"].Value.ToString();

                // Abrimos el panel principal de consignas de ESTE cliente
                frmConsigna frm = new frmConsigna(idCliente, nombreCliente);
                frm.ShowDialog(); // ShowDialog hace que no puedan tocar lo de atrás hasta que terminen
            }
            else
            {
                MessageBox.Show("Por favor seleccione un cliente primero.");
            }
        }
    }
    }

