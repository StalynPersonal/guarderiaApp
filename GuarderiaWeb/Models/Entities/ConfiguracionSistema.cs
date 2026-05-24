using GuarderiaWeb.Models.Enums;

namespace GuarderiaWeb.Models.Entities;

public class ConfiguracionSistema
{
    public int Id { get; set; }
    public string Clave { get; set; } = string.Empty;
    public string Valor { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public TipoCampo Tipo { get; set; } = TipoCampo.Texto;
    public string Grupo { get; set; } = string.Empty;
    public bool EsSecreto { get; set; } = false;   // para credenciales cifradas
    public DateTime FechaActualizacion { get; set; } = DateTime.UtcNow;
    public int? ActualizadoPorId { get; set; }
}
