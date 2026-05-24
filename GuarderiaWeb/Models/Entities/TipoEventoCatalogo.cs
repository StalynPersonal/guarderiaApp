namespace GuarderiaWeb.Models.Entities;

/// <summary>
/// Catálogo de tipos de evento para notificaciones.
/// Fuente de verdad en BD — reemplaza al enum TipoEvento.
/// </summary>
public class TipoEventoCatalogo
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
}
