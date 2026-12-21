namespace PuntoVentaWeb.Services;

<<<<<<< HEAD
using JaegerSoft;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PuntoVentaWeb.Models;
=======
>>>>>>> parent of 1b5e28a (Actualizacion de proyecto sin credenciales)
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Threading.Tasks;
<<<<<<< HEAD
using ProductoTicket = global::Producto;
=======
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PuntoVentaWeb.Models;
>>>>>>> parent of 1b5e28a (Actualizacion de proyecto sin credenciales)

public class ImpresionPosService
{
    private readonly IConfiguration _config;
    private readonly ILogger<ImpresionPosService> _logger;
    private readonly string _sqlConn;

    public ImpresionPosService(IConfiguration config, ILogger<ImpresionPosService> logger)
    {
        _config = config;
        _logger = logger;
        _sqlConn = _config.GetConnectionString("SQL") ?? @"Server=.\SQLEXPRESS;Database=PuntoDeVenta;Integrated Security=True;MultipleActiveResultSets=True;TrustServerCertificate=True;";
    }

    public async Task ImprimirTicketVentaAsync(VentaGuardarRequest req)
    {
        await Task.Run(() =>
        {
            try
            {
                // 1. Cargar configuración de negocio desde Access
                string lugar = "";
                string impresora = "";
                string logoPath = "";
                string[] datosTicket = Array.Empty<string>();
                string[] pieDeTicket = Array.Empty<string>();
                bool conIva = false;

                using (var conexion = new OdbcConnection(_accessConn))
                {
<<<<<<< HEAD
                    Nombre = item.Nombre,
                    PrecioUnitario = Math.Round(item.Precio / 1.16, 2),
                    Cantidad = item.Cantidad,
                    Total = item.Subtotal,
                    Comentario = item.Comentario ?? ""
                });
            }

            Dictionary<string, double> totales = new Dictionary<string, double>();

            if (req.Descuento > 0)
            {
                totales.Add("Descuento", req.Descuento);
            }

            if (config.ConIva)
            {
                totales.Add("Subtotal", Math.Round(req.Total / 1.16, 2));
                totales.Add("IVA", Math.Round((req.Total / 1.16) * 0.16, 2));
            }

            totales.Add("Total", req.Total);
            string tipoVenta = "";
            string fechaEntrega = "";

            if (req.TipoVenta.Equals("CONTADO", StringComparison.OrdinalIgnoreCase))
            {
                totales.Add("Recibido", req.MontoRecibido > 0 ? req.MontoRecibido : req.Total);
                totales.Add("Cambio", req.Cambio);
                tipoVenta = "NOTA DE VENTA";
            }
            else if (req.TipoVenta.Equals("CREDITO", StringComparison.OrdinalIgnoreCase))
            {
                totales.Add("Abono", req.AbonoInicial);
                totales.Add("Saldo Insoluto", req.Restante);
                tipoVenta = "NOTA DE VENTA A CRÉDITO";
            }
            else if (req.TipoVenta.Equals("APARTADO", StringComparison.OrdinalIgnoreCase))
            {
                totales.Add("Abono", req.AbonoInicial);
                totales.Add("Restante", req.Restante);
                tipoVenta = "NOTA DE APARTADO";

                // Extrae "dd/MM/yyyy" si viene en Observaciones ("Fecha entrega: dd/MM/yyyy")
                if (!string.IsNullOrWhiteSpace(req.Observaciones) &&
                    req.Observaciones.StartsWith("Fecha entrega:", StringComparison.OrdinalIgnoreCase))
                {
                    fechaEntrega = req.Observaciones.Replace("Fecha entrega:", "", StringComparison.OrdinalIgnoreCase).Trim();
                }
            }

            global::TicketPrinter ticket = new global::TicketPrinter(
                config.DatosTicket,
                config.PieDeTicket,
                config.LogoPath,
                productosParaImprimir,
                req.Folio,
                "",
                req.Usuario,         // Mesero / Cajero
                req.Total,
                false,
                totales,
                req.MetodoPago,
                tipoVenta,
                req.NombreCliente,   // Cliente
                fechaEntrega         // Fecha de entrega propuesta (solo si aplica)
            );

            if (!string.IsNullOrWhiteSpace(config.Impresora))
            {
                ticket.ImprimirTicket(config.Impresora);
            }
            else
            {
                ticket.ImprimirTicket();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al procesar la impresión de la venta desde ImpresionPosService");
        }

        return Task.CompletedTask;
    }

    private (string Lugar, string Impresora, string LogoPath, string[] DatosTicket, string[] PieDeTicket, bool ConIva, bool EsMediaCarta) CargarConfiguracionNegocio()
    {
        string lugar = "";
        string impresora = "";
        string logoPath = @"C:\Jaeger Soft\LOGO.png";
        string[] datosTicket = Array.Empty<string>();
        string[] pieDeTicket = Array.Empty<string>();
        bool conIva = false;
        bool esMediaCarta = false;

        try
        {
            using (var conexion = new SqlConnection(_sqlConn))
            {
                conexion.Open();
                string query = "SELECT TOP 1 * FROM Configuracion WHERE Id = 1";
                using var cmd = new SqlCommand(query, conexion);
                using var reader = cmd.ExecuteReader();

                if (reader.Read())
                {
                    var schemaTable = reader.GetSchemaTable();
                    var columnasDisponibles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (schemaTable != null)
=======
                    conexion.Open();
                    string query = "SELECT TOP 1 * FROM Configuracion WHERE Id = 1";
                    using var cmd = new OdbcCommand(query, conexion);
                    using var reader = cmd.ExecuteReader();
                    if (reader.Read())
>>>>>>> parent of 1b5e28a (Actualizacion de proyecto sin credenciales)
                    {
                        lugar = reader["Lugar"]?.ToString() ?? "";
                        impresora = reader["Impresora"]?.ToString() ?? "";
                        logoPath = reader["logoPath"]?.ToString() ?? "";
                        conIva = reader["ConIva"] != DBNull.Value && Convert.ToBoolean(reader["ConIva"]);

<<<<<<< HEAD
                    // Busca el logo en "LogoPath" o "Logo" y valida ruta absoluta o relativa a wwwroot
                    string rawLogo = "";
                    if (columnasDisponibles.Contains("LogoPath") && reader["LogoPath"] != DBNull.Value)
                        rawLogo = reader["LogoPath"]?.ToString()?.Trim() ?? "";
                    else if (columnasDisponibles.Contains("Logo") && reader["Logo"] != DBNull.Value)
                        rawLogo = reader["Logo"]?.ToString()?.Trim() ?? "";

                    if (!string.IsNullOrWhiteSpace(rawLogo))
                    {
                        if (File.Exists(rawLogo))
                        {
                            logoPath = rawLogo;
                        }
                        else
                        {
                            string rutaWeb = Path.Combine(AppContext.BaseDirectory, "wwwroot", rawLogo.TrimStart('/', '\\'));
                            if (File.Exists(rutaWeb))
                                logoPath = rutaWeb;
                        }
                    }

                    if (columnasDisponibles.Contains("ConIva") && reader["ConIva"] != DBNull.Value)
                        conIva = Convert.ToBoolean(reader["ConIva"]);

                    if (columnasDisponibles.Contains("MediaCarta") && reader["MediaCarta"] != DBNull.Value)
                        esMediaCarta = Convert.ToBoolean(reader["MediaCarta"]);

                    if (columnasDisponibles.Contains("DatosTicket"))
                    {
=======
>>>>>>> parent of 1b5e28a (Actualizacion de proyecto sin credenciales)
                        string rawDatos = reader["DatosTicket"]?.ToString() ?? "";
                        datosTicket = rawDatos.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);

                        string rawPie = reader["PieDeTicket"]?.ToString() ?? "";
                        pieDeTicket = rawPie.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
                    }
                }
<<<<<<< HEAD
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error consultando la tabla Configuracion en SQL");
        }
=======
>>>>>>> parent of 1b5e28a (Actualizacion de proyecto sin credenciales)

                // 2. Mapear productos al modelo Producto que espera TicketPrinter
                List<global::Producto> productosTicket = new List<global::Producto>();
                foreach (var item in req.Items)
                {
                    productosTicket.Add(new global::Producto
                    {
                        Nombre = item.Nombre,
                        PrecioUnitario = item.Precio,
                        Cantidad = item.Cantidad,
                        Total = item.Subtotal,
                        Comentario = item.Comentario
                    });
                }

                // 3. Preparar el diccionario de totales
                Dictionary<string, double> totales = new Dictionary<string, double>();
                if (req.Descuento > 0)
                {
                    totales.Add("Descuento", req.Descuento);
                }

                if (conIva)
                {
                    totales.Add("Subtotal", Math.Round(req.Total / 1.16, 2));
                    totales.Add("IVA", Math.Round((req.Total / 1.16) * 0.16, 2));
                }

                totales.Add("Total", req.Total);

                string clienteImpresion = req.NombreCliente;
                string metodoPagoImpresion = req.MetodoPago;

                if (req.TipoVenta.Equals("CONTADO", StringComparison.OrdinalIgnoreCase))
                {
                    totales.Add("Recibido", req.MontoRecibido > 0 ? req.MontoRecibido : req.Total);
                    totales.Add("Cambio", req.Cambio);
                }
                else if (req.TipoVenta.Equals("CREDITO", StringComparison.OrdinalIgnoreCase))
                {
                    totales.Add("Abono", req.AbonoInicial);
                    totales.Add("Saldo Actual", req.Restante);
                }
                else if (req.TipoVenta.Equals("APARTADO", StringComparison.OrdinalIgnoreCase))
                {
                    totales.Add("Abono", req.AbonoInicial);
                    totales.Add("Restante", req.Restante);
                }

                // 4. Instanciar e Imprimir con TicketPrinter
                TicketPrinter ticketPrinter = new TicketPrinter(
                    datosTicket,
                    pieDeTicket,
                    logoPath,
                    productosTicket,
                    req.Folio,
                    "",
                    clienteImpresion,
                    req.Total,
                    false,
                    totales,
                    metodoPagoImpresion
                );

                if (!string.IsNullOrWhiteSpace(impresora))
                {
                    ticketPrinter.ImprimirTicket(impresora);
                }
                else
                {
                    ticketPrinter.ImprimirTicket();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al imprimir ticket con TicketPrinter");
            }
        });
    }
}
