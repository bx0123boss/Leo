using System;
using System.Data;
using System.Data.OleDb;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace JaegerSoft
{
    public partial class frmFisico : Form
    {
        public frmFisico()
        {
            InitializeComponent();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            importarExcel(dataGridView1, "Hoja1");
        }

        public void importarExcel(DataGridView dgv, string nombreHoja)
        {
            string ruta = "";
            using (OpenFileDialog openfile1 = new OpenFileDialog())
            {
                openfile1.Filter = "Excel Files |*.xlsx;*.xls";
                openfile1.Title = "Seleccione el archivo de Excel";
                if (openfile1.ShowDialog() != DialogResult.OK || string.IsNullOrEmpty(openfile1.FileName))
                {
                    return;
                }
                ruta = openfile1.FileName;
            }

            Cursor.Current = Cursors.WaitCursor;
            button1.Enabled = false;
            button2.Enabled = false;

            try
            {
                string stringConexion = $"Provider=Microsoft.ACE.OLEDB.12.0;Data Source={ruta};Extended Properties='Excel 12.0 Xml;HDR=Yes;IMEX=1'";

                using (OleDbConnection conn = new OleDbConnection(stringConexion))
                {
                    conn.Open();
                    DataTable dtEsquema = conn.GetOleDbSchemaTable(OleDbSchemaGuid.Tables, null);
                    string hojaReal = (dtEsquema != null && dtEsquema.Rows.Count > 0)
                        ? dtEsquema.Rows[0]["TABLE_NAME"].ToString()
                        : nombreHoja + "$";

                    // Filtra desde Excel para no traer registros sin valor en Fisico
                    string query = $"SELECT ID, Nombre, Existen, Fisico, (Fisico - Existen) AS Diferencia FROM [{hojaReal}] WHERE ID IS NOT NULL AND Fisico IS NOT NULL";

                    using (OleDbDataAdapter myDataAdapter = new OleDbDataAdapter(query, conn))
                    {
                        DataTable dt = new DataTable();
                        myDataAdapter.Fill(dt);
                        dgv.DataSource = dt;

                        int totalFilas = dt.Rows.Count;
                        lblResumen.Text = $"Registros listos para aplicar: {totalFilas}";
                        button2.Enabled = totalFilas > 0;

                        if (totalFilas == 0)
                        {
                            MessageBox.Show("El archivo no contiene registros con existencia física capturada.",
                                            "Sin datos válidos", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                    }
                }
            }
            catch (OleDbException ex)
            {
                MessageBox.Show("No se pudo importar el Excel. Verifica lo siguiente:\n\n" +
                                "1. El archivo NO debe estar abierto en Excel actualmente.\n" +
                                "2. El archivo debe contener las columnas exactas: ID, Nombre, Existen, Fisico.\n\n" +
                                "Detalle técnico: " + ex.Message,
                                "Error de Formato", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                lblResumen.Text = "Error al importar el archivo.";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ocurrió un error inesperado al leer el archivo:\n" + ex.Message,
                                "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                lblResumen.Text = "Error al importar el archivo.";
            }
            finally
            {
                button1.Enabled = true;
                Cursor.Current = Cursors.Default;
            }
        }

        private void button2_Click(object sender, EventArgs e)
        {
            if (dataGridView1.RowCount == 0) return;

            DialogResult confirmacion = MessageBox.Show(
                "Se actualizará el inventario únicamente para los productos con existencia física capturada.\n" +
                "Los registros vacíos o no válidos serán ignorados.\n\n¿Deseas continuar?",
                "Confirmar Inventario Físico",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirmacion != DialogResult.Yes) return;

            this.Cursor = Cursors.WaitCursor;
            button1.Enabled = false;
            button2.Enabled = false;

            SqlTransaction transaccion = null;
            int actualizados = 0;
            int omitidos = 0;

            try
            {
                using (SqlConnection conectar = new SqlConnection(Conexion.CadSQL))
                {
                    conectar.Open();
                    transaccion = conectar.BeginTransaction();

                    // 1. Validar si realmente hay al menos un registro válido antes de crear el encabezado
                    bool hayRegistrosValidos = false;
                    for (int i = 0; i < dataGridView1.RowCount; i++)
                    {
                        if (dataGridView1.Rows[i].IsNewRow) continue;
                        string idTemp = dataGridView1[0, i].Value?.ToString().Trim();
                        object fisTemp = dataGridView1[3, i].Value;
                        if (!string.IsNullOrEmpty(idTemp) && fisTemp != null && fisTemp != DBNull.Value &&
                            decimal.TryParse(fisTemp.ToString().Trim(), out _))
                        {
                            hayRegistrosValidos = true;
                            break;
                        }
                    }

                    if (!hayRegistrosValidos)
                    {
                        transaccion.Rollback();
                        MessageBox.Show("No se encontraron registros válidos con existencia física capturada.",
                                        "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    // 2. Insertar el encabezado y obtener el ID con SCOPE_IDENTITY()
                    int idFisico;
                    string queryFisico = "INSERT INTO Fisico(Fecha) VALUES(@fecha); SELECT CAST(SCOPE_IDENTITY() AS INT);";
                    using (SqlCommand cmdEncabezado = new SqlCommand(queryFisico, conectar, transaccion))
                    {
                        cmdEncabezado.Parameters.Add("@fecha", SqlDbType.DateTime).Value = DateTime.Now;
                        idFisico = Convert.ToInt32(cmdEncabezado.ExecuteScalar());
                    }

                    // 3. Preparar comandos para el ciclo
                    string queryDetalle = @"INSERT INTO FisicoDetallado(Id, Nombre, Existen, Fisico, Diferencia, IdFisico) 
                                            VALUES(@id, @nombre, @existen, @fisico, @diferencia, @idFisico)";
                    string queryUpdate = @"UPDATE Inventario 
                                           SET Existencia = @fisico 
                                           WHERE Id = @id AND ManejaInventario = 1";

                    using (SqlCommand cmdDetalle = new SqlCommand(queryDetalle, conectar, transaccion))
                    using (SqlCommand cmdUpd = new SqlCommand(queryUpdate, conectar, transaccion))
                    {
                        for (int i = 0; i < dataGridView1.RowCount; i++)
                        {
                            if (dataGridView1.Rows[i].IsNewRow) continue;

                            string idProd = dataGridView1[0, i].Value?.ToString().Trim() ?? "";
                            object valorFisicoObj = dataGridView1[3, i].Value;

                            // Ignorar si no tiene ID o si Fisico viene vacío / nulo / no numérico
                            if (string.IsNullOrEmpty(idProd) ||
                                valorFisicoObj == null ||
                                valorFisicoObj == DBNull.Value ||
                                string.IsNullOrWhiteSpace(valorFisicoObj.ToString()) ||
                                !decimal.TryParse(valorFisicoObj.ToString().Trim(), out decimal fisicoNum))
                            {
                                omitidos++;
                                continue;
                            }

                            string nombreProd = dataGridView1[1, i].Value?.ToString().Trim() ?? "";

                            decimal existenNum = 0;
                            object valorExistenObj = dataGridView1[2, i].Value;
                            if (valorExistenObj != null && valorExistenObj != DBNull.Value)
                            {
                                decimal.TryParse(valorExistenObj.ToString().Trim(), out existenNum);
                            }

                            decimal diferenciaNum = fisicoNum - existenNum;

                            cmdDetalle.Parameters.Clear();
                            cmdDetalle.Parameters.AddWithValue("@id", idProd);
                            cmdDetalle.Parameters.AddWithValue("@nombre", nombreProd);
                            cmdDetalle.Parameters.AddWithValue("@existen", existenNum);
                            cmdDetalle.Parameters.AddWithValue("@fisico", fisicoNum);
                            cmdDetalle.Parameters.AddWithValue("@diferencia", diferenciaNum);
                            cmdDetalle.Parameters.AddWithValue("@idFisico", idFisico);
                            cmdDetalle.ExecuteNonQuery();

                            cmdUpd.Parameters.Clear();
                            cmdUpd.Parameters.AddWithValue("@fisico", fisicoNum);
                            cmdUpd.Parameters.AddWithValue("@id", idProd);
                            cmdUpd.ExecuteNonQuery();

                            actualizados++;
                        }
                    }

                    transaccion.Commit();
                    MessageBox.Show($"El inventario físico se ha capturado con éxito.\n\n" +
                                    $"• Registros actualizados: {actualizados}\n" +
                                    $"• Registros ignorados (vacíos/inválidos): {omitidos}",
                                    "Éxito!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    this.Close();
                }
            }
            catch (Exception ex)
            {
                try { transaccion?.Rollback(); } catch { }
                MessageBox.Show("Error al guardar el inventario: " + ex.Message,
                                "Error Crítico", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                button1.Enabled = true;
                button2.Enabled = dataGridView1.RowCount > 0;
                this.Cursor = Cursors.Default;
            }
        }
    }
}