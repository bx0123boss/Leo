using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace JaegerSoft
{
    public partial class frmAsignarPermisos : frmBase
    {
        public string IdUsuarioSeleccionado { get; set; } = "4";
        public string NombreUsuarioSeleccionado { get; set; }

        // Variable de control para evitar bucles infinitos al marcar casillas por código
        private bool _isUpdating = false;

        // Lista de todos los módulos disponibles en el sistema
        private Dictionary<string, string> ModulosDisponibles = new Dictionary<string, string>
        {
            { "ADMIN_TODO", "? ACCESO TOTAL (Administrador) ?" },

            { "VER_ANALITICO_INVENTARIO", "Analiticos de Inventario" },
            { "MOD_CORTES", "Cortes de Caja" },
            { "VER_CORTE", "Ver totales del corte de caja" },
            { "UTILIDAD_CORTE", "Ver utilidad en corte de caja" },
            { "MOD_CONFIGURACION", "Configuración General y Ticket" },
            { "MOD_ENTRADAS", "Entradas / Depósitos" },
            { "EXISTENCIAS", "Ver existencias actuales" },
            { "MOD_CLIENTES", "Gestión de Clientes" },
            { "MOD_USUARIOS", "Gestión de Usuarios" },
            { "HISTORIAL_CORTES", "Historial de Cortes de Caja" },
            { "IMPRESION_CORTE", "Imprimir corte detallado" },
            { "MOD_ALMACENES", "Módulo de Almacenes" },
            { "MOD_APARTADOS", "Módulo de Apartados" },
            { "MOD_DEVOLUCIONES", "Módulo de Devoluciones" },
            { "MOD_FACTURACION", "Módulo de Facturación en línea" },
            { "MOD_INVENTARIO", "Módulo de Inventario" },
            { "MOD_PROVEEDORES", "Proveedores / Cotizaciones" },
            { "MOD_REPORTES", "Reportes y Estadísticas" },
            { "MOD_SALIDAS", "Salidas / Retiros" },
            { "MOD_VENTAS", "Módulo de Ventas / Cobro" },
            { "MOD_VENTASWEB", "Módulo de Ventas Web" },
            { "MOD_VENTAS_CREDITO", "Módulo de Ventas Credito" },
            { "MOD_WEB", "Módulo Web (Cotizador)" }
        };

        // Permisos que controlan la visibilidad de los módulos del menú web.
        private Dictionary<string, string> PermisosWebDisponibles = new Dictionary<string, string>
        {
            { "WEB_VENTAS", "Punto de Venta (POS)" },
            { "WEB_COTIZACION", "Nueva Cotización" },
            { "WEB_CLIENTES", "Nuevo Cliente" },
            { "WEB_HISTORIAL", "Historial" },
            { "WEB_PRODUCCION", "Producción" },
            { "WEB_CONFIGURACION", "Configuración" }
        };

        public frmAsignarPermisos()
        {
            InitializeComponent();

            // Suscribimos el evento que detecta cuando marcan/desmarcan una casilla
            chkPermisos.ItemCheck += ChkPermisos_ItemCheck;
        }

        private void frmAsignarPermisos_Load(object sender, EventArgs e)
        {
            this.Text = "Permisos de: " + NombreUsuarioSeleccionado;
            EstilizarBotonPrimario(this.btnGuardar);
            CargarListaDeModulos();
            MarcarPermisosActuales();
        }

        private void CargarListaDeModulos()
        {
            chkPermisos.Items.Clear();
            chkPermisosWeb.Items.Clear();

            foreach (var modulo in ModulosDisponibles)
            {
                chkPermisos.Items.Add(modulo.Value);
            }

            foreach (var permiso in PermisosWebDisponibles)
            {
                chkPermisosWeb.Items.Add(permiso.Value);
            }
        }

        private void MarcarPermisosActuales()
        {
            try
            {
                var permisos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                using (SqlConnection con = new SqlConnection(Conexion.CadSQL))
                {
                    con.Open();

                    const string query = "SELECT Permiso FROM PermisosUsuario WHERE IdUsuario = @idUsuario";
                    using (SqlCommand cmd = new SqlCommand(query, con))
                    {
                        cmd.Parameters.AddWithValue("@idUsuario", IdUsuarioSeleccionado);

                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                if (reader["Permiso"] != DBNull.Value)
                                    permisos.Add(reader["Permiso"].ToString().Trim());
                            }
                        }
                    }
                }

                // Pausamos el evento ItemCheck temporalmente mientras marcamos las casillas.
                _isUpdating = true;

                try
                {
                    for (int i = 0; i < chkPermisos.Items.Count; i++)
                        chkPermisos.SetItemChecked(i, false);

                    for (int i = 0; i < chkPermisosWeb.Items.Count; i++)
                        chkPermisosWeb.SetItemChecked(i, false);

                    if (permisos.Contains("ADMIN_TODO"))
                    {
                        for (int i = 0; i < chkPermisos.Items.Count; i++)
                            chkPermisos.SetItemChecked(i, true);

                        for (int i = 0; i < chkPermisosWeb.Items.Count; i++)
                            chkPermisosWeb.SetItemChecked(i, true);
                    }
                    else
                    {
                        foreach (var modulo in ModulosDisponibles)
                        {
                            if (!permisos.Contains(modulo.Key))
                                continue;

                            int index = chkPermisos.Items.IndexOf(modulo.Value);
                            if (index != -1)
                                chkPermisos.SetItemChecked(index, true);
                        }

                        foreach (var permiso in PermisosWebDisponibles)
                        {
                            if (!permisos.Contains(permiso.Key))
                                continue;

                            int index = chkPermisosWeb.Items.IndexOf(permiso.Value);
                            if (index != -1)
                                chkPermisosWeb.SetItemChecked(index, true);
                        }
                    }
                }
                finally
                {
                    _isUpdating = false;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error cargando permisos: " + ex.Message);
            }
        }

        // ===================================================================================
        // EVENTO MÁGICO: Si marcan "ACCESO TOTAL", marcamos todo. Si lo desmarcan, limpiamos.
        // ===================================================================================
        private void ChkPermisos_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            // Si el sistema está actualizando las casillas por código, ignoramos el evento
            if (_isUpdating) return;

            string itemSeleccionado = chkPermisos.Items[e.Index].ToString();
            string nombreAccesoTotal = ModulosDisponibles["ADMIN_TODO"];

            // Verificamos si el check que el usuario acaba de tocar es el de Administrador
            if (itemSeleccionado == nombreAccesoTotal)
            {
                _isUpdating = true; // Bloqueamos el evento para que no se cicle

                bool marcarTodo = (e.NewValue == CheckState.Checked);

                // Recorremos todos los elementos de la lista y los ponemos igual que el "ACCESO TOTAL"
                for (int i = 0; i < chkPermisos.Items.Count; i++)
                {
                    if (i != e.Index) // Para no volver a marcar el de Admin que ya se está marcando
                    {
                        chkPermisos.SetItemChecked(i, marcarTodo);
                    }
                }

                // El acceso total también aplica a todos los módulos web.
                for (int i = 0; i < chkPermisosWeb.Items.Count; i++)
                {
                    chkPermisosWeb.SetItemChecked(i, marcarTodo);
                }

                _isUpdating = false; // Liberamos el evento
            }
        }

        private void btnGuardar_Click(object sender, EventArgs e)
        {
            try
            {
                using (SqlConnection con = new SqlConnection(Conexion.CadSQL))
                {
                    con.Open();
                    SqlTransaction trx = con.BeginTransaction();

                    try
                    {
                        // 1. Borramos todos los permisos viejos de este usuario
                        using (SqlCommand cmdDel = new SqlCommand("DELETE FROM PermisosUsuario WHERE IdUsuario = @idUsuario", con, trx))
                        {
                            cmdDel.Parameters.AddWithValue("@idUsuario", IdUsuarioSeleccionado);
                            cmdDel.ExecuteNonQuery();
                        }

                        // 2. Verificamos si marcó la casilla de "ACCESO TOTAL"
                        bool esAdminTotal = false;
                        string nombreAccesoTotal = ModulosDisponibles["ADMIN_TODO"];

                        foreach (var item in chkPermisos.CheckedItems)
                        {
                            if (item.ToString() == nombreAccesoTotal)
                            {
                                esAdminTotal = true;
                                break;
                            }
                        }

                        // 3. Lógica de inserción inteligente
                        if (esAdminTotal)
                        {
                            // Si es Admin, guardamos SOLO un registro y nos ahorramos el resto
                            InsertarPermiso(con, trx, IdUsuarioSeleccionado, "ADMIN_TODO");
                        }
                        else
                        {
                            // Si no es admin, guardamos los módulos de escritorio y web que haya palomeado.
                            foreach (var item in chkPermisos.CheckedItems)
                            {
                                string clavePermiso = ObtenerClaveModulo(ModulosDisponibles, item.ToString());

                                if (!string.IsNullOrEmpty(clavePermiso))
                                    InsertarPermiso(con, trx, IdUsuarioSeleccionado, clavePermiso);
                            }

                            foreach (var item in chkPermisosWeb.CheckedItems)
                            {
                                string clavePermiso = ObtenerClaveModulo(PermisosWebDisponibles, item.ToString());

                                if (!string.IsNullOrEmpty(clavePermiso))
                                    InsertarPermiso(con, trx, IdUsuarioSeleccionado, clavePermiso);
                            }
                        }

                        trx.Commit();
                        MessageBox.Show("Permisos actualizados con éxito.", "Guardado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        this.DialogResult = DialogResult.OK;
                        this.Close();
                    }
                    catch (Exception)
                    {
                        trx.Rollback();
                        throw;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error guardando permisos: " + ex.Message, "Error Crítico", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string ObtenerClaveModulo(Dictionary<string, string> modulos, string descripcionVisible)
        {
            foreach (var modulo in modulos)
            {
                if (modulo.Value == descripcionVisible)
                    return modulo.Key;
            }

            return string.Empty;
        }

        private static void InsertarPermiso(
            SqlConnection con,
            SqlTransaction trx,
            string idUsuario,
            string permiso)
        {
            const string query = "INSERT INTO PermisosUsuario (IdUsuario, Permiso) VALUES (@idUsuario, @permiso)";

            using (SqlCommand cmd = new SqlCommand(query, con, trx))
            {
                cmd.Parameters.AddWithValue("@idUsuario", idUsuario);
                cmd.Parameters.AddWithValue("@permiso", permiso);
                cmd.ExecuteNonQuery();
            }
        }
    }
}