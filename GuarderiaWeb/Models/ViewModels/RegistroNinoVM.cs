using System.ComponentModel.DataAnnotations;

namespace GuarderiaWeb.Models.ViewModels;

public class RegistroNinoVM
{
    [Required(ErrorMessage = "El nombre es requerido")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "El apellido es requerido")]
    public string Apellido { get; set; } = string.Empty;

    [Required(ErrorMessage = "La fecha de nacimiento es requerida")]
    public DateTime FechaNacimiento { get; set; }

    public string? Alergias { get; set; }
    public string? Medicamentos { get; set; }
    public string? AutorizacionMedica { get; set; }

    [Required(ErrorMessage = "Seleccione una tanda")]
    public int TandaId { get; set; }
}
