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
    public partial class frmAgregarUsuario : Form
    {
        public string idUsuario;
        public frmAgregarUsuario()
        {
            InitializeComponent();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            if (txtPass.Text == textBox1.Text)
            {
                if (txtUsuario.Text != "Administrador")
                {
                    if (cmbTipo.Text != "" && txtUsuario.Text != "" && txtPass.Text != "")
                    {
                        string usuario = txtUsuario.Text.Trim();
                        string passHash = PasswordHasher.Hash(txtPass.Text);

                        try
                        {
                            using (var con = new SqlConnection(Conexion.CadSQL))
                            {
                                con.Open();
                                int valor;
                                using (var cmdCount = new SqlCommand("SELECT COUNT(*) FROM Usuarios WHERE Usuario = @usuario;", con))
                                {
                                    cmdCount.Parameters.AddWithValue("@usuario", usuario);
                                    valor = Convert.ToInt32(cmdCount.ExecuteScalar());
                                }

                                if (valor == 0)
                                {
                                    using (var cmdIns = new SqlCommand("INSERT INTO Usuarios (Usuario, Contraseña, Tipo) VALUES (@usuario, @pass, @tipo);", con))
                                    {
                                        cmdIns.Parameters.AddWithValue("@usuario", usuario);
                                        cmdIns.Parameters.AddWithValue("@pass", passHash);
                                        cmdIns.Parameters.AddWithValue("@tipo", cmbTipo.Text);
                                        cmdIns.ExecuteNonQuery();
                                    }
                                    MessageBox.Show("Se ha agregado el usuario con exito", "Agregar Usuario", MessageBoxButtons.OK, MessageBoxIcon.Information);
                                    frmUsuarios user = new frmUsuarios();
                                    user.Show();
                                    this.Close();
                                }
                                else if (this.Text != "Editar")
                                {
                                    MessageBox.Show("Ya existe un usuario con ese nombre de usuario", "ERROR", MessageBoxButtons.OK, MessageBoxIcon.Error);
                                    txtUsuario.Clear();
                                    txtPass.Clear();
                                    textBox1.Clear();
                                }
                                else
                                {
                                    using (var cmdUpd = new SqlCommand("UPDATE Usuarios SET Contraseña = @pass WHERE Id = @id AND Usuario = @usuario;", con))
                                    {
                                        cmdUpd.Parameters.AddWithValue("@pass", passHash);
                                        cmdUpd.Parameters.AddWithValue("@id", idUsuario);
                                        cmdUpd.Parameters.AddWithValue("@usuario", usuario);
                                        cmdUpd.ExecuteNonQuery();
                                    }
                                    MessageBox.Show("Se ha editado el usuario con exito", "Editar", MessageBoxButtons.OK, MessageBoxIcon.Information);
                                    frmUsuarios user = new frmUsuarios();
                                    user.Show();
                                    this.Close();
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show("Error al guardar el usuario: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                    else
                    {
                        MessageBox.Show("Seleccione un tipo de usuario", "ERROR", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
                else
                {
                    MessageBox.Show("NOMBRE DE USUARIO RESERVADO", "ERROR", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    txtUsuario.Focus();
                    txtUsuario.Clear();
                }
            }
            else
            {
                MessageBox.Show("Las contraseñas no coinciden", "ERROR", MessageBoxButtons.OK, MessageBoxIcon.Error);
                txtPass.Clear();
                textBox1.Clear();
                txtPass.Focus();
            }
        }

        private void frmAgregarUsuario_Load(object sender, EventArgs e)
        {
        }
    }
}
