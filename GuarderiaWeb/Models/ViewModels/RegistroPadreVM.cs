using System.ComponentModel.DataAnnotations;

namespace GuarderiaWeb.Models.ViewModels;

public class RegistroPadreVM
{
    [Required(ErrorMessage = "El nombre es requerido")]
    [MaxLength(100)]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "El apellido es requerido")]
    [MaxLength(100)]
    public string Apellido { get; set; } = string.Empty;

    [Required(ErrorMessage = "El correo es requerido")]
    [EmailAddress(ErrorMessage = "Correo no válido")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "El teléfono es requerido")]
    [Phone(ErrorMessage = "Teléfono no válido")]
    public string Telefono { get; set; } = string.Empty;

    [Required(ErrorMessage = "La direccion es requerida")]
    [MaxLength(250)]
    public string Direccion { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es requerida")]
    [MinLength(8, ErrorMessage = "Mínimo 8 caracteres")]
    public string Password { get; set; } = string.Empty;

    // Solo validación en cliente — no se envía al servidor
    public string ConfirmarPassword { get; set; } = string.Empty;
}
