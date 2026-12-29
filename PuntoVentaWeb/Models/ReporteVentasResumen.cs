namespace PuntoVentaWeb.Models
{
    public enum PeriodoReporte
    {
        Hoy,
        Ayer,
        EstaSemana,
        EsteMes,
        MesAnterior,
        Personalizado
    }

    public class ReporteVentasFiltro
    {
        public DateTime FechaInicio { get; set; } = DateTime.Today;
        public DateTime FechaFin { get; set; } = DateTime.Today;
        public string? Folio { get; set; }
        public string? Estatus { get; set; }
        public string? TipoPago { get; set; }
        public string? Cajero { get; set; }
        public int Pagina { get; set; } = 1;
        public int TamanoPagina { get; set; } = 15;
        public string Orden { get; set; } = "fecha";
        public bool Descendente { get; set; } = true;
    }

    public class ReporteVentasKpis
    {
        public decimal TotalVendido { get; set; }
        public int TicketsActivos { get; set; }
        public int TicketsCancelados { get; set; }
        public decimal TotalDescuentos { get; set; }
        public decimal VentaMaxima { get; set; }
        public decimal VentaMinima { get; set; }

        public decimal TotalEfectivo { get; set; }
        public decimal TotalTarjeta { get; set; }
        public decimal TotalTransferencia { get; set; }

        public decimal TicketPromedio =>
            TicketsActivos > 0 ? Math.Round(TotalVendido / TicketsActivos, 2) : 0m;
    }

    public class ReporteVentasResultado
    {
        public List<VentaReporte> Ventas { get; set; } = new();
        public int TotalRegistros { get; set; }
        public ReporteVentasKpis Kpis { get; set; } = new();

        public List<VentaPorDia> VentasPorDia { get; set; } = new();
        public List<VentaPorHora> VentasPorHora { get; set; } = new();
        public List<VentaPorMetodoPago> VentasPorMetodoPago { get; set; } = new();
        public List<ProductoMasVendido> ProductosMasVendidos { get; set; } = new();
        public List<VentaPorCajero> VentasPorCajero { get; set; } = new();
        public List<VentaPorCategoria> VentasPorCategoria { get; set; } = new();
    }

    public class VentaPorDia
    {
        public DateTime Fecha { get; set; }
        public decimal Importe { get; set; }
        public int Tickets { get; set; }
    }

    public class VentaPorHora
    {
        public int Hora { get; set; }
        public decimal Importe { get; set; }
        public int Tickets { get; set; }
    }

    public class VentaPorMetodoPago
    {
        public string Metodo { get; set; } = string.Empty;
        public decimal Importe { get; set; }
        public decimal Porcentaje { get; set; }
    }

    public class ProductoMasVendido
    {
        public string IdProducto { get; set; } = string.Empty;
        public string Producto { get; set; } = string.Empty;
        public decimal Cantidad { get; set; }
        public decimal Importe { get; set; }
    }

    public class VentaPorCajero
    {
        public string Cajero { get; set; } = string.Empty;
        public int Tickets { get; set; }
        public decimal Importe { get; set; }
    }

    public class VentaPorCategoria
    {
        public string Categoria { get; set; } = string.Empty;
        public decimal Importe { get; set; }
    }

    public class ReporteVentasOpciones
    {
        public List<string> Estatus { get; set; } = new();
        public List<string> TiposPago { get; set; } = new();
        public List<string> Cajeros { get; set; } = new();
    }
}
