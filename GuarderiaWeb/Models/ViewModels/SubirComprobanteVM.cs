using System.ComponentModel.DataAnnotations;

namespace GuarderiaWeb.Models.ViewModels;

public class SubirComprobanteVM
{
    [Required]
    public int FacturaId { get; set; }

    [Required(ErrorMessage = "Seleccione el método de pago")]
    public string MetodoPago { get; set; } = string.Empty;   // Transferencia / Depósito

    public string? ReferenciaBancaria { get; set; }

    [Required(ErrorMessage = "El monto es requerido")]
    [Range(0.01, double.MaxValue, ErrorMessage = "El monto debe ser mayor a 0")]
    public decimal Monto { get; set; }

    public string? Notas { get; set; }
}
