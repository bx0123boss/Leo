namespace PuntoVentaWeb.Models
{
    public class VentaDetalladaInfo
    {
        public string FolioVisual { get; set; } = string.Empty;
        public string FolioConsulta { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public string Estatus { get; set; } = string.Empty;
        public decimal Descuento { get; set; }
        public string TipoPago { get; set; } = string.Empty;
        public decimal MontoTotal { get; set; }

        // Datos de Cliente
        public string Cliente { get; set; } = "PUBLICO EN GENERAL";
        public string Direccion { get; set; } = string.Empty;

        // Datos de Cotización vinculada
        public string DatosCotizacion { get; set; } = string.Empty;
        public string Observaciones { get; set; } = string.Empty;

        // Partidas de VentasContado
        public List<VentaProductoItem> Productos { get; set; } = new();
    }

    public class VentaProductoItem
    {
        public int Id { get; set; }
        public string IdProducto { get; set; } = string.Empty;
        public decimal Cantidad { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public decimal MontoTotal { get; set; }
        public decimal Utilidad { get; set; }
    }
}