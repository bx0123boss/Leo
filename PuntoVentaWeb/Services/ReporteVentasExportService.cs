using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using PuntoVentaWeb.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Color = QuestPDF.Infrastructure.Color;

namespace PuntoVentaWeb.Services
{
    public class ReporteVentasExportService
    {
        private static readonly XLColor ColorEncabezado = XLColor.FromHtml("#212529");
        private static readonly XLColor ColorSeccion = XLColor.FromHtml("#e9ecef");
        private const string FormatoMonedaExcel = "$#,##0.00";
        private const string FormatoFechaExcel = "dd/MM/yyyy HH:mm";
        private const string FormatoFechaCortaExcel = "dd/MM/yyyy";
        private const string FormatoPorcentajeExcel = "0.0%";

        public byte[] GenerarCsv(ReporteVentasResultado resultado, ReporteVentasFiltro filtro)
        {
            var sb = new StringBuilder();

            void Line(params string[] celdas)
            {
                sb.AppendLine(string.Join(",", celdas.Select(CsvEscape)));
            }

            Line("REPORTE DE VENTAS");
            Line("Periodo", DescribirPeriodo(filtro));
            Line("Filtros", DescribirFiltros(filtro));
            Line("Generado", DateTime.Now.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture));
            Line();
            Line("INDICADORES");
            Line("Indicador", "Valor");
            Line("Total vendido", MontoCsv(resultado.Kpis.TotalVendido));
            Line("Tickets activos", resultado.Kpis.TicketsActivos.ToString(CultureInfo.InvariantCulture));
            Line("Tickets cancelados", resultado.Kpis.TicketsCancelados.ToString(CultureInfo.InvariantCulture));
            Line("Ticket promedio", MontoCsv(resultado.Kpis.TicketPromedio));
            Line("Total descuentos", MontoCsv(resultado.Kpis.TotalDescuentos));
            Line("Venta máxima", MontoCsv(resultado.Kpis.VentaMaxima));
            Line("Venta mínima", MontoCsv(resultado.Kpis.VentaMinima));
            Line("Efectivo", MontoCsv(resultado.Kpis.TotalEfectivo));
            Line("Tarjeta", MontoCsv(resultado.Kpis.TotalTarjeta));
            Line("Transferencia", MontoCsv(resultado.Kpis.TotalTransferencia));
            Line("Total registros filtrados", resultado.TotalRegistros.ToString(CultureInfo.InvariantCulture));
            Line();
            Line("DETALLE DE VENTAS");
            Line("Folio", "Fecha", "Estatus", "Cajero", "TipoPago", "Descuento", "Monto",
                "Efectivo", "Tarjeta", "Transferencia");

            foreach (var venta in resultado.Ventas)
            {
                Line(
                    venta.Folio,
                    venta.Fecha.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                    venta.Estatus,
                    venta.Cajero,
                    string.IsNullOrWhiteSpace(venta.TipoPagoNormalizado) ? venta.TipoPago : venta.TipoPagoNormalizado,
                    MontoCsv(venta.Descuento),
                    MontoCsv(venta.Monto),
                    MontoCsv(venta.Efectivo),
                    MontoCsv(venta.Tarjeta),
                    MontoCsv(venta.Transferencia));
            }

            byte[] contenido = Encoding.UTF8.GetBytes(sb.ToString());
            byte[] prefijo = Encoding.UTF8.GetPreamble();
            byte[] archivo = new byte[prefijo.Length + contenido.Length];
            Buffer.BlockCopy(prefijo, 0, archivo, 0, prefijo.Length);
            Buffer.BlockCopy(contenido, 0, archivo, prefijo.Length, contenido.Length);
            return archivo;
        }

        public byte[] GenerarExcel(ReporteVentasResultado resultado, ReporteVentasFiltro filtro)
        {
            using var workbook = new XLWorkbook();

            CrearHojaResumen(workbook, resultado, filtro);
            CrearHojaAnalisis(workbook, resultado);
            CrearHojaVentas(workbook, resultado);

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }

        public byte[] GenerarPdf(ReporteVentasResultado resultado, ReporteVentasFiltro filtro)
        {
            QuestPDF.Settings.License = LicenseType.Community;

            Color colorPrimario = Color.FromHex("#0d6efd");
            Color colorOscuro = Color.FromHex("#212529");

            return Document.Create(document =>
            {
                document.Page(page =>
                {
                    page.Size(PageSizes.Letter.Landscape());
                    page.Margin(0.8f, Unit.Centimetre);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(8).FontFamily("Arial"));

                    page.Header().Column(col =>
                    {
                        col.Item().Row(row =>
                        {
                            row.RelativeItem().Column(c =>
                            {
                                c.Item().Text("REPORTE DE VENTAS").FontSize(16).Bold().FontColor(colorOscuro);
                                c.Item().PaddingTop(2).Text($"Periodo: {DescribirPeriodo(filtro)}").FontSize(8);
                                c.Item().Text($"Filtros: {DescribirFiltros(filtro)}").FontSize(8).FontColor(Colors.Grey.Darken1);
                            });

                            row.ConstantItem(165).AlignRight().Column(c =>
                            {
                                c.Item().Text($"Generado: {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(8);
                                c.Item().Text($"Registros filtrados: {resultado.TotalRegistros}").FontSize(8);
                            });
                        });

                        col.Item().PaddingTop(4).LineHorizontal(2).LineColor(colorPrimario);
                    });

                    page.Content().PaddingVertical(8).Column(col =>
                    {
                        col.Item().Text("Indicadores").Bold().FontSize(10).FontColor(colorOscuro);
                        col.Item().PaddingTop(3).Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                for (int i = 0; i < 5; i++)
                                    columns.RelativeColumn();
                            });

                            var cultura = CultureInfo.GetCultureInfo("es-MX");

                            void CeldaIndicador(string indicador, string valor)
                            {
                                table.Cell()
                                    .Background(Colors.Grey.Lighten4)
                                    .Border(1)
                                    .BorderColor(Colors.White)
                                    .PaddingVertical(4)
                                    .PaddingHorizontal(6)
                                    .Column(c =>
                                    {
                                        c.Item().Text(indicador).FontSize(6.5f).FontColor(Colors.Grey.Darken2);
                                        c.Item().PaddingTop(1).Text(valor).FontSize(8.5f).Bold().FontColor(colorOscuro);
                                    });
                            }

                            CeldaIndicador("Total vendido", resultado.Kpis.TotalVendido.ToString("C2", cultura));
                            CeldaIndicador("Tickets activos", resultado.Kpis.TicketsActivos.ToString());
                            CeldaIndicador("Tickets cancelados", resultado.Kpis.TicketsCancelados.ToString());
                            CeldaIndicador("Ticket promedio", resultado.Kpis.TicketPromedio.ToString("C2", cultura));
                            CeldaIndicador("Total de descuentos", resultado.Kpis.TotalDescuentos.ToString("C2", cultura));
                            CeldaIndicador("Venta máxima", resultado.Kpis.VentaMaxima.ToString("C2", cultura));
                            CeldaIndicador("Venta mínima", resultado.Kpis.VentaMinima.ToString("C2", cultura));
                            CeldaIndicador("Efectivo", resultado.Kpis.TotalEfectivo.ToString("C2", cultura));
                            CeldaIndicador("Tarjeta", resultado.Kpis.TotalTarjeta.ToString("C2", cultura));
                            CeldaIndicador("Transferencia", resultado.Kpis.TotalTransferencia.ToString("C2", cultura));
                        });

                        col.Item().PaddingTop(8).Text("Detalle de ventas").Bold().FontSize(10).FontColor(colorOscuro);

                        if (resultado.Ventas.Count == 0)
                        {
                            col.Item().PaddingTop(3).Text("No hay ventas que coincidan con el periodo y los filtros seleccionados.")
                                .FontSize(8).FontColor(Colors.Grey.Darken1);
                        }
                        else
                        {
                            col.Item().PaddingTop(3).Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.RelativeColumn(1.1f);
                                    columns.RelativeColumn(1.4f);
                                    columns.RelativeColumn(0.9f);
                                    columns.RelativeColumn(1.2f);
                                    columns.RelativeColumn(1.1f);
                                    columns.RelativeColumn(0.9f);
                                    columns.RelativeColumn(1);
                                    columns.RelativeColumn(0.85f);
                                    columns.RelativeColumn(0.85f);
                                    columns.RelativeColumn(0.95f);
                                });

                                table.Header(header =>
                                {
                                    IContainer EstiloEncabezado(IContainer c) =>
                                        c.Background(colorOscuro).PaddingVertical(3).PaddingHorizontal(3);

                                    header.Cell().Element(EstiloEncabezado).Text("FOLIO").FontColor(Colors.White).Bold().FontSize(6.5f);
                                    header.Cell().Element(EstiloEncabezado).Text("FECHA").FontColor(Colors.White).Bold().FontSize(6.5f);
                                    header.Cell().Element(EstiloEncabezado).Text("ESTATUS").FontColor(Colors.White).Bold().FontSize(6.5f);
                                    header.Cell().Element(EstiloEncabezado).Text("CAJERO").FontColor(Colors.White).Bold().FontSize(6.5f);
                                    header.Cell().Element(EstiloEncabezado).Text("TIPO PAGO").FontColor(Colors.White).Bold().FontSize(6.5f);
                                    header.Cell().Element(EstiloEncabezado).AlignRight().Text("DESCUENTO").FontColor(Colors.White).Bold().FontSize(6.5f);
                                    header.Cell().Element(EstiloEncabezado).AlignRight().Text("MONTO").FontColor(Colors.White).Bold().FontSize(6.5f);
                                    header.Cell().Element(EstiloEncabezado).AlignRight().Text("EFECTIVO").FontColor(Colors.White).Bold().FontSize(6.5f);
                                    header.Cell().Element(EstiloEncabezado).AlignRight().Text("TARJETA").FontColor(Colors.White).Bold().FontSize(6.5f);
                                    header.Cell().Element(EstiloEncabezado).AlignRight().Text("TRANSF.").FontColor(Colors.White).Bold().FontSize(6.5f);
                                });

                                for (int i = 0; i < resultado.Ventas.Count; i++)
                                {
                                    var venta = resultado.Ventas[i];
                                    Color fondo = i % 2 == 0 ? Colors.White : Colors.Grey.Lighten4;

                                    IContainer EstiloCelda(IContainer c) =>
                                        c.Background(fondo).BorderBottom(1).BorderColor(Colors.Grey.Lighten3)
                                            .PaddingVertical(2).PaddingHorizontal(3);

                                    table.Cell().Element(EstiloCelda).Text(venta.Folio).FontSize(6.5f);
                                    table.Cell().Element(EstiloCelda).Text(venta.Fecha.ToString("dd/MM/yyyy HH:mm")).FontSize(6.5f);
                                    table.Cell().Element(EstiloCelda).Text(venta.Estatus).FontSize(6.5f);
                                    table.Cell().Element(EstiloCelda).Text(venta.Cajero).FontSize(6.5f);
                                    table.Cell().Element(EstiloCelda)
                                        .Text(string.IsNullOrWhiteSpace(venta.TipoPagoNormalizado) ? venta.TipoPago : venta.TipoPagoNormalizado)
                                        .FontSize(6.5f);
                                    table.Cell().Element(EstiloCelda).AlignRight().Text(venta.Descuento.ToString("C2", CultureInfo.GetCultureInfo("es-MX"))).FontSize(6.5f);
                                    table.Cell().Element(EstiloCelda).AlignRight().Text(venta.Monto.ToString("C2", CultureInfo.GetCultureInfo("es-MX"))).FontSize(6.5f).Bold();
                                    table.Cell().Element(EstiloCelda).AlignRight().Text(venta.Efectivo.ToString("C2", CultureInfo.GetCultureInfo("es-MX"))).FontSize(6.5f);
                                    table.Cell().Element(EstiloCelda).AlignRight().Text(venta.Tarjeta.ToString("C2", CultureInfo.GetCultureInfo("es-MX"))).FontSize(6.5f);
                                    table.Cell().Element(EstiloCelda).AlignRight().Text(venta.Transferencia.ToString("C2", CultureInfo.GetCultureInfo("es-MX"))).FontSize(6.5f);
                                }
                            });
                        }
                    });

                    page.Footer().Column(col =>
                    {
                        col.Item().LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                        col.Item().PaddingTop(2).Row(row =>
                        {
                            row.RelativeItem().Text("Reporte de ventas").FontSize(6).FontColor(Colors.Grey.Darken1);
                            row.RelativeItem().AlignRight().Text(text =>
                            {
                                text.Span("Página ").FontSize(6);
                                text.CurrentPageNumber().FontSize(6);
                                text.Span(" de ").FontSize(6);
                                text.TotalPages().FontSize(6);
                            });
                        });
                    });
                });
            }).GeneratePdf();
        }

        private static void CrearHojaResumen(XLWorkbook workbook, ReporteVentasResultado resultado, ReporteVentasFiltro filtro)
        {
            var ws = workbook.Worksheets.Add("Resumen");

            ws.Cell(1, 1).Value = "REPORTE DE VENTAS";
            ws.Range(1, 1, 1, 4).Merge();
            ws.Range(1, 1, 1, 4).Style.Fill.BackgroundColor = ColorEncabezado;
            ws.Cell(1, 1).Style.Font.Bold = true;
            ws.Cell(1, 1).Style.Font.FontSize = 16;
            ws.Cell(1, 1).Style.Font.FontColor = XLColor.White;
            ws.Cell(1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            ws.Cell(2, 1).Value = "Periodo";
            ws.Cell(2, 2).Value = DescribirPeriodo(filtro);
            ws.Range(2, 2, 2, 4).Merge();
            ws.Cell(3, 1).Value = "Filtros";
            ws.Cell(3, 2).Value = DescribirFiltros(filtro);
            ws.Range(3, 2, 3, 4).Merge();
            ws.Cell(4, 1).Value = "Generado";
            ws.Cell(4, 2).Value = DateTime.Now;
            ws.Cell(4, 2).Style.DateFormat.Format = FormatoFechaExcel;
            ws.Range(4, 2, 4, 4).Merge();

            int row = 6;
            row = EscribirTituloSeccion(ws, row, "Indicadores", 4);
            ws.Cell(row, 1).Value = "Indicador";
            ws.Cell(row, 2).Value = "Valor";
            EstilarEncabezado(ws.Range(row, 1, row, 2));
            row++;

            EscribirKpi(ws, ref row, "Total vendido", resultado.Kpis.TotalVendido, FormatoMonedaExcel);
            EscribirKpi(ws, ref row, "Tickets activos", resultado.Kpis.TicketsActivos);
            EscribirKpi(ws, ref row, "Tickets cancelados", resultado.Kpis.TicketsCancelados);
            EscribirKpi(ws, ref row, "Ticket promedio", resultado.Kpis.TicketPromedio, FormatoMonedaExcel);
            EscribirKpi(ws, ref row, "Total descuentos", resultado.Kpis.TotalDescuentos, FormatoMonedaExcel);
            EscribirKpi(ws, ref row, "Venta máxima", resultado.Kpis.VentaMaxima, FormatoMonedaExcel);
            EscribirKpi(ws, ref row, "Venta mínima", resultado.Kpis.VentaMinima, FormatoMonedaExcel);
            EscribirKpi(ws, ref row, "Efectivo", resultado.Kpis.TotalEfectivo, FormatoMonedaExcel);
            EscribirKpi(ws, ref row, "Tarjeta", resultado.Kpis.TotalTarjeta, FormatoMonedaExcel);
            EscribirKpi(ws, ref row, "Transferencia", resultado.Kpis.TotalTransferencia, FormatoMonedaExcel);
            EscribirKpi(ws, ref row, "Total registros filtrados", resultado.TotalRegistros);

            row++;
            row = EscribirTituloSeccion(ws, row, "Ventas por método de pago", 4);
            ws.Cell(row, 1).Value = "Método";
            ws.Cell(row, 2).Value = "Importe";
            ws.Cell(row, 3).Value = "Porcentaje";
            EstilarEncabezado(ws.Range(row, 1, row, 3));
            row++;

            foreach (var metodo in resultado.VentasPorMetodoPago)
            {
                ws.Cell(row, 1).Value = metodo.Metodo;
                ws.Cell(row, 2).Value = metodo.Importe;
                ws.Cell(row, 2).Style.NumberFormat.Format = FormatoMonedaExcel;
                ws.Cell(row, 3).Value = metodo.Porcentaje / 100m;
                ws.Cell(row, 3).Style.NumberFormat.Format = FormatoPorcentajeExcel;
                row++;
            }

            row++;
            row = EscribirTituloSeccion(ws, row, "Ventas por cajero", 4);
            ws.Cell(row, 1).Value = "Cajero";
            ws.Cell(row, 2).Value = "Tickets";
            ws.Cell(row, 3).Value = "Importe";
            EstilarEncabezado(ws.Range(row, 1, row, 3));
            row++;

            foreach (var cajero in resultado.VentasPorCajero)
            {
                ws.Cell(row, 1).Value = cajero.Cajero;
                ws.Cell(row, 2).Value = cajero.Tickets;
                ws.Cell(row, 3).Value = cajero.Importe;
                ws.Cell(row, 3).Style.NumberFormat.Format = FormatoMonedaExcel;
                row++;
            }

            ws.Column(1).Width = 30;
            ws.Column(2).Width = 20;
            ws.Column(3).Width = 14;
            ws.Column(4).Width = 18;
            ws.SheetView.FreezeRows(1);
        }

        private static void CrearHojaAnalisis(XLWorkbook workbook, ReporteVentasResultado resultado)
        {
            var ws = workbook.Worksheets.Add("Análisis");
            ws.Cell(1, 1).Value = "ANÁLISIS DEL PERIODO";
            ws.Range(1, 1, 1, 4).Merge();
            ws.Range(1, 1, 1, 4).Style.Fill.BackgroundColor = ColorEncabezado;
            ws.Cell(1, 1).Style.Font.Bold = true;
            ws.Cell(1, 1).Style.Font.FontSize = 14;
            ws.Cell(1, 1).Style.Font.FontColor = XLColor.White;
            ws.Cell(1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            int row = 3;
            row = EscribirTituloSeccion(ws, row, "Ventas por día", 4);
            ws.Cell(row, 1).Value = "Fecha";
            ws.Cell(row, 2).Value = "Importe";
            ws.Cell(row, 3).Value = "Tickets";
            EstilarEncabezado(ws.Range(row, 1, row, 3));
            row++;

            foreach (var dia in resultado.VentasPorDia)
            {
                ws.Cell(row, 1).Value = dia.Fecha;
                ws.Cell(row, 1).Style.DateFormat.Format = FormatoFechaCortaExcel;
                ws.Cell(row, 2).Value = dia.Importe;
                ws.Cell(row, 2).Style.NumberFormat.Format = FormatoMonedaExcel;
                ws.Cell(row, 3).Value = dia.Tickets;
                row++;
            }

            row++;
            row = EscribirTituloSeccion(ws, row, "Ventas por hora", 4);
            ws.Cell(row, 1).Value = "Hora";
            ws.Cell(row, 2).Value = "Importe";
            ws.Cell(row, 3).Value = "Tickets";
            EstilarEncabezado(ws.Range(row, 1, row, 3));
            row++;

            foreach (var hora in resultado.VentasPorHora)
            {
                ws.Cell(row, 1).Value = hora.Hora;
                ws.Cell(row, 2).Value = hora.Importe;
                ws.Cell(row, 2).Style.NumberFormat.Format = FormatoMonedaExcel;
                ws.Cell(row, 3).Value = hora.Tickets;
                row++;
            }

            row++;
            row = EscribirTituloSeccion(ws, row, "Productos más vendidos", 4);
            ws.Cell(row, 1).Value = "#";
            ws.Cell(row, 2).Value = "Producto";
            ws.Cell(row, 3).Value = "Cantidad";
            ws.Cell(row, 4).Value = "Importe";
            EstilarEncabezado(ws.Range(row, 1, row, 4));
            row++;

            for (int i = 0; i < resultado.ProductosMasVendidos.Count; i++)
            {
                var producto = resultado.ProductosMasVendidos[i];
                ws.Cell(row, 1).Value = i + 1;
                ws.Cell(row, 2).Value = producto.Producto;
                ws.Cell(row, 3).Value = producto.Cantidad;
                ws.Cell(row, 4).Value = producto.Importe;
                ws.Cell(row, 4).Style.NumberFormat.Format = FormatoMonedaExcel;
                row++;
            }

            row++;
            row = EscribirTituloSeccion(ws, row, "Ventas por categoría", 4);
            ws.Cell(row, 1).Value = "Categoría";
            ws.Cell(row, 2).Value = "Importe";
            EstilarEncabezado(ws.Range(row, 1, row, 2));
            row++;

            foreach (var categoria in resultado.VentasPorCategoria)
            {
                ws.Cell(row, 1).Value = categoria.Categoria;
                ws.Cell(row, 2).Value = categoria.Importe;
                ws.Cell(row, 2).Style.NumberFormat.Format = FormatoMonedaExcel;
                row++;
            }

            ws.Column(1).Width = 24;
            ws.Column(2).Width = 42;
            ws.Column(3).Width = 14;
            ws.Column(4).Width = 18;
            ws.SheetView.FreezeRows(1);
        }

        private static void CrearHojaVentas(XLWorkbook workbook, ReporteVentasResultado resultado)
        {
            var ws = workbook.Worksheets.Add("Ventas");

            string[] encabezados =
            {
                "Folio", "Fecha", "Estatus", "Cajero", "TipoPago",
                "Descuento", "Monto", "Efectivo", "Tarjeta", "Transferencia"
            };

            for (int i = 0; i < encabezados.Length; i++)
                ws.Cell(1, i + 1).Value = encabezados[i];

            EstilarEncabezado(ws.Range(1, 1, 1, encabezados.Length));

            for (int i = 0; i < resultado.Ventas.Count; i++)
            {
                var venta = resultado.Ventas[i];
                int row = i + 2;

                ws.Cell(row, 1).Value = venta.Folio;
                ws.Cell(row, 2).Value = venta.Fecha;
                ws.Cell(row, 2).Style.DateFormat.Format = FormatoFechaExcel;
                ws.Cell(row, 3).Value = venta.Estatus;
                ws.Cell(row, 4).Value = venta.Cajero;
                ws.Cell(row, 5).Value = string.IsNullOrWhiteSpace(venta.TipoPagoNormalizado)
                    ? venta.TipoPago
                    : venta.TipoPagoNormalizado;
                ws.Cell(row, 6).Value = venta.Descuento;
                ws.Cell(row, 6).Style.NumberFormat.Format = FormatoMonedaExcel;
                ws.Cell(row, 7).Value = venta.Monto;
                ws.Cell(row, 7).Style.NumberFormat.Format = FormatoMonedaExcel;
                ws.Cell(row, 8).Value = venta.Efectivo;
                ws.Cell(row, 8).Style.NumberFormat.Format = FormatoMonedaExcel;
                ws.Cell(row, 9).Value = venta.Tarjeta;
                ws.Cell(row, 9).Style.NumberFormat.Format = FormatoMonedaExcel;
                ws.Cell(row, 10).Value = venta.Transferencia;
                ws.Cell(row, 10).Style.NumberFormat.Format = FormatoMonedaExcel;
            }

            ws.Column(1).Width = 16;
            ws.Column(2).Width = 18;
            ws.Column(3).Width = 13;
            ws.Column(4).Width = 18;
            ws.Column(5).Width = 18;
            ws.Column(6).Width = 13;
            ws.Column(7).Width = 14;
            ws.Column(8).Width = 13;
            ws.Column(9).Width = 13;
            ws.Column(10).Width = 15;

            ws.SheetView.FreezeRows(1);
            int ultimaFila = Math.Max(1, resultado.Ventas.Count + 1);
            ws.Range(1, 1, ultimaFila, encabezados.Length).SetAutoFilter();
        }

        private static int EscribirTituloSeccion(IXLWorksheet ws, int row, string titulo, int columnas)
        {
            ws.Cell(row, 1).Value = titulo;
            var rango = ws.Range(row, 1, row, columnas);
            rango.Merge();
            rango.Style.Fill.BackgroundColor = ColorSeccion;
            ws.Cell(row, 1).Style.Font.Bold = true;
            return row + 1;
        }

        private static void EstilarEncabezado(IXLRange rango)
        {
            rango.Style.Font.Bold = true;
            rango.Style.Font.FontColor = XLColor.White;
            rango.Style.Fill.BackgroundColor = ColorEncabezado;
        }

        private static void EscribirKpi(
            IXLWorksheet ws,
            ref int row,
            string indicador,
            XLCellValue valor,
            string? formato = null)
        {
            ws.Cell(row, 1).Value = indicador;
            var celda = ws.Cell(row, 2);
            celda.Value = valor;

            if (!string.IsNullOrEmpty(formato))
                celda.Style.NumberFormat.Format = formato;

            row++;
        }

        private static string DescribirPeriodo(ReporteVentasFiltro filtro)
        {
            return $"{filtro.FechaInicio:dd/MM/yyyy} al {filtro.FechaFin:dd/MM/yyyy}";
        }

        private static string DescribirFiltros(ReporteVentasFiltro filtro)
        {
            var filtros = new List<string>();

            if (!string.IsNullOrWhiteSpace(filtro.Folio))
                filtros.Add($"Folio: {filtro.Folio.Trim()}");
            if (!string.IsNullOrWhiteSpace(filtro.Estatus))
                filtros.Add($"Estatus: {filtro.Estatus.Trim()}");
            if (!string.IsNullOrWhiteSpace(filtro.TipoPago))
                filtros.Add($"Tipo de pago: {filtro.TipoPago.Trim()}");
            if (!string.IsNullOrWhiteSpace(filtro.Cajero))
                filtros.Add($"Cajero: {filtro.Cajero.Trim()}");

            return filtros.Count == 0 ? "Sin filtros adicionales" : string.Join(" | ", filtros);
        }

        private static string CsvEscape(string? valor)
        {
            string texto = valor ?? string.Empty;

            if (texto.Contains(',') || texto.Contains('"') || texto.Contains('\n') || texto.Contains('\r'))
                return $"\"{texto.Replace("\"", "\"\"")}\"";

            return texto;
        }

        private static string MontoCsv(decimal valor)
        {
            return valor.ToString("0.00", CultureInfo.InvariantCulture);
        }
    }
}
