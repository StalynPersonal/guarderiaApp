using GuarderiaWeb.Models.Enums;

namespace GuarderiaWeb.Models.Entities;

/// <summary>
/// Nota de crédito fiscal emitida sobre una factura pagada.
/// Contiene el NCF tipo NC y referencia el NCF original, ambos requeridos por la DGII.
/// Una factura puede tener varias notas de crédito, pero la suma de sus montos
/// no puede superar el total de la factura original.
/// </summary>
public class NotaCredito
{
    public int Id { get; set; }

    /// <summary>
    /// Número de referencia interna auto-generado al emitir la nota de crédito.
    /// Formato: N-{Año}-{Secuencial:D4} — ej. N-2026-0001.
    /// El secuencial reinicia en 1 cada año. Independiente del NCF fiscal.
    /// </summary>
    public string NumeroNotaCredito { get; set; } = string.Empty;

    /// <summary>Factura original sobre la que se emite esta nota de crédito.</summary>
    public int FacturaId { get; set; }

    /// <summary>NCF tipo E34 generado secuencialmente por el sistema (requerido DGII).</summary>
    public string NumeroComprobante { get; set; } = string.Empty;

    /// <summary>NCF de la factura original — exigido por la DGII en el cuerpo del NC.</summary>
    public string NCFOriginal { get; set; } = string.Empty;

    /// <summary>
    /// Número interno de la factura original (ej. F-2026-0001).
    /// Se almacena aquí para que sea visible en la nota sin necesidad de navegar a la factura.
    /// </summary>
    public string NumeroFacturaOriginal { get; set; } = string.Empty;

    /// <summary>Motivo de la nota de crédito (descripción legible para el padre y la DGII).</summary>
    public string Motivo { get; set; } = string.Empty;

    /// <summary>Monto acreditado (sin ITBIS). Validado para no superar el total de la factura.</summary>
    public decimal Monto { get; set; }

    public DateTime FechaEmision { get; set; } = DateTime.UtcNow;

    /// <summary>Administrador que autorizó y generó esta nota de crédito.</summary>
    public int GeneradaPorAdminId { get; set; }

    // ── Campos DGII e-CF ─────────────────────────────────────────────────────
    /// <summary>Código de seguridad devuelto por la DGII antes de generar el XML del e-CF.</summary>
    public string? CodigoSeguridad { get; set; }

    /// <summary>Clave de rastreo devuelta por la DGII al recibir el XML (TrackId / KeyXml).</summary>
    public string? KeyXml { get; set; }

    /// <summary>Mensaje de respuesta de la DGII — éxito o detalle del error.</summary>
    public string? RespuestaDGII { get; set; }

    /// <summary>Estado del proceso de envío del e-CF de la nota de crédito a la DGII.</summary>
    public EstadoEnvioDGII EstadoEnvioDGII { get; set; } = EstadoEnvioDGII.Pendiente;

    // ── Navegación ───────────────────────────────────────────────────────────
    public Factura Factura { get; set; } = null!;
    public Usuario GeneradaPorAdmin { get; set; } = null!;
}
