using System.ComponentModel.DataAnnotations;

namespace GuarderiaWeb.Models.ViewModels;

public class LoginVM
{
    [Required(ErrorMessage = "El correo es requerido")]
    [EmailAddress(ErrorMessage = "Correo no válido")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es requerida")]
    public string Password { get; set; } = string.Empty;

    public string? IpAddress { get; set; }
}
