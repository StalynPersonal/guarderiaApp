namespace GuarderiaWeb.Models.Entities;

/// <summary>
/// Almacena el archivo del comprobante de pago de forma separada de la tabla Pagos.
/// Al mantener los bytes en una tabla aparte, todas las consultas sobre Pagos
/// (listados, reportes, validaciones) nunca cargan el binario a menos que
/// se solicite explícitamente mediante un JOIN o Include a esta tabla.
/// </summary>
public class PagoComprobante
{
    public int Id { get; set; }

    /// <summary>FK 1:1 con la tabla Pagos.</summary>
    public int PagoId { get; set; }

    /// <summary>
    /// Bytes del archivo tal como fue subido por el padre.
    /// Se almacena como VARBINARY(MAX) — sin codificación Base64,
    /// lo que evita el 33 % de overhead que genera esa representación.
    /// </summary>
    public byte[] Datos { get; set; } = [];

    /// <summary>MIME type del archivo: image/jpeg, image/png, application/pdf, etc.</summary>
    public string ContentType { get; set; } = string.Empty;

    /// <summary>Nombre original del archivo subido por el padre (ej. comprobante.jpg).</summary>
    public string NombreArchivo { get; set; } = string.Empty;

    /// <summary>Fecha y hora en que se guardó el archivo (UTC).</summary>
    public DateTime FechaSubida { get; set; } = DateTime.UtcNow;

    // ── Navegación ───────────────────────────────────────────────────────────
    public Pago Pago { get; set; } = null!;
}
