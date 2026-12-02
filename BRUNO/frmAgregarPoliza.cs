using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using static QuestPDF.Helpers.Colors;

namespace JaegerSoft
{
    public partial class frmAgregarPoliza : frmBase
    {
        string idProv = "-1", nombreProv = "";

        public frmAgregarPoliza()
        {
            InitializeComponent();
        }

        private void frmAgregarPoliza_Load(object sender, EventArgs e)
        {
            // Auto-crear columna IdAlmacen en Poliza si no existe
            using (SqlConnection conn = new SqlConnection(Conexion.CadSQL))
            {
                try
                {
                    conn.Open();
                    using (var cmd = new SqlCommand("SELECT IdAlmacen FROM Poliza WHERE 1=0", conn))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
                catch
                {
                    try
                    {
                        using (var cmd = new SqlCommand("ALTER TABLE Poliza ADD COLUMN IdAlmacen INT", conn))
                        {
                            cmd.ExecuteNonQuery();
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Error agregando columna IdAlmacen a Poliza: " + ex.Message);
                    }
                }
            }

            rdContado.Checked = true;

            // ESTILOS HEREDADOS DE frmBase
            EstilizarDataGridView(this.dataGridView1);
            EstilizarBotonPrimario(this.button2); // Botón Guardar
            EstilizarBotonPrimario(this.button1); // Botón Agregar
            EstilizarBotonAdvertencia(this.button4); // Buscar Producto
            EstilizarBotonAdvertencia(this.button5); // Buscar Proveedor

            // Ocultamos el botón calcular viejo ya que ahora todo es automático
            this.button3.Visible = false;

            EstilizarTextBox(txtFolio);
            EstilizarTextBox(txtID);
            EstilizarTextBox(txtCantidad);
            EstilizarTextBox(txtCosto);
            EstilizarTextBox(txtVenta);
            EstilizarTextBox(txtMenudeo);
            EstilizarTextBox(textBox1); // Costos Extra

            CargarComboAlmacenes();
            EstilizarComboBox(cmbAlmacenDestino);
        }

        private void CargarComboAlmacenes()
        {
            using (SqlConnection conn = new SqlConnection(Conexion.CadSQL))
            {
                try
                {
                    conn.Open();
                    using (var cmd = new SqlCommand("SELECT Id, Nombre FROM Almacenes ORDER BY Nombre", conn))
                    {
                        using (var adapter = new SqlDataAdapter(cmd))
                        {
                            DataTable dt = new DataTable();
                            adapter.Fill(dt);

                            DataRow row = dt.NewRow();
                            row["Id"] = 0;
                            row["Nombre"] = "Almacén Principal";
                            dt.Rows.InsertAt(row, 0);

                            cmbAlmacenDestino.DataSource = dt;
                            cmbAlmacenDestino.DisplayMember = "Nombre";
                            cmbAlmacenDestino.ValueMember = "Id";
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error al cargar la lista de almacenes: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // =========================================================
        // MOTOR DE CÁLCULO AUTOMÁTICO (Sin presionar botones)
        // =========================================================
        private void CalcularTotales()
        {
            double totalCostoGrid = 0;
            double totalIvaGrid = 0;

            double.TryParse(textBox1.Text, out double costosExtra);

            // Sumamos los totales 
            for (int i = 0; i < dataGridView1.RowCount; i++)
            {
                double cant = Convert.ToDouble(dataGridView1[2, i].Value);
                double costo = Convert.ToDouble(dataGridView1[3, i].Value);
                double ivaU = Convert.ToDouble(dataGridView1[6, i].Value);

                totalCostoGrid += (costo * cant);
                totalIvaGrid += (ivaU * cant);
            }

            // Prorrateo de costos extra
            double porcentaje = totalCostoGrid > 0 ? (costosExtra / totalCostoGrid) : 0;

            // Repartir el costo extra
            for (int i = 0; i < dataGridView1.RowCount; i++)
            {
                double costo = Convert.ToDouble(dataGridView1[3, i].Value);
                double iv = Convert.ToDouble(dataGridView1[6, i].Value);

                double costoE = costo * porcentaje;
                double costoR = costo + costoE + iv;

                dataGridView1[4, i].Value = Math.Round(costoE, 3);
                dataGridView1[5, i].Value = Math.Round(costoR, 2);
            }

            // Actualizar Interfaz
            lblTotal.Text = (totalCostoGrid + costosExtra).ToString("0.00", CultureInfo.InvariantCulture);
            lblIVA.Text = totalIvaGrid.ToString("0.00", CultureInfo.InvariantCulture);
            lblTotalSi.Text = (totalCostoGrid + costosExtra + totalIvaGrid).ToString("0.00", CultureInfo.InvariantCulture);
        }

        private void textBox1_TextChanged(object sender, EventArgs e)
        {
            CalcularTotales();
        }

        // =========================================================
        // AGREGAR, BUSCAR Y ELIMINAR (UX)
        // =========================================================
        private void button1_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtID.Text) || string.IsNullOrWhiteSpace(txtNombre.Text))
            {
                MessageBox.Show("Busque y seleccione un producto primero.", "Atención", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!double.TryParse(txtCantidad.Text, out double cantidad) || cantidad <= 0)
            {
                MessageBox.Show("Introduzca una cantidad válida mayor a cero.", "ERROR", MessageBoxButtons.OK, MessageBoxIcon.Error);
                txtCantidad.Focus();
                return;
            }

            double.TryParse(txtCosto.Text, out double costo);
            double.TryParse(txtVenta.Text, out double iva);
            double.TryParse(txtMenudeo.Text, out double menudeo);

            dataGridView1.Rows.Add(txtID.Text, txtNombre.Text, cantidad, costo, 0, 0, iva, menudeo);

            txtID.Clear(); txtNombre.Clear(); txtCantidad.Text = "0";
            txtCosto.Clear(); txtVenta.Clear(); txtMenudeo.Clear();
            txtID.Focus();

            CalcularTotales();
        }

        private void dataGridView1_KeyDown(object sender, KeyEventArgs e)
        {
            // FUNCIONALIDAD REAL DE BORRAR CON TECLA "SUPR" (DELETE)
            if (e.KeyCode == Keys.Delete && dataGridView1.CurrentRow != null)
            {
                dataGridView1.Rows.RemoveAt(dataGridView1.CurrentRow.Index);
                CalcularTotales();
            }
        }

        private void txtID_Leave(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtID.Text)) return;

            using (SqlConnection conn = new SqlConnection(Conexion.CadSQL))
            {
                conn.Open();
                string query = "SELECT * FROM Inventario WHERE Id = @Id";
                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Id", txtID.Text);
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            txtNombre.Text = Convert.ToString(reader[1]);
                            txtMenudeo.Text = Convert.ToString(reader[2]);
                            txtCantidad.Focus();
                        }
                        else
                        {
                            using (frmBuscarProductos buscar = new frmBuscarProductos())
                            {
                                buscar.compras = true;
                                buscar.textBox1.Text = txtID.Text;
                                if (buscar.ShowDialog() == DialogResult.OK)
                                {
                                    txtID.Text = buscar.ID;
                                    txtNombre.Text = buscar.producto;
                                    txtMenudeo.Text = buscar.precio;
                                    txtCantidad.Focus();
                                }
                                else
                                {
                                    txtNombre.Focus();
                                }
                            }
                        }
                    }
                }
            }
        }

        private void button4_Click(object sender, EventArgs e)
        {
            using (frmBuscarProductos buscar = new frmBuscarProductos())
            {
                buscar.poliza = -1;
                if (buscar.ShowDialog() == DialogResult.OK)
                {
                    txtID.Text = buscar.ID;
                    txtNombre.Text = buscar.producto;
                    txtMenudeo.Text = buscar.precio;
                    txtCantidad.Focus();
                }
            }
        }

        private void button5_Click(object sender, EventArgs e)
        {
            using (frmBuscarProveedor buscar = new frmBuscarProveedor())
            {
                if (buscar.ShowDialog() == DialogResult.OK)
                {
                    nombreProv = buscar.Nombre;
                    idProv = buscar.ID;
                    lblProveedor.Text = nombreProv;
                }
            }
        }

        private void txtCosto_Leave(object sender, EventArgs e)
        {
            if (double.TryParse(txtCosto.Text, out double costo))
            {
                txtVenta.Text = Math.Round(costo * 0.16, 2).ToString();
            }
            else
            {
                txtCosto.Text = "0";
                txtVenta.Text = "0";
            }
        }

        // Validación global para que solo acepten números y decimales
        private void ValidarNumeros(KeyPressEventArgs e)
        {
            CultureInfo cc = System.Threading.Thread.CurrentThread.CurrentCulture;
            if (char.IsNumber(e.KeyChar) || e.KeyChar.ToString() == cc.NumberFormat.NumberDecimalSeparator || Convert.ToInt32(e.KeyChar) == 8)
                e.Handled = false;
            else
                e.Handled = true;
        }

        private void txtCantidad_KeyPress(object sender, KeyPressEventArgs e) { ValidarNumeros(e); }
        private void txtCosto_KeyPress(object sender, KeyPressEventArgs e) { ValidarNumeros(e); }
        private void txtVenta_KeyPress(object sender, KeyPressEventArgs e) { ValidarNumeros(e); }
        private void txtMenudeo_KeyPress(object sender, KeyPressEventArgs e) { ValidarNumeros(e); }
        private void textBox1_KeyPress(object sender, KeyPressEventArgs e) { ValidarNumeros(e); }

        private void txtID_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == Convert.ToChar(Keys.Enter))SendKeys.Send("+{TAB}");
        }

        // =========================================================
        // GUARDADO EN BASE DE DATOS (CON TRANSACCIÓN SEGURA)
        // =========================================================
        private void button2_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtFolio.Text))
            {
                MessageBox.Show("Ingrese un Folio para guardar la compra.", "ERROR", MessageBoxButtons.OK, MessageBoxIcon.Error);
                txtFolio.Focus(); return;
            }
            if (idProv == "-1")
            {
                MessageBox.Show("Debe seleccionar un proveedor.", "ERROR", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (dataGridView1.RowCount == 0)
            {
                MessageBox.Show("No hay productos en la póliza.", "ERROR", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            CalcularTotales(); // Aseguramos montos correctos

            int idAlmacenDestino = 0;
            if (cmbAlmacenDestino.SelectedValue != null)
            {
                int.TryParse(cmbAlmacenDestino.SelectedValue.ToString(), out idAlmacenDestino);
            }
            string nombreAlmacenDestino = cmbAlmacenDestino.Text;

            using (SqlConnection conn = new SqlConnection(Conexion.CadSQL))
            {
                conn.Open();
                using (SqlTransaction transaction = conn.BeginTransaction())
                {
                    try
                    {
                        string fechaActual = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

                        // 1. RECORRER PRODUCTOS DEL GRID
                        for (int i = 0; i < dataGridView1.RowCount; i++)
                        {
                            string idProd = dataGridView1[0, i].Value.ToString();
                            string nombreProd = dataGridView1[1, i].Value.ToString();
                            double cant = Convert.ToDouble(dataGridView1[2, i].Value);
                            double costo = Convert.ToDouble(dataGridView1[3, i].Value);
                            double costoExtra = Convert.ToDouble(dataGridView1[4, i].Value);
                            double costoReal = Convert.ToDouble(dataGridView1[5, i].Value);
                            double iva = Convert.ToDouble(dataGridView1[6, i].Value);
                            double precioVenta = Convert.ToDouble(dataGridView1[7, i].Value);

                            // Insertar detalle poliza
                            string queryProdPoliza = "INSERT INTO productosPoliza VALUES (@Id, @Nom, @Cant, @Costo, @CExtra, @CReal, @Iva, @Folio)";
                            using (SqlCommand cmd = new SqlCommand(queryProdPoliza, conn, transaction))
                            {
                                cmd.Parameters.AddWithValue("@Id", idProd);
                                cmd.Parameters.AddWithValue("@Nom", nombreProd);
                                cmd.Parameters.AddWithValue("@Cant", cant);
                                cmd.Parameters.AddWithValue("@Costo", costo);
                                cmd.Parameters.AddWithValue("@CExtra", costoExtra);
                                cmd.Parameters.AddWithValue("@CReal", costoReal);
                                cmd.Parameters.AddWithValue("@Iva", iva);
                                cmd.Parameters.AddWithValue("@Folio", txtFolio.Text);
                                cmd.ExecuteNonQuery();
                            }

                            // Comprobar existencia en inventario
                            bool productoExiste = false;
                            double invActual = 0;
                            double precioDB = 0;
                            bool manejaInventario = true;

                            string queryCheck = "SELECT Existencia, Especial, ManejaInventario FROM Inventario WHERE Id = @Id";
                            using (SqlCommand cmdCheck = new SqlCommand(queryCheck, conn, transaction))
                            {
                                cmdCheck.Parameters.AddWithValue("@Id", idProd);
                                using (SqlDataReader reader = cmdCheck.ExecuteReader())
                                {
                                    if (reader.Read())
                                    {
                                        productoExiste = true;
                                        invActual = Convert.ToDouble(reader[0]);
                                        precioDB = Convert.ToDouble(reader[1]);
                                        if (reader[2] != DBNull.Value) manejaInventario = Convert.ToBoolean(reader[2]);
                                    }
                                }
                            }

                            if (idAlmacenDestino == 0)
                            {
                                // ==========================================
                                // CASO 1: ALMACÉN PRINCIPAL
                                // ==========================================
                                double nuevas = invActual + cant;

                                if (productoExiste)
                                {
                                    // Actualizar Inventario (Costo Real actualiza Especial si es mayor)
                                    double nuevoEspecial = costoReal > precioDB ? costoReal : precioDB;

                                    if (manejaInventario)
                                    {
                                        string updInv = "UPDATE Inventario SET Especial = @Esp, Existencia = @Exis, PrecioVenta = @PVenta, FechaUltimaCompra = GETDATE() WHERE Id = @Id AND ManejaInventario = 1";
                                        using (SqlCommand cmdUpd = new SqlCommand(updInv, conn, transaction))
                                        {
                                            cmdUpd.Parameters.AddWithValue("@Esp", nuevoEspecial);
                                            cmdUpd.Parameters.AddWithValue("@Exis", nuevas);
                                            cmdUpd.Parameters.AddWithValue("@PVenta", precioVenta);
                                            cmdUpd.Parameters.AddWithValue("@Id", idProd);
                                            cmdUpd.ExecuteNonQuery();
                                        }

                                        // Kardex de entrada (Producto existente)
                                        string insKardex1 = "INSERT INTO Kardex (IdProducto, Tipo, Descripcion, ExistenciaAntes, ExistenciaDespues, Fecha, Precio) VALUES (@Id, 'ENTRADA', @Desc, @EA, @ED, @Fech, @Pre)";
                                        using (SqlCommand cmdKardex = new SqlCommand(insKardex1, conn, transaction))
                                        {
                                            cmdKardex.Parameters.AddWithValue("@Id", idProd);
                                            cmdKardex.Parameters.AddWithValue("@Desc", "COMPRA DE ARTICULO FOLIO: " + txtFolio.Text);
                                            cmdKardex.Parameters.AddWithValue("@EA", invActual);
                                            cmdKardex.Parameters.AddWithValue("@ED", nuevas);
                                            cmdKardex.Parameters.AddWithValue("@Fech", fechaActual);
                                            cmdKardex.Parameters.AddWithValue("@Pre", precioVenta);
                                            cmdKardex.ExecuteNonQuery();
                                        }
                                    }
                                    else
                                    {
                                        string updInv = "UPDATE Inventario SET Especial = @Esp, PrecioVenta = @PVenta, FechaUltimaCompra = GETDATE() WHERE Id = @Id";
                                        using (SqlCommand cmdUpd = new SqlCommand(updInv, conn, transaction))
                                        {
                                            cmdUpd.Parameters.AddWithValue("@Esp", nuevoEspecial);
                                            cmdUpd.Parameters.AddWithValue("@PVenta", precioVenta);
                                            cmdUpd.Parameters.AddWithValue("@Id", idProd);
                                            cmdUpd.ExecuteNonQuery();
                                        }
                                    }
                                }
                                else
                                {
                                    // Insertar nuevo en inventario
                                    string insInv = "INSERT INTO Inventario (Id, Nombre, IVA, Especial, Existencia, Unidad, Activo, FechaUltimaCompra, PrecioVenta, ManejaInventario) VALUES (@Id, @Nom, @Iva, @CReal, @Exis, '0', 1, GETDATE(), @PVenta, True)";
                                    using (SqlCommand cmdIns = new SqlCommand(insInv, conn, transaction))
                                    {
                                        cmdIns.Parameters.AddWithValue("@Id", idProd);
                                        cmdIns.Parameters.AddWithValue("@Nom", nombreProd);
                                        cmdIns.Parameters.AddWithValue("@Iva", iva);
                                        cmdIns.Parameters.AddWithValue("@CReal", costoReal);
                                        cmdIns.Parameters.AddWithValue("@Exis", cant);
                                        cmdIns.Parameters.AddWithValue("@PVenta", precioVenta);
                                        cmdIns.ExecuteNonQuery();
                                    }

                                    // Kardex de entrada (Producto nuevo)
                                    string insKardex2 = "INSERT INTO Kardex (IdProducto, Tipo, Descripcion, ExistenciaAntes, ExistenciaDespues, Fecha, idProveedor, Proveedor) VALUES (@Id, 'ENTRADA', @Desc, 0, @ED, @Fech, @idProv, @NomProv)";
                                    using (SqlCommand cmdKardex = new SqlCommand(insKardex2, conn, transaction))
                                    {
                                        cmdKardex.Parameters.AddWithValue("@Id", idProd);
                                        cmdKardex.Parameters.AddWithValue("@Desc", "COMPRA DE ARTICULO FOLIO: " + txtFolio.Text);
                                        cmdKardex.Parameters.AddWithValue("@ED", cant);
                                        cmdKardex.Parameters.AddWithValue("@Fech", fechaActual);
                                        cmdKardex.Parameters.AddWithValue("@idProv", idProv);
                                        cmdKardex.Parameters.AddWithValue("@NomProv", nombreProv);
                                        cmdKardex.ExecuteNonQuery();
                                    }
                                }
                            }
                            else
                            {
                                // ==========================================
                                // CASO 2: ALMACÉN DINÁMICO
                                // ==========================================
                                if (productoExiste)
                                {
                                    // Actualizar precios en maestro de Inventario (pero no incrementar existencia principal)
                                    double nuevoEspecial = costoReal > precioDB ? costoReal : precioDB;

                                    string updInv = "UPDATE Inventario SET Especial = @Esp, PrecioVenta = @PVenta, FechaUltimaCompra = GETDATE() WHERE Id = @Id";
                                    using (SqlCommand cmdUpd = new SqlCommand(updInv, conn, transaction))
                                    {
                                        cmdUpd.Parameters.AddWithValue("@Esp", nuevoEspecial);
                                        cmdUpd.Parameters.AddWithValue("@PVenta", precioVenta);
                                        cmdUpd.Parameters.AddWithValue("@Id", idProd);
                                        cmdUpd.ExecuteNonQuery();
                                    }
                                }
                                else
                                {
                                    // Registrar metadatos en Inventario principal con existencia 0
                                    string insInv = "INSERT INTO Inventario (Id, Nombre, IVA, Especial, Existencia, Unidad, Activo, FechaUltimaCompra, PrecioVenta) VALUES (@Id, @Nom, @Iva, @CReal, 0, '0', 1, GETDATE(), @PVenta)";
                                    using (SqlCommand cmdIns = new SqlCommand(insInv, conn, transaction))
                                    {
                                        cmdIns.Parameters.AddWithValue("@Id", idProd);
                                        cmdIns.Parameters.AddWithValue("@Nom", nombreProd);
                                        cmdIns.Parameters.AddWithValue("@Iva", iva);
                                        cmdIns.Parameters.AddWithValue("@CReal", costoReal);
                                        cmdIns.Parameters.AddWithValue("@PVenta", precioVenta);
                                        cmdIns.ExecuteNonQuery();
                                    }
                                }

                                // Obtener stock actual en el almacén de destino
                                double invAlmacenActual = 0;
                                bool almacenRowExists = false;
                                using (var cmdAlm = new SqlCommand("SELECT Existencia FROM InventarioAlmacenes WHERE IdAlmacen = @IdAlmacen AND IdProducto = @IdProd", conn, transaction))
                                {
                                    cmdAlm.Parameters.AddWithValue("@IdAlmacen", idAlmacenDestino);
                                    cmdAlm.Parameters.AddWithValue("@IdProd", idProd);
                                    object val = cmdAlm.ExecuteScalar();
                                    if (val != null)
                                    {
                                        invAlmacenActual = Convert.ToDouble(val);
                                        almacenRowExists = true;
                                    }
                                }

                                double nuevasAlmacen = invAlmacenActual + cant;

                                // Modificar stock en InventarioAlmacenes
                                if (almacenRowExists)
                                {
                                    using (var cmdAlmUpd = new SqlCommand("UPDATE InventarioAlmacenes SET Existencia = @Exis WHERE IdAlmacen = @IdAlmacen AND IdProducto = @IdProd", conn, transaction))
                                    {
                                        cmdAlmUpd.Parameters.AddWithValue("@Exis", nuevasAlmacen);
                                        cmdAlmUpd.Parameters.AddWithValue("@IdAlmacen", idAlmacenDestino);
                                        cmdAlmUpd.Parameters.AddWithValue("@IdProd", idProd);
                                        cmdAlmUpd.ExecuteNonQuery();
                                    }
                                }
                                else
                                {
                                    using (var cmdAlmIns = new SqlCommand("INSERT INTO InventarioAlmacenes (IdAlmacen, IdProducto, Existencia) VALUES (@IdAlmacen, @IdProd, @Exis)", conn, transaction))
                                    {
                                        cmdAlmIns.Parameters.AddWithValue("@IdAlmacen", idAlmacenDestino);
                                        cmdAlmIns.Parameters.AddWithValue("@IdProd", idProd);
                                        cmdAlmIns.Parameters.AddWithValue("@Exis", cant);
                                        cmdAlmIns.ExecuteNonQuery();
                                    }
                                }

                                // Kardex de entrada en Almacén Dinámico
                                if (productoExiste)
                                {
                                    if (manejaInventario)
                                    {
                                        string insKardex1 = "INSERT INTO Kardex (IdProducto, Tipo, Descripcion, ExistenciaAntes, ExistenciaDespues, Fecha, Precio) VALUES (@Id, 'ENTRADA', @Desc, @EA, @ED, @Fech, @Pre)";
                                        using (SqlCommand cmdKardex = new SqlCommand(insKardex1, conn, transaction))
                                        {
                                            cmdKardex.Parameters.AddWithValue("@Id", idProd);
                                            cmdKardex.Parameters.AddWithValue("@Desc", "COMPRA DE ARTICULO FOLIO: " + txtFolio.Text + " (ALMACEN: " + nombreAlmacenDestino + ")");
                                            cmdKardex.Parameters.AddWithValue("@EA", invAlmacenActual);
                                            cmdKardex.Parameters.AddWithValue("@ED", nuevasAlmacen);
                                            cmdKardex.Parameters.AddWithValue("@Fech", fechaActual);
                                            cmdKardex.Parameters.AddWithValue("@Pre", precioVenta);
                                            cmdKardex.ExecuteNonQuery();
                                        }
                                    }
                                }
                                else
                                {
                                    if (manejaInventario)
                                    {
                                        string insKardex2 = "INSERT INTO Kardex (IdProducto, Tipo, Descripcion, ExistenciaAntes, ExistenciaDespues, Fecha, idProveedor, Proveedor) VALUES (@Id, 'ENTRADA', @Desc, 0, @ED, @Fech, @idProv, @NomProv)";
                                        using (SqlCommand cmdKardex = new SqlCommand(insKardex2, conn, transaction))
                                        {
                                            cmdKardex.Parameters.AddWithValue("@Id", idProd);
                                            cmdKardex.Parameters.AddWithValue("@Desc", "COMPRA DE ARTICULO FOLIO: " + txtFolio.Text + " (ALMACEN: " + nombreAlmacenDestino + ")");
                                            cmdKardex.Parameters.AddWithValue("@ED", cant);
                                            cmdKardex.Parameters.AddWithValue("@Fech", fechaActual);
                                            cmdKardex.Parameters.AddWithValue("@idProv", idProv);
                                            cmdKardex.Parameters.AddWithValue("@NomProv", nombreProv);
                                            cmdKardex.ExecuteNonQuery();
                                        }
                                    }
                                }
                            }
                        }

                        // 2. ACTUALIZAR PROVEEDOR (Si es a crédito)
                        if (rdCredito.Checked)
                        {
                            double adeudoActual = 0;
                            string qProv = "SELECT Adeudo FROM Proveedores WHERE Id = @IdP";
                            using (SqlCommand cmdProv = new SqlCommand(qProv, conn, transaction))
                            {
                                cmdProv.Parameters.AddWithValue("@IdP", Convert.ToInt32(idProv));
                                object result = cmdProv.ExecuteScalar();
                                if (result != null && result != DBNull.Value)
                                    adeudoActual = Convert.ToDouble(result);
                            }

                            // Sumamos el total de esta póliza al adeudo (Costo Total + Extra)
                            double totalCompra = Convert.ToDouble(lblTotal.Text) + Convert.ToDouble(textBox1.Text);
                            adeudoActual += totalCompra;

                            string uProv = "UPDATE Proveedores SET Adeudo = @Adeudo WHERE Id = @IdP";
                            using (SqlCommand cmdUProv = new SqlCommand(uProv, conn, transaction))
                            {
                                cmdUProv.Parameters.AddWithValue("@Adeudo", adeudoActual);
                                cmdUProv.Parameters.AddWithValue("@IdP", Convert.ToInt32(idProv));
                                cmdUProv.ExecuteNonQuery();
                            }
                        }

                        // 3. INSERTAR PÓLIZA GENERAL (incluyendo IdAlmacen)
                        string insPoliza = "INSERT INTO Poliza(Folio, Fecha, FechaCaptura, CostoTotal, CostoExtra, IdProv, Proveedor, IVA, Total, IdAlmacen) VALUES (@Folio, @Fech1, @Fech2, @CostoT, @CostoE, @IdP, @Prov, @Iva, @Tot, @IdAlmacen)";
                        using (SqlCommand cmdPol = new SqlCommand(insPoliza, conn, transaction))
                        {
                            cmdPol.Parameters.AddWithValue("@Folio", txtFolio.Text);
                            cmdPol.Parameters.AddWithValue("@Fech1", dateTimePicker1.Value.Date.ToString("yyyy-MM-dd 00:00:00"));
                            cmdPol.Parameters.AddWithValue("@Fech2", fechaActual);
                            cmdPol.Parameters.AddWithValue("@CostoT", lblTotal.Text);
                            cmdPol.Parameters.AddWithValue("@CostoE", textBox1.Text);
                            cmdPol.Parameters.AddWithValue("@IdP", idProv);
                            cmdPol.Parameters.AddWithValue("@Prov", nombreProv);
                            cmdPol.Parameters.AddWithValue("@Iva", lblIVA.Text);
                            cmdPol.Parameters.AddWithValue("@Tot", lblTotalSi.Text);
                            cmdPol.Parameters.AddWithValue("@IdAlmacen", idAlmacenDestino);
                            cmdPol.ExecuteNonQuery();
                        }

                        // SI TODO SALIÓ BIEN HASTA AQUÍ, SE CONFIRMAN LOS CAMBIOS
                        transaction.Commit();

                        MessageBox.Show("Póliza guardada y procesada correctamente", "COMPRA REGISTRADA", MessageBoxButtons.OK, MessageBoxIcon.Information);

                        frmPolizas inv = new frmPolizas();
                        inv.Show();
                        this.Close();
                    }
                    catch (Exception ex)
                    {
                        // SI HAY UN ERROR, SE DESHACEN TODOS LOS INSERT Y UPDATES
                        transaction.Rollback();
                        MessageBox.Show("Ocurrió un error al procesar la compra.\nLa base de datos no fue afectada.\n\nError: " + ex.Message, "Error Crítico", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void label10_Click(object sender, EventArgs e)
        {
            dataGridView1.Rows.RemoveAt(dataGridView1.CurrentRow.Index);
            CalcularTotales();
        }

        // Fin del botón guardar

        // Mantengo tu evento de TextChanged vacío original por si el diseñador visual lo requiere
        private void txtCosto_TextChanged(object sender, EventArgs e) { }
    }
}