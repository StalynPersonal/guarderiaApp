namespace GuarderiaWeb.Models.Entities;

public class ConfiguracionNotificacion
{
    public int Id { get; set; }
    /// <summary>Id del tipo de evento (tabla TiposEvento).</summary>
    public int TipoEvento { get; set; }
    public bool CanalDashboard { get; set; } = true;
    public bool CanalEmail { get; set; } = true;
    public bool CanalWhatsApp { get; set; } = false;

    public ICollection<PlantillaNotificacion> Plantillas { get; set; } = [];
    public TipoEventoCatalogo TipoEventoCatalogo { get; set; } = null!;
}
