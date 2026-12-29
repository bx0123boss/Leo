using System;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace JaegerSoft
{
    public partial class frmPrincipal : frmBase
    {
        public static bool IsAgenteBasculaActivo = false;

        public bool IsTunelActivo { get; }

        private Process _procesoBascula;
        bool IsServidorActivo = false;
        private Process _procesoWeb;
        public String usuario = "";
        public string NombreUsuario = "";
        public string idUsuario = "";
        public bool IsPuntoB { get; set; } =  false;
        SqlConnection conectar = new SqlConnection(Conexion.CadSQL);
        private Process _procesoTunel;
        private bool _cerrandoSesion = false;

        private bool ArrancarTunelCloudflare()
        {
            try
            {
                string rutaToken = @"C:\Jaeger Soft\cf.txt";
                if (!File.Exists(rutaToken))
                    return false;

                string token = File.ReadAllText(rutaToken).Trim();
                if (string.IsNullOrEmpty(token))
                {
                    Console.WriteLine("cf.txt existe pero está vacío. Túnel no iniciado.");
                    return false;
                }

                // RUTA AJUSTADA según tu instalación actual
                string rutaCloudflared = @"C:\Program Files\Cloudflare\cloudflared.exe";
                if (!File.Exists(rutaCloudflared))
                {
                    MessageBox.Show("Error iniciando túnel: No se encontró cloudflared.exe en " + rutaCloudflared);
                    return false;
                }

                ProcessStartInfo info = new ProcessStartInfo();
                info.FileName = rutaCloudflared;
                info.Arguments = $"tunnel run --token {token}";
                info.WindowStyle = ProcessWindowStyle.Hidden;
                info.CreateNoWindow = true;
                info.UseShellExecute = false;
                info.WorkingDirectory = Path.GetDirectoryName(rutaCloudflared);

                _procesoTunel = Process.Start(info);
                return _procesoTunel != null;
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error iniciando túnel Cloudflare: " + ex.Message);
                return false;
            }
        }
        public frmPrincipal()
        {
            InitializeComponent();
            this.DoubleBuffered = true; 
            IsServidorActivo = ArrancarServidorWeb();
            IsAgenteBasculaActivo = ArrancarAgenteBascula(false);
            IsTunelActivo = ArrancarTunelCloudflare();
            pnlMenu.BackColor = Color.Transparent;
            pictureBox1.BackColor = Color.Transparent;
        }
        private bool ArrancarAgenteBascula(bool usarMock)
        {
            if (!Conexion.Bascula)
                return false;
            try
            {
                string rutaWebExe = @"C:\Jaeger Soft\AgenteBascula\AgenteBasculaTorrey.exe";
                if (!File.Exists(rutaWebExe))
                {
                    MessageBox.Show("Error iniciando bascula: No se encontró el archivo.");
                    return false;
                }

                ProcessStartInfo info = new ProcessStartInfo();
                info.FileName = rutaWebExe;
                string puertoBascula = "COM4";
                info.Arguments = $"{(usarMock ? "true" : "false")} {puertoBascula}";

                info.WindowStyle = ProcessWindowStyle.Hidden; 
                info.CreateNoWindow = true;
                info.UseShellExecute = false;
                info.WorkingDirectory = Path.GetDirectoryName(rutaWebExe);

                _procesoBascula = Process.Start(info);
                if (_procesoBascula != null)
                {
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error iniciando agente de báscula: " + ex.Message);
                return false;
            }
        }
        public void DetenerTunel()
        {
            try
            {
                if (_procesoTunel != null && !_procesoTunel.HasExited)
                {
                    _procesoTunel.Kill();
                    _procesoTunel.WaitForExit(1000);
                }
            }
            catch { }

            // Respaldo: matar cualquier proceso cloudflared que haya quedado
            try
            {
                foreach (var process in System.Diagnostics.Process.GetProcessesByName("cloudflared"))
                {
                    process.Kill();
                }
            }
            catch { }
        }

        private void frmPrincipal_Load(object sender, EventArgs e)
        {
            AgregarBarraUsuario();
             
            try
            {
                string bgPath = @"C:\Jaeger Soft\w2.jpg";
                if (File.Exists(bgPath)) { this.BackgroundImage = Image.FromFile(bgPath); }

                string logoPath = @"C:\Jaeger Soft\logo.png";
                if (File.Exists(logoPath)) { pictureBox1.Image = Image.FromFile(logoPath); }
            }
            catch (Exception) { }
            if (IsPuntoB) return;
            BtnInventario.Visible = Sesion.TienePermiso("MOD_INVENTARIO");
            BtnCobrar.Visible = Sesion.TienePermiso("MOD_VENTAS") ||
                        Sesion.TienePermiso("MOD_VENTAS_CREDITO") ||
                        Sesion.TienePermiso("MOD_VENTASWEB");

            BtnDevoluciones.Visible = Sesion.TienePermiso("MOD_REPORTES");
            BtnClientes.Visible = Sesion.TienePermiso("MOD_CLIENTES");
            BtnDeposito.Visible = Sesion.TienePermiso("MOD_ENTRADAS");
            BtnRetiro.Visible = Sesion.TienePermiso("MOD_SALIDAS");
            BtnCotizar.Visible = Sesion.TienePermiso("MOD_PROVEEDORES");
            button4.Visible = Sesion.TienePermiso("MOD_USUARIOS");
            BtnApartados.Visible = Sesion.TienePermiso("MOD_APARTADOS");
            button1.Visible = Sesion.TienePermiso("MOD_CORTES");
            button6.Visible = Sesion.TienePermiso("MOD_CONFIGURACION"); // Ticket
            button8.Visible = Sesion.TienePermiso("MOD_WEB"); // Modulo Web

            // Excepción especial para Facturación (Lugar LEO)
            if (Sesion.TienePermiso("MOD_FACTURACION"))
            {
                button7.Visible = true;
            }
            else
            {
                button7.Visible = false;
            }
        }
        private void AgregarBarraUsuario()
        {
            string nombreMostrar = !string.IsNullOrWhiteSpace(Sesion.NombreUsuario)
                ? Sesion.NombreUsuario
                : (!string.IsNullOrWhiteSpace(usuario) ? usuario : "Invitado");

            Panel pnlSesion = new Panel
            {
                Height = 36,
                Dock = DockStyle.Top,
                BackColor = Color.FromArgb(24, 28, 36),
                Padding = new Padding(12, 4, 12, 4)
            };

            Label lblUsuarioActual = new Label
            {
                Text = "Usuario: " + nombreMostrar,
                ForeColor = Color.White,
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Dock = DockStyle.Left,
                TextAlign = ContentAlignment.MiddleLeft
            };

            Button btnCerrarSesion = new Button
            {
                Text = "Cerrar sesión",
                Width = 120,
                Height = 26,
                Dock = DockStyle.Right,
                Cursor = Cursors.Hand
            };
            EstilizarBotonPeligro(btnCerrarSesion);
            btnCerrarSesion.Click += BtnCerrarSesion_Click;

            pnlSesion.Controls.Add(lblUsuarioActual);
            pnlSesion.Controls.Add(btnCerrarSesion);
            this.Controls.Add(pnlSesion);
            pnlSesion.BringToFront();
        }

        private void BtnCerrarSesion_Click(object sender, EventArgs e)
        {
            DialogResult r = MessageBox.Show(
                "¿Deseas cerrar la sesión actual?",
                "Cerrar sesión",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (r != DialogResult.Yes)
                return;

            _cerrandoSesion = true;

            Sesion.IdUsuario = string.Empty;
            Sesion.NombreUsuario = string.Empty;
            Sesion.PermisosActuales.Clear();

            frmLogin login = null;
            foreach (Form frm in Application.OpenForms)
            {
                if (frm is frmLogin existing)
                {
                    login = existing;
                    break;
                }
            }

            if (login == null)
            {
                login = new frmLogin();
            }
            else
            {
                login.ResetearParaNuevoLogin();
            }

            login.Show();
            login.BringToFront();
            this.Close();
        }

        private bool FormularioEstaAbierto(Type tipoFormulario)
        {
            foreach (Form frm in Application.OpenForms)
            {
                if (frm.GetType() == tipoFormulario)
                {
                    MessageBox.Show("Este módulo ya se encuentra abierto.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    frm.BringToFront(); 
                    return true;
                }
            }
            return false;
        }

        private void BtnInventario_Click(object sender, EventArgs e)
        {
            if (!FormularioEstaAbierto(typeof(frmInventario)))
            {
                frmInventario invent = new frmInventario();
                invent.usuario = usuario;
                invent.Show();
            }
        }

        private void BtnCobrar_Click(object sender, EventArgs e)
        {
            if (!FormularioEstaAbierto(typeof(frmTipoVenta)))
            {
                    frmTipoVenta vent = new frmTipoVenta();
                    vent.usuario = usuario;
                    vent.NombreUsuario = NombreUsuario;
                    vent.idUsuario = idUsuario;
                    vent.IsServidorActivo = IsServidorActivo;
                    vent.Show();
            }
        }

        private void BtnDevoluciones_Click(object sender, EventArgs e)
        {
            if (!FormularioEstaAbierto(typeof(frmTipoVentaDetalles)))
            {
                if (IsPuntoB)
                {
                    frmReporteVentas REPORTE = new frmReporteVentas();
                    REPORTE.ConsultaVentasB = true;
                    REPORTE.Show();
                    return;
                }
                else
                {
                    frmTipoVentaDetalles venta = new frmTipoVentaDetalles();
                    venta.usuario = usuario;
                    venta.Show();
                }
            }
        }

        private void BtnClientes_Click(object sender, EventArgs e)
        {
            if (!FormularioEstaAbierto(typeof(frmTipoCliente)))
            {
                frmTipoCliente cliente = new frmTipoCliente();
                cliente.usuario = usuario;
                cliente.Show();
            }
        }

        private void BtnDeposito_Click(object sender, EventArgs e)
        {
            if (!FormularioEstaAbierto(typeof(frmEntradas)))
            {
                frmEntradas entrada = new frmEntradas();
                entrada.usuario = usuario;
                entrada.Show();
            }
        }

        private void BtnRetiro_Click(object sender, EventArgs e)
        {
            if (!FormularioEstaAbierto(typeof(frmSalidas)))
            {
                frmSalidas salida = new frmSalidas();
                salida.usuario = usuario;
                salida.Show();
            }
        }

        private void BtnCotizar_Click(object sender, EventArgs e)
        {
            if (!FormularioEstaAbierto(typeof(frmProveedores)))
            {
                frmProveedores proveedores = new frmProveedores();
                proveedores.Show();
            }
        }

        private void button4_Click_1(object sender, EventArgs e)
        {
            if (!FormularioEstaAbierto(typeof(frmUsuarios)))
            {
                frmUsuarios USER = new frmUsuarios();
                USER.usuario = usuario;
                USER.Show();
            }
        }

        private void button6_Click(object sender, EventArgs e)
        {
            if (!FormularioEstaAbierto(typeof(frmConfiguracionTicket)))
            {
                frmConfiguracionTicket config = new frmConfiguracionTicket();
                config.Show();
            }
        }

        private void BtnApartados_Click(object sender, EventArgs e)
        {
            if (!FormularioEstaAbierto(typeof(frmConfiguracionTicket)))
            {
                frmElegirApartado apartado = new frmElegirApartado();
                apartado.usuario = usuario;
                apartado.IsServidorActivo = IsServidorActivo;
                apartado.Show();
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            if(IsPuntoB)
            {
                frmHistorialCortes REPORTE = new frmHistorialCortes();
                REPORTE.ConsultaB = true;
                REPORTE.Show();
            }
            else if (!Sesion.TienePermiso("HISTORIAL_CORTES"))
            {
                frmCorte cor = new frmCorte();
                cor.usuario = usuario;
                cor.Show();
            }
            else
            {
                frmTipoCorte corte = new frmTipoCorte();
                corte.Show();
            }
        }

        private void button2_Click(object sender, EventArgs e)
        {
            frmServicios services = new frmServicios();
            services.Show();
        }

        private void BtnTipodecambio_Click(object sender, EventArgs e)
        {
            frmTipoCambio cambio = new frmTipoCambio();
            cambio.Show();
        }

        private void button3_Click(object sender, EventArgs e)
        {
            frmProductoMasVendido mas = new frmProductoMasVendido();
            mas.Show();
        }

        private void button5_Click(object sender, EventArgs e)
        {
            frmConfiguracion confi = new frmConfiguracion();
            confi.Show();
        }

        private void button7_Click(object sender, EventArgs e)
        {
            Process.Start("https://www.cfdi.com.mx/login/");
        }

        private void button8_Click(object sender, EventArgs e)
        {
            if (IsServidorActivo)
            {
                try
                {
                    WebSsoHelper.AbrirConSso("/");
                }
                catch (Exception ex)
                {
                    MessageBox.Show("No se pudo abrir el navegador: " + ex.Message);
                }
            }
            else
            {
                MessageBox.Show("Servidor inactivo.\n\nContacte a soporte técnico para actualizar su sistema o verificar la instalación.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        private bool ArrancarServidorWeb()
        {
            try
            {
                string rutaWebExe = @"C:\Jaeger Soft\ModuloWeb\PuntoVentaWeb.exe";
                if (!File.Exists(rutaWebExe))
                {
                    MessageBox.Show("Error iniciando servidor web");
                    return false; 
                }

                ProcessStartInfo info = new ProcessStartInfo();
                info.FileName = rutaWebExe;
                info.WindowStyle = ProcessWindowStyle.Hidden;
                info.CreateNoWindow = true;
                info.UseShellExecute = false;
                info.WorkingDirectory = Path.GetDirectoryName(rutaWebExe);

                _procesoWeb = Process.Start(info);

                if (_procesoWeb != null)
                {
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error iniciando web: " + ex.Message);
                return false;
            }
        }

        public void DetenerServidorWeb()
        {
            try
            {
                if (_procesoWeb != null && !_procesoWeb.HasExited)
                {
                    _procesoWeb.Kill();
                    _procesoWeb.WaitForExit(1000);
                }
            }
            catch { }

            try
            {
                foreach (var process in System.Diagnostics.Process.GetProcessesByName("PuntoVentaWeb"))
                {
                    process.Kill();
                }
            }
            catch { }
        }

        private void frmPrincipal_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_cerrandoSesion)
                return;

            DetenerServidorWeb();
            DetenerTunel();
            Application.Exit();
        }

        private void pictureBox1_Click(object sender, EventArgs e)
        {
            ActualizarAdeudosClientes();
        }
        private void ActualizarAdeudosClientes()
        {
            try
            {
                if (conectar.State != ConnectionState.Open)
                    conectar.Open();

                // Obtener todos los clientes
                string sqlClientes = "SELECT Id FROM Clientes";

                using (SqlCommand cmdClientes = new SqlCommand(sqlClientes, conectar))
                using (SqlDataReader reader = cmdClientes.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        int idCliente = Convert.ToInt32(reader["Id"]);

                        // Obtener suma de saldos de sus ventas
                        string sqlSaldo =
                            "SELECT Sum(Saldo) " +
                            "FROM Ventas2 " +
                            "WHERE IdCliente = @IdCliente";

                        double totalSaldo = 0;

                        using (SqlCommand cmdSaldo = new SqlCommand(sqlSaldo, conectar))
                        {
                            cmdSaldo.Parameters.AddWithValue("@IdCliente", idCliente);

                            object resultado = cmdSaldo.ExecuteScalar();

                            if (resultado != DBNull.Value && resultado != null)
                                totalSaldo = Convert.ToDouble(resultado);
                        }

                        // Actualizar Clientes.Adeudo
                        string sqlUpdate =
                            "UPDATE Clientes " +
                            "SET Adeudo = @Adeudo " +
                            "WHERE Id = @Id";

                        using (SqlCommand cmdUpdate = new SqlCommand(sqlUpdate, conectar))
                        {
                            cmdUpdate.Parameters.AddWithValue("@Adeudo", totalSaldo);
                            cmdUpdate.Parameters.AddWithValue("@Id", idCliente);

                            cmdUpdate.ExecuteNonQuery();
                        }
                    }
                } 
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Error al actualizar los adeudos:\n\n" + ex.Message,
                    "Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
        protected override void FrmBase_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
            }
            else
            {
                base.FrmBase_KeyDown(sender, e);
            }
        }

        private void pnlMenu_Paint(object sender, PaintEventArgs e)
        {

        }
    }
}
