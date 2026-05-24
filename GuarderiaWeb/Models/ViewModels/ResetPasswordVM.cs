using System.ComponentModel.DataAnnotations;

namespace GuarderiaWeb.Models.ViewModels;

public class ResetPasswordVM
{
    [Required]
    public string Token { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es requerida")]
    [MinLength(8, ErrorMessage = "Mínimo 8 caracteres")]
    public string NuevaPassword { get; set; } = string.Empty;
}
