namespace GuarderiaWeb.Models;

/// <summary>
/// Snapshot inmutable de una factura serializado como JSON en Factura.SnapshotJson.
/// Contiene todos los datos necesarios para mostrar o imprimir la factura
/// sin necesidad de joins adicionales ni archivos externos.
/// </summary>
public class FacturaSnapshot
{
    /// <summary>Datos de la guardería al momento de la emisión.</summary>
    public InfoGuarderia Guarderia { get; set; } = new();

    /// <summary>Datos fiscales del padre al momento de la emisión.</summary>
    public InfoPadre Padre { get; set; } = new();

    /// <summary>Nombre completo del niño.</summary>
    public string NombreNino { get; set; } = string.Empty;

    /// <summary>Número de comprobante fiscal (NCF).</summary>
    public string NumeroComprobante { get; set; } = string.Empty;

    /// <summary>Descripción del tipo de comprobante (ej. "Factura de Consumo").</summary>
    public string TipoComprobante { get; set; } = string.Empty;

    /// <summary>Mes de la factura (1-12).</summary>
    public int Mes { get; set; }

    /// <summary>Año de la factura.</summary>
    public int Anio { get; set; }

    public DateTime FechaEmision { get; set; }
    public DateTime FechaVencimiento { get; set; }

    public List<LineaDetalle> Detalles { get; set; } = [];

    public decimal Subtotal { get; set; }
    public decimal Itbis { get; set; }
    public decimal PorcentajeItbis { get; set; }
    public decimal Total { get; set; }

    /// <summary>Datos bancarios para instrucciones de pago.</summary>
    public InfoBanco Banco { get; set; } = new();

    public class InfoGuarderia
    {
        public string Nombre { get; set; } = string.Empty;
        public string RNC { get; set; } = string.Empty;
        public string Direccion { get; set; } = string.Empty;
        public string Telefono { get; set; } = string.Empty;
    }

    public class InfoPadre
    {
        public string NombreCompleto { get; set; } = string.Empty;
        public string RncCedula { get; set; } = string.Empty;
        public string RazonSocial { get; set; } = string.Empty;
        public string Direccion { get; set; } = string.Empty;
        public string CorreoFacturacion { get; set; } = string.Empty;
    }

    public class LineaDetalle
    {
        public string Descripcion { get; set; } = string.Empty;
        public decimal Cantidad { get; set; }
        public decimal PrecioUnitario { get; set; }
        public decimal Subtotal { get; set; }
        public bool EsTanda { get; set; }
    }

    public class InfoBanco
    {
        public string NombreBanco { get; set; } = string.Empty;
        public string NumeroCuenta { get; set; } = string.Empty;
        public string Titular { get; set; } = string.Empty;
    }
}
