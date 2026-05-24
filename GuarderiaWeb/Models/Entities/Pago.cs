namespace GuarderiaWeb.Models.Entities;

public class Pago
{
    public int Id { get; set; }

    /// <summary>
    /// Número de referencia interna auto-generado al registrar el comprobante.
    /// Formato: P-{Año}-{Secuencial:D4} — ej. P-2026-0001.
    /// El secuencial reinicia en 1 cada año.
    /// </summary>
    public string NumeroPago { get; set; } = string.Empty;

    public int FacturaId { get; set; }

    /// <summary>
    /// Número interno de la factura pagada (ej. F-2026-0001), guardado al momento del pago
    /// para que sea visible en el recibo sin necesidad de navegar a la factura.
    /// </summary>
    public string NumeroFacturaOriginal { get; set; } = string.Empty;

    public DateTime FechaPago { get; set; } = DateTime.UtcNow;
    public decimal Monto { get; set; }
    public string MetodoPago { get; set; } = string.Empty;
    public string? ReferenciaBancaria { get; set; }
    public int? ValidadoPorAdminId { get; set; }
    public DateTime? FechaValidacion { get; set; }
    public string? Notas { get; set; }
    public bool Rechazado { get; set; } = false;
    public string? MotivoRechazo { get; set; }

    /// <summary>Indica si el padre adjuntó un comprobante al registrar el pago.</summary>
    public bool TieneComprobante => Comprobante is not null;

    // ── Navegación ───────────────────────────────────────────────────────────
    public Factura Factura { get; set; } = null!;
    public Usuario? ValidadoPorAdmin { get; set; }

    /// <summary>
    /// Comprobante del pago — null si el padre no adjuntó archivo.
    /// Al estar en tabla separada, EF Core no lo carga salvo que se haga
    /// Include(p => p.Comprobante) explícitamente.
    /// </summary>
    public PagoComprobante? Comprobante { get; set; }
}
