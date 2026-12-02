namespace PuntoVentaWeb.Models
{
    public class VentaReporte
    {
        public int Id { get; set; }
        public decimal Monto { get; set; }
        public DateTime Fecha { get; set; }
        public string Folio { get; set; } = string.Empty;
        public string Estatus { get; set; } = string.Empty;
        public decimal Descuento { get; set; }
        public string TipoPago { get; set; } = string.Empty;

        // Desglose Ventas Normales
        public decimal Efectivo { get; set; }
        public decimal Tarjeta { get; set; }
        public decimal Transferencia { get; set; }

        // Exclusivo VentasB
        public string? FolioA { get; set; }
    }
}