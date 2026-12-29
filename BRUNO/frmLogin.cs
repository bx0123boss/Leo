using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace JaegerSoft
{
    public partial class frmLogin : frmBase
    {
        public frmLogin()
        {
            InitializeComponent();
            this.DoubleBuffered = true;
            AplicarEstilos();
        }

        private void AplicarEstilos()
        {
            EstilizarComboBox(this.txtUsuario);
            EstilizarTextBox(this.txtContraseña);
            EstilizarBotonPrimario(this.button1);
            button2.FlatStyle = FlatStyle.Flat;
            button2.FlatAppearance.BorderSize = 0;
            label1.BackColor = Color.Transparent;
            label2.BackColor = Color.Transparent;
            pictureBox1.BackColor = Color.Transparent;
            pictureBox2.BackColor = Color.FromArgb(255, 255, 255, 255);
        }

        private void frmLogin_Load(object sender, EventArgs e)
        {
            try
            {
                string rutaImagen = @"C:\Jaeger Soft\w1.jpg";
                if (File.Exists(rutaImagen))
                {
                    this.BackgroundImage = Image.FromFile(rutaImagen);
                }

                using (StreamWriter sw = new StreamWriter(@"MODIFICACION.txt"))
                {
                    sw.WriteLine(DateTime.Now.ToShortDateString() + " ");
                    sw.WriteLine(DateTime.Now.ToShortTimeString());
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Exception: " + ex.Message);
            }

            try
            {
                using (var con = new SqlConnection(Conexion.CadSQL))
                {
                    con.Open();
                    DataTable dt = new DataTable();
                    using (var cmd = new SqlCommand("SELECT Id, Usuario FROM Usuarios ORDER BY Usuario;", con))
                    using (var da = new SqlDataAdapter(cmd))
                    {
                        da.Fill(dt);
                    }
                    txtUsuario.DisplayMember = "Usuario";
                    txtUsuario.ValueMember = "Id";
                    txtUsuario.DataSource = dt;
                    txtUsuario.SelectedIndex = -1;

                    ValidarCajaYLicencia(con);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al conectar con la base de datos: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            this.BackgroundImageLayout = System.Windows.Forms.ImageLayout.Stretch;
            txtUsuario.Focus();
        }

        private void txtUsuario_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == (char)Keys.Enter)
            {
                e.Handled = true;
                txtContraseña.Focus();
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            EjecutarLogin();
        }

        private void txtContraseña_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == (char)Keys.Enter)
            {
                e.Handled = true;
                EjecutarLogin();
            }
        }

        private void EjecutarLogin()
        {
            if ((string.IsNullOrEmpty(txtUsuario.Text) || string.IsNullOrEmpty(txtContraseña.Text)) && !Conexion.PuntoB)
            {
                MessageBox.Show("Por favor, ingresa el usuario y la contraseña.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            else if ((string.IsNullOrEmpty(txtUsuario.Text) || string.IsNullOrEmpty(txtContraseña.Text)) && Conexion.PuntoB)
            {
                frmPrincipal menu = new frmPrincipal();
                menu.IsPuntoB = true;
                menu.Show();
                this.Hide();
                return;
            }

            string usuario = txtUsuario.Text.Trim();
            string idUsuario = null;
            string hashAlmacenado = null;
            string estadoInicio = null;

            try
            {
                using (var con = new SqlConnection(Conexion.CadSQL))
                {
                    con.Open();

                    // 1. Validar credenciales con consulta parametrizada (solo columnas necesarias)
                    using (var cmdUser = new SqlCommand("SELECT Id, Contraseña FROM Usuarios WHERE Usuario = @usuario;", con))
                    {
                        cmdUser.Parameters.AddWithValue("@usuario", usuario);
                        using (var reader = cmdUser.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                idUsuario = reader["Id"].ToString();
                                hashAlmacenado = reader["Contraseña"] != DBNull.Value ? reader["Contraseña"].ToString() : string.Empty;
                            }
                        }
                    }

                    if (idUsuario == null || !PasswordHasher.Verify(txtContraseña.Text, hashAlmacenado))
                    {
                        MessageBox.Show("Contraseña incorrecta, favor de verificar.", "Acceso Denegado", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        txtContraseña.Clear();
                        txtContraseña.Focus();
                        return;
                    }

                    // Guardamos los datos básicos en la Sesión
                    Sesion.IdUsuario = idUsuario;
                    Sesion.NombreUsuario = usuario;
                    Sesion.PermisosActuales.Clear();

                    // 2. Traer permisos asignados de forma parametrizada
                    try
                    {
                        using (var cmdPermisos = new SqlCommand("SELECT Permiso FROM PermisosUsuario WHERE IdUsuario = @idUsuario;", con))
                        {
                            cmdPermisos.Parameters.AddWithValue("@idUsuario", idUsuario);
                            using (var rdrPermisos = cmdPermisos.ExecuteReader())
                            {
                                while (rdrPermisos.Read())
                                {
                                    Sesion.PermisosActuales.Add(rdrPermisos["Permiso"].ToString().ToUpper());
                                }
                            }
                        }
                    }
                    catch (Exception exPermisos)
                    {
                        MessageBox.Show("Error al cargar permisos: " + exPermisos.Message);
                    }

                    // 3. Consultar el estado de inicio del sistema (caja abierta o cerrada)
                    using (var cmdEstado = new SqlCommand("SELECT Caja FROM Fech WHERE Id = 1;", con))
                    {
                        object resEstado = cmdEstado.ExecuteScalar();
                        if (resEstado != null && resEstado != DBNull.Value)
                            estadoInicio = resEstado.ToString();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al validar usuario: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (estadoInicio == null)
            {
                MessageBox.Show("No se encontró información del estado del sistema.",
                              "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (estadoInicio == "0")
            {
                frmAbrirCaja caja = new frmAbrirCaja();
                caja.usuario = Sesion.NombreUsuario;
                caja.ShowDialog();
                this.Hide();
            }
            else
            {
                frmPrincipal principal = new frmPrincipal();
                principal.usuario = Sesion.NombreUsuario;
                principal.Show();
                this.Hide();
            }

            CerrarTeclado();
        }

        private void ValidarCajaYLicencia(SqlConnection con)
        {
            int caja = -1;
            DateTime? fechaLicencia = null;

            using (var cmdLic = new SqlCommand("SELECT Caja, Fecha FROM Fech WHERE Id = 2;", con))
            using (var reader = cmdLic.ExecuteReader())
            {
                if (reader.Read())
                {
                    caja = Convert.ToInt32(reader["Caja"]);
                    if (reader["Fecha"] != DBNull.Value)
                        fechaLicencia = Convert.ToDateTime(reader["Fecha"]);
                }
            }

            if (caja == 0)
            {
                BloquearLogin();
            }
            else if (caja == 1 && fechaLicencia.HasValue && fechaLicencia.Value.Date <= DateTime.Now)
            {
                using (var cmdUpd = new SqlCommand("UPDATE Fech SET Caja = '0', Fecha = @fecha WHERE Id = 2;", con))
                {
                    cmdUpd.Parameters.AddWithValue("@fecha", DateTime.Now);
                    cmdUpd.ExecuteNonQuery();
                }
                BloquearLogin();
            }
            else if (caja == 2 && fechaLicencia.HasValue && fechaLicencia.Value.Date <= DateTime.Now)
            {
                MessageBox.Show("Se requiere mantenimiento del sistema, contacte a soporte tecnico para auxiliarle", "¡Atención!", MessageBoxButtons.OK, MessageBoxIcon.Hand);
            }
        }

        public void ResetearParaNuevoLogin()
        {
            txtContraseña.Clear();
            if (txtUsuario.DataSource != null)
                txtUsuario.SelectedIndex = -1;
            else
                txtUsuario.Text = string.Empty;
            txtUsuario.Focus();
        }

        private void BloquearLogin()
        {
            button2.Visible = true;
            txtContraseña.Enabled = false;
            button1.Enabled = false;
            txtUsuario.Enabled = false;
        }

        private void button2_Click(object sender, EventArgs e)
        {
            using (frmSerial buscar = new frmSerial())
            {
                if (buscar.ShowDialog() == DialogResult.OK)
                {
                    button2.Visible = false;
                    txtContraseña.Enabled = true;
                    txtUsuario.Enabled = true;
                    button1.Enabled = true;
                    txtUsuario.Focus();
                }
            }
        }

      
    }
}