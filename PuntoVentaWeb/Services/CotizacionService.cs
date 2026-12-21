namespace PuntoVentaWeb.Services;

using PuntoVentaWeb.Models;
using System.Data;
<<<<<<< HEAD
using Microsoft.Data.SqlClient;
=======
using System.Data.Odbc;
using System.Data.OleDb;
using System.Data.SqlClient;
>>>>>>> parent of 1b5e28a (Actualizacion de proyecto sin credenciales)
using System.Text.Json;

public class CotizacionService
{
    private readonly string _sqlString;
        private readonly ILogger<CotizacionService> _logger;
    public CotizacionService(IConfiguration configuracion, ILogger<CotizacionService> logger)
    {
        _sqlString = configuracion.GetConnectionString("SQL");
                _logger = logger;
    }
    public async Task<List<Cotizacion>> ObtenerHistorial()
    {
        var lista = new List<Cotizacion>();

        using (var con = new SqlConnection(_sqlString))
        {
            await con.OpenAsync();

            string sql = @"SELECT TOP 100
                Id,
                Fecha,
                ClienteId,
                ClienteNombre,
                Total,
                Observaciones
               FROM Cotizaciones
               WHERE Total >= 0
               ORDER BY Id DESC";

            using (var cmd = new SqlCommand(sql, con))
            {
                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    while (reader.Read())
                    {
                        lista.Add(new Cotizacion
                        {
                            Id = (int)reader["Id"],
                            Fecha = (DateTime)reader["Fecha"],
                            ClienteId = reader["ClienteId"] != DBNull.Value
                             ? Convert.ToInt32(reader["ClienteId"])
                             : 0,
                                    ClienteNombre = reader["ClienteNombre"] != DBNull.Value
                             ? reader["ClienteNombre"].ToString()
                             : "Público",
                                    Total = reader["Total"] != DBNull.Value
                             ? Convert.ToDecimal(reader["Total"])
                             : 0,
                            Observaciones = reader["Observaciones"] != DBNull.Value
                         ? reader["Observaciones"].ToString()
                         : ""
                        });
                    }
                }
            }
        }
        return lista;
    }
    public async Task<List<string>> ObtenerCategorias()
    {
        var categorias = new List<string>();

        // Cambiamos a OdbcConnection y usamos tu variable _accessString
        using (var conexion = new SqlConnection(_sqlString))
        {
            await conexion.OpenAsync();

            // SELECT DISTINCT para no traer categorías repetidas
            string query = "SELECT DISTINCT Categoria FROM Inventario WHERE Categoria IS NOT NULL AND Categoria <> '' ORDER BY Categoria";

            using (var cmd = new SqlCommand(query, conexion))
            using (var reader = await cmd.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    categorias.Add(reader["Categoria"].ToString());
                }
            }
        }
        return categorias;
    }

    // Cambiamos el tipo de retorno a List<Dictionary<string, string>>
    public async Task<List<Dictionary<string, string>>> ObtenerHistorialDatosCliente(int clienteId)
    {
        var historial = new List<Dictionary<string, string>>();

        using (var con = new SqlConnection(_sqlString))
        {
            await con.OpenAsync();
            string query = "SELECT Datos FROM Cotizaciones WHERE ClienteId = @ClienteId";

            using (var cmd = new SqlCommand(query, con))
            {
                cmd.Parameters.AddWithValue("@ClienteId", clienteId);

                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    while (reader.Read())
                    {
                        string datosRaw = reader["Datos"] != DBNull.Value ? reader["Datos"].ToString() : string.Empty;

                        if (!string.IsNullOrWhiteSpace(datosRaw))
                        {
                            try
                            {
                                var pares = datosRaw.Split(';', StringSplitOptions.RemoveEmptyEntries);
                                var registro = new Dictionary<string, string>();

                                foreach (var par in pares)
                                {
                                    var partes = par.Split(new[] { ':' }, 2);
                                    if (partes.Length == 2)
                                    {
                                        string etiqueta = partes[0].Trim();
                                        string valor = partes[1].Trim();

                                        if (!string.IsNullOrWhiteSpace(valor))
                                        {
                                            registro[etiqueta] = valor;
                                        }
                                    }
                                }

                                // Si el registro tiene datos y no lo hemos agregado ya exacto igual, lo agregamos
                                if (registro.Count > 0)
                                {
                                    bool yaExiste = historial.Any(h => h.Count == registro.Count && !h.Except(registro).Any());
                                    if (!yaExiste)
                                    {
                                        historial.Add(registro);
                                    }
                                }
                            }
                            catch { /* Ignoramos errores de formato */ }
                        }
                    }
                }
            }
        }

        return historial;
    }
    public async Task<List<Producto>> BuscarProductos(string busqueda, string categoria)
    {
        var lista = new List<Producto>();

        using (var con = new SqlConnection(_sqlString))
        {
            await con.OpenAsync();

            // 1. Construimos la consulta base. "1=1" siempre es verdadero y nos permite 
            // agregar condiciones con "AND" sin preocuparnos por cuál va primero.
            string query = @"SELECT TOP 20 
                            Id, Nombre, PrecioventaMayoreo, precioventa, Existencia 
                         FROM Inventario 
                         WHERE 1=1 ";

            // 2. Evaluamos si el usuario escribió algo en la búsqueda
            if (!string.IsNullOrWhiteSpace(busqueda))
            {
                query += " AND (Nombre LIKE @busq OR Id LIKE @busq) ";
            }

            // 3. Evaluamos si el usuario seleccionó una categoría
            if (!string.IsNullOrWhiteSpace(categoria))
            {
                query += " AND Categoria = @cat ";
            }

            using (var cmd = new SqlCommand(query, con))
            {
                // 4. IMPORTANTE: En ODBC, el orden en que agregas los parámetros 
                // DEBE ser el mismo en el que aparecen los '?' en el string query.

                if (!string.IsNullOrWhiteSpace(busqueda))
                {
                    cmd.Parameters.AddWithValue("@busq", "%" + busqueda + "%");
                    
                }

                if (!string.IsNullOrWhiteSpace(categoria))
                {
                    cmd.Parameters.AddWithValue("@cat", categoria);
                }

                // Cambié a ExecuteReaderAsync y ReadAsync() para mejor rendimiento en la Web
                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        lista.Add(new Producto
                        {
                            Id = reader["Id"].ToString(),
                            Nombre = reader["Nombre"].ToString(),
                            PrecioventaMayoreo = reader["PrecioventaMayoreo"] != DBNull.Value ? Convert.ToDecimal(reader["PrecioventaMayoreo"]) : 0,
                            Precioventa = reader["precioventa"] != DBNull.Value ? Convert.ToDecimal(reader["precioventa"]) : 0,
                            Existencia = reader["Existencia"] != DBNull.Value ? Convert.ToDouble(reader["Existencia"]) : 0,
                        });
                    }
                }
            }
        }
        return lista;
    }

    public async Task<List<Cliente>> BuscarClientes(string busqueda)
    {
        var lista = new List<Cliente>();

        using (var con = new SqlConnection(_sqlString))
        {
            await con.OpenAsync();
            string query = @"SELECT TOP 20 Id, Nombre, RFC, Direccion, Telefono , Correo
                                 FROM Clientes 
                                 WHERE Nombre LIKE @busq OR RFC LIKE @busq";

            using (var cmd = new SqlCommand(query, con))
            {
                cmd.Parameters.AddWithValue("@busq", "%" + busqueda + "%");
                cmd.Parameters.AddWithValue("@busq", "%" + busqueda + "%");

                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    while (reader.Read())
                    {
                        lista.Add(new Cliente
                        {
                            Id = Convert.ToInt32(reader["Id"]),
                            Nombre = reader["Nombre"].ToString(),
                            RFC = reader["RFC"].ToString(),
                            Correo = reader["Correo"].ToString(),
                            Direccion = reader["Direccion"].ToString(),
                            Telefono = reader["Telefono"].ToString()
                        });
                    }
                }
            }
        }
        return lista;
    }
    public async Task ActualizarCotizacion(Cotizacion cotizacion)
    {
        // 1. Procesamos los datos dinámicos exactamente igual (Etiqueta:Valor;Etiqueta:Valor)
        if (cotizacion.DatosDinamicos != null && cotizacion.DatosDinamicos.Any())
        {
            cotizacion.Datos = string.Join(";", cotizacion.DatosDinamicos
                .Where(x => !string.IsNullOrWhiteSpace(x.Valor))
                .Select(x => $"{x.Etiqueta}:{x.Valor}"));
        }

        using (var con = new SqlConnection(_sqlString))
        {
            await con.OpenAsync();
            using (var transaction = con.BeginTransaction())
            {
                try
                {
                    // 2. Actualizamos el encabezado
                    string sqlHead = @"UPDATE Cotizaciones 
                                 SET Fecha = @Fecha, 
                                     ClienteNombre = @Cliente, 
                                     ClienteId = @IdCliente, 
                                     Total = @Total, 
                                     Observaciones = @Observaciones, 
                                     Datos = @Datos 
                                 WHERE Id = @Id";

                    using (var cmd = new SqlCommand(sqlHead, con, transaction))
                    {
                        cmd.Parameters.AddWithValue("@Id", cotizacion.Id);
                        cmd.Parameters.AddWithValue("@Fecha", cotizacion.Fecha);
                        cmd.Parameters.AddWithValue("@Cliente", cotizacion.ClienteNombre ?? "Público General");
                        cmd.Parameters.AddWithValue("@IdCliente", cotizacion.ClienteId); // Cambiar a ClienteId si así se llama en tu modelo
                        cmd.Parameters.AddWithValue("@Total", cotizacion.Total);
                        cmd.Parameters.AddWithValue("@Observaciones",
                            string.IsNullOrEmpty(cotizacion.Observaciones) ? DBNull.Value : cotizacion.Observaciones);
                        cmd.Parameters.AddWithValue("@Datos",
                            string.IsNullOrEmpty(cotizacion.Datos) ? DBNull.Value : cotizacion.Datos);

                        await cmd.ExecuteNonQueryAsync();
                    }

                    // 3. Borramos el detalle viejo para re-insertar el nuevo
                    string sqlDelete = "DELETE FROM DetalleCotizacion WHERE CotizacionId = @Id";
                    using (var cmdDel = new SqlCommand(sqlDelete, con, transaction))
                    {
                        cmdDel.Parameters.AddWithValue("@Id", cotizacion.Id);
                        await cmdDel.ExecuteNonQueryAsync();
                    }

                    // 4. Insertamos los nuevos detalles (Misma lógica que en Guardar)
                    string sqlDet = @"INSERT INTO DetalleCotizacion (CotizacionId, ProductoCodigo, Descripcion, Cantidad, PrecioUnitario, Importe) 
                                 VALUES (@Id, @Cod, @Desc, @Cant, @Prec, @Imp)";

                    foreach (var det in cotizacion.Detalles)
                    {
                        using (var cmd = new SqlCommand(sqlDet, con, transaction))
                        {
                            cmd.Parameters.AddWithValue("@Id", cotizacion.Id);
                            cmd.Parameters.AddWithValue("@Cod", det.ProductoCodigo ?? "");
                            cmd.Parameters.AddWithValue("@Desc", det.Descripcion ?? "");
                            cmd.Parameters.AddWithValue("@Cant", det.Cantidad);
                            cmd.Parameters.AddWithValue("@Prec", det.PrecioUnitario);
                            cmd.Parameters.AddWithValue("@Imp", det.Importe);
                            await cmd.ExecuteNonQueryAsync();
                        }
                    }

                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            }
        }
    }
    public async Task GuardarCotizacion(Cotizacion cotizacion)
    {
        if (cotizacion.DatosDinamicos != null && cotizacion.DatosDinamicos.Any())
        {
         
            cotizacion.Datos = string.Join(";", cotizacion.DatosDinamicos
                .Where(x => !string.IsNullOrWhiteSpace(x.Valor))
                .Select(x => $"{x.Etiqueta}:{x.Valor}"));
        }
        using (var con = new SqlConnection(_sqlString))
        {
            await con.OpenAsync();
            using (var transaction = con.BeginTransaction())
            {
                try
                {
                    string sqlHead = @"INSERT INTO Cotizaciones (Fecha, ClienteNombre, ClienteId, Total, Observaciones, Datos) 
                                   OUTPUT INSERTED.Id 
                                   VALUES (@Fecha, @Cliente, @IdCliente, @Total, @Observaciones, @Datos)";

                    int newId;

                    using (var cmd = new SqlCommand(sqlHead, con, transaction))
                    {
                        cmd.Parameters.AddWithValue("@Fecha", cotizacion.Fecha);
                        cmd.Parameters.AddWithValue("@Cliente", cotizacion.ClienteNombre ?? "Público General");
                        cmd.Parameters.AddWithValue("@IdCliente", cotizacion.ClienteId);
                        cmd.Parameters.AddWithValue("@Total", cotizacion.Total);
                        cmd.Parameters.AddWithValue("@Observaciones",
                            string.IsNullOrEmpty(cotizacion.Observaciones) ? DBNull.Value : cotizacion.Observaciones);
                        cmd.Parameters.AddWithValue("@Datos", string.IsNullOrEmpty(cotizacion.Datos) ? DBNull.Value : cotizacion.Datos);

                        newId = (int)await cmd.ExecuteScalarAsync();
                    }


                    string sqlDet = "INSERT INTO DetalleCotizacion (CotizacionId, ProductoCodigo, Descripcion, Cantidad, PrecioUnitario, Importe) VALUES (@Id, @Cod, @Desc, @Cant, @Prec, @Imp)";
                    foreach (var det in cotizacion.Detalles)
                    {
                        using (var cmd = new SqlCommand(sqlDet, con, transaction))
                        {
                            cmd.Parameters.AddWithValue("@Id", newId);
                            cmd.Parameters.AddWithValue("@Cod", det.ProductoCodigo ?? "");
                            cmd.Parameters.AddWithValue("@Desc", det.Descripcion ?? "");
                            cmd.Parameters.AddWithValue("@Cant", det.Cantidad);
                            cmd.Parameters.AddWithValue("@Prec", det.PrecioUnitario);
                            cmd.Parameters.AddWithValue("@Imp", det.Importe);
                            await cmd.ExecuteNonQueryAsync();
                        }
                    }
                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            }
        }
    }

    public async Task<Cotizacion> ObtenerCotizacionPorId(int id)
    {
        Cotizacion cotizacion = null;

        using (var con = new SqlConnection(_sqlString))
        {
            await con.OpenAsync();

            // 1. Obtener la Cabecera
            string sqlHead = "SELECT * FROM Cotizaciones WHERE Total >= 0 and Id = @Id";
            using (var cmd = new SqlCommand(sqlHead, con))
            {
                cmd.Parameters.AddWithValue("@Id", id);
                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    if (reader.Read())
                    {
                        cotizacion = new Cotizacion
                        {
                            Id = Convert.ToInt32(reader["Id"]),
                            Fecha = Convert.ToDateTime(reader["Fecha"]),
                            ClienteNombre = reader["ClienteNombre"].ToString(),
                            // CAMBIO: Recuperar el ID y las Observaciones
                            ClienteId = reader.GetSchemaTable().Select("ColumnName = 'ClienteId'").Length > 0 && reader["ClienteId"] != DBNull.Value
                                        ? Convert.ToInt32(reader["ClienteId"]) : 0,
                            Observaciones = reader.GetSchemaTable().Select("ColumnName = 'Observaciones'").Length > 0 && reader["Observaciones"] != DBNull.Value
                                            ? reader["Observaciones"].ToString() : "",
                            Datos = reader["Datos"] != DBNull.Value ? reader["Datos"].ToString() : ""
                        };
                        if (!string.IsNullOrEmpty(cotizacion.Datos))
                        {
                            var pares = cotizacion.Datos.Split(';');
                            if (cotizacion.DatosDinamicos == null)
                                cotizacion.DatosDinamicos = new List<DatoDinamicoItem>();
                            foreach (var par in pares)
                            {
                                var partes = par.Split(':');
                                if (partes.Length == 2)
                                {
                                    cotizacion.DatosDinamicos.Add(new DatoDinamicoItem
                                    {
                                        Etiqueta = partes[0],
                                        Valor = partes[1]
                                    });
                                }
                            }
                        }

                        // Recuperamos el total si existe columna
                        if (reader.HasRows && reader.GetSchemaTable().Select("ColumnName = 'Total'").Length > 0 && reader["Total"] != DBNull.Value)
                        {
                            cotizacion.Total = Convert.ToDecimal(reader["Total"]);
                        }
                    }
                }
            }

            if (cotizacion != null)
            {
                string sqlDet = "SELECT * FROM DetalleCotizacion WHERE CotizacionId = @Id";
                using (var cmd = new SqlCommand(sqlDet, con))
                {
                    cmd.Parameters.AddWithValue("@Id", id);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            cotizacion.Detalles.Add(new DetalleCotizacion
                            {
                                ProductoCodigo = reader["ProductoCodigo"].ToString(),
                                Descripcion = reader["Descripcion"].ToString(),
                                Cantidad = Convert.ToInt32(reader["Cantidad"]),
                                PrecioUnitario = Convert.ToDecimal(reader["PrecioUnitario"])
                            });
                        }
                    }
                }
            }
        }
        return cotizacion;
    }
    public async Task<List<string>> ObtenerConfiguracionCampos()
    {
        var campos = new List<string>();
        using (var con = new SqlConnection(_sqlString))
        {
            await con.OpenAsync();
            // Solo traemos los nombres activos ordenados
            string sql = "SELECT NombreEtiqueta FROM CotizacionCamposConfig WHERE Activo = 1 ORDER BY Orden";
            using (var cmd = new SqlCommand(sql, con))
            {
                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    while (reader.Read())
                    {
                        campos.Add(reader["NombreEtiqueta"].ToString());
                    }
                }
            }
        }
        return campos;
    }

    public async Task<ConfiguracionNegocio> ObtenerConfiguracion()
    {
        var config = new ConfiguracionNegocio();

        try
        {
            using (var con = new SqlConnection(_sqlString))
            {
                await con.OpenAsync();

                string query = "SELECT TOP 1 * FROM Configuracion";

                using (var cmd = new SqlCommand(query, con))
                {
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (reader.Read())
                        {
                            config.NombreLugar = reader["Lugar"].ToString();

                            string datosRaw = reader["DatosTicket"].ToString();
                            if (!string.IsNullOrEmpty(datosRaw))
                                config.DatosTicket = datosRaw.Split('|');

                            string pieRaw = reader["FooterCorreoCotizacion"].ToString();
                            if (!string.IsNullOrEmpty(pieRaw))
                                config.PieDeTicket = pieRaw.Split('|');

                            if (reader["ConIva"] != DBNull.Value)
                                config.ConIva = Convert.ToBoolean(reader["ConIva"]);

                            config.LogoPath = reader["LogoPath"].ToString();
                            config.CorreoEmisor = reader["CorreoEmisor"] != DBNull.Value ? reader["CorreoEmisor"].ToString() : "";
                            config.PasswordEmisor = reader["PasswordEmisor"] != DBNull.Value ? reader["PasswordEmisor"].ToString() : "";
                            config.Whatsapp = reader["Whatsapp"] != DBNull.Value ? reader["Whatsapp"].ToString() : "";
                            if (reader["Bascula"] != DBNull.Value)
                                config.Bascula = Convert.ToBoolean(reader["Bascula"]);
                            config.WhatsAppPhoneNumberId =
                                reader["WhatsAppPhoneNumberId"] != DBNull.Value
                                    ? reader["WhatsAppPhoneNumberId"].ToString()
                                    : "";

                            config.WhatsAppBusinessId =
                                reader["WhatsAppBusinessId"] != DBNull.Value
                                    ? reader["WhatsAppBusinessId"].ToString()
                                    : "";

                            config.WhatsAppAccessToken =
                                reader["WhatsAppAccessToken"] != DBNull.Value
                                    ? reader["WhatsAppAccessToken"].ToString()
                                    : "";

                            config.WhatsAppApiVersion =
                                reader["WhatsAppApiVersion"] != DBNull.Value
                                    ? reader["WhatsAppApiVersion"].ToString()
                                    : "";

                            if (reader["AbrirTeclado"] != DBNull.Value)
                                config.AbrirTeclado = Convert.ToBoolean(reader["AbrirTeclado"]);

                            if (reader["Ticket"] != DBNull.Value)
                                config.Ticket = Convert.ToBoolean(reader["Ticket"]);
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al leer la configuración de Access.");
            throw new ApplicationException("No se pudo cargar la configuración del sistema. Revise la conexión con la base de datos principal.");
        }

        return config;
    }
    // En CotizacionService.cs
    public async Task<int> ObtenerUltimoFolio()
    {
        int folio = 0;
        try
        {
            using (var con = new SqlConnection(_sqlString)) // O OdbcConnection si es Access
            {
                await con.OpenAsync();
                // Para SQL Server:
                string query = "SELECT ISNULL(MAX(Id), 0) FROM Cotizaciones";
                // Para Access: "SELECT MAX(Id) FROM Cotizaciones" (y manejar nulos)

                using (var cmd = new SqlCommand(query, con))
                {
                    var result = await cmd.ExecuteScalarAsync();
                    if (result != null && int.TryParse(result.ToString(), out int f))
                    {
                        folio = f;
                    }
                }
            }
        }
        catch { /* Ignorar errores, devolverá 0 */ }
        return folio;
    }

}
