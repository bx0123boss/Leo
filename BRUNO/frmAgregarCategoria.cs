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
    public partial class frmAgregarCategoria : frmBase
    {
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL);
        SqlCommand cmd;
        public bool Editar { get; set; }
        public int Id { get; set; }
        public string Nombre { get; set; }
        public frmAgregarCategoria()
        {
            InitializeComponent();
        }

        

        private void button1_Click(object sender, EventArgs e)
        {
            conectar.Open();
            if (Editar)
            {
                using (var cmdInv = new SqlCommand("UPDATE Inventario SET Categoria = @nuevo WHERE Categoria = @anterior;", conectar))
                {
                    cmdInv.Parameters.AddWithValue("@nuevo", txtNombre.Text);
                    cmdInv.Parameters.AddWithValue("@anterior", Nombre);
                    cmdInv.ExecuteNonQuery();
                }
                using (var cmdCat = new SqlCommand("UPDATE Categorias SET Nombre = @nombre WHERE Id = @id;", conectar))
                {
                    cmdCat.Parameters.AddWithValue("@nombre", txtNombre.Text);
                    cmdCat.Parameters.AddWithValue("@id", Id);
                    cmdCat.ExecuteNonQuery();
                }
            }
            else
            {
                using (var cmdIns = new SqlCommand("INSERT INTO Categorias (Nombre) VALUES (@nombre);", conectar))
                {
                    cmdIns.Parameters.AddWithValue("@nombre", txtNombre.Text);
                    cmdIns.ExecuteNonQuery();
                }
            }
            if (!Editar)
                MessageBox.Show("Se ha agregado la categoría con exito", "EXITO", MessageBoxButtons.OK, MessageBoxIcon.Information);
            else
                MessageBox.Show("Se ha editado la categoría con exito", "EXITO", MessageBoxButtons.OK, MessageBoxIcon.Information);
            this.Close();
        }
        private void frmAgregarCategoria_Load(object sender, EventArgs e)
        {
            if (Editar)
            {
                this.Text = "Editar Categoría";
            }
            EstilizarBotonPrimario(button1);
            EstilizarTextBox(txtNombre);
        }
    }
}
