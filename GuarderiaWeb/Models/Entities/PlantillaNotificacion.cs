using GuarderiaWeb.Models.Enums;

namespace GuarderiaWeb.Models.Entities;

public class PlantillaNotificacion
{
    public int Id { get; set; }
    public int ConfiguracionNotificacionId { get; set; }
    /// <summary>Denormalizado de ConfiguracionNotificacion para simplificar las queries por evento.</summary>
    public int TipoEvento { get; set; }
    public CanalNotificacion Canal { get; set; }
    public string Asunto { get; set; } = string.Empty;
    public string Cuerpo { get; set; } = string.Empty;

    /// <summary>
    /// Nombre del template aprobado en Meta Business Manager para el canal WhatsApp.
    /// Ejemplo: "factura_generada", "pago_validado", "recordatorio_salida".
    /// Si está vacío, se intenta enviar texto libre (requiere ventana de 24h activa).
    /// Solo aplica cuando Canal == WhatsApp.
    /// </summary>
    public string? NombreTemplateMeta { get; set; }

    public ConfiguracionNotificacion ConfiguracionNotificacion { get; set; } = null!;
    public TipoEventoCatalogo TipoEventoCatalogo { get; set; } = null!;
}
