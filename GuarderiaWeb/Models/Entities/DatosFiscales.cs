namespace GuarderiaWeb.Models.Entities;

public class DatosFiscales
{
    public int Id { get; set; }
    public int PadreId { get; set; }
    public string RncCedula { get; set; } = string.Empty;
    public string RazonSocial { get; set; } = string.Empty;
    public string Direccion { get; set; } = string.Empty;
    public string CorreoFacturacion { get; set; } = string.Empty;
    public string? RegimenFiscal { get; set; }
    public int? TipoComprobantePorDefectoId { get; set; }
    public bool Validado { get; set; } = false;
    public DateTime FechaActualizacion { get; set; } = DateTime.UtcNow;

    public Padre Padre { get; set; } = null!;
    public TipoComprobanteFiscal? TipoComprobantePorDefecto { get; set; }
}
