using GuarderiaWeb.Models.Enums;

namespace GuarderiaWeb.Models.Entities;

public class Factura
{
    public int Id { get; set; }

    /// <summary>
    /// Número de referencia interna auto-generado al crear la factura.
    /// Formato: F-{Año}-{Secuencial:D4} — ej. F-2026-0001.
    /// El secuencial reinicia en 1 cada año. Independiente del NCF fiscal.
    /// </summary>
    public string NumeroFactura { get; set; } = string.Empty;

    public string NumeroComprobante { get; set; } = string.Empty;
    public int TipoComprobanteFiscalId { get; set; }
    public int PadreId { get; set; }
    public int NinoId { get; set; }
    public int Mes { get; set; }
    public int Anio { get; set; }
    public DateTime FechaEmision { get; set; } = DateTime.UtcNow;
    public decimal Subtotal { get; set; }
    public decimal Itbis { get; set; }
    public decimal Total { get; set; }
    public EstadoPago EstadoPago { get; set; } = EstadoPago.Pendiente;
    public DateTime FechaVencimiento { get; set; }
    public string? RutaPdfBlob { get; set; }
    public string? RutaXmlBlob { get; set; }
    public string? MotivoAnulacion { get; set; }
    /// <summary>Snapshot completo de la factura en JSON al momento de su emisión.</summary>
    public string? SnapshotJson { get; set; }

    // ── Campos DGII e-CF ─────────────────────────────────────────────────────
    /// <summary>Código de seguridad devuelto por la DGII antes de generar el XML.</summary>
    public string? CodigoSeguridad { get; set; }
    /// <summary>Clave de rastreo devuelta por la DGII al recibir el XML (TrackId / KeyXml).</summary>
    public string? KeyXml { get; set; }
    /// <summary>Mensaje de respuesta de la DGII — éxito o detalle del error.</summary>
    public string? RespuestaDGII { get; set; }
    /// <summary>Estado del proceso de envío del e-CF a la DGII.</summary>
    public EstadoEnvioDGII EstadoEnvioDGII { get; set; } = EstadoEnvioDGII.Pendiente;

    public TipoComprobanteFiscal TipoComprobanteFiscal { get; set; } = null!;
    public Padre Padre { get; set; } = null!;
    public Nino Nino { get; set; } = null!;
    public ICollection<DetalleFactura> Detalles { get; set; } = [];
    public ICollection<Pago> Pagos { get; set; } = [];
    /// <summary>Notas de crédito emitidas sobre esta factura.</summary>
    public ICollection<NotaCredito> NotasCredito { get; set; } = [];
}
