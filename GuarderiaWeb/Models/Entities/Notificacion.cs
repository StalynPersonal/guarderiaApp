namespace GuarderiaWeb.Models.Entities;

public class Notificacion
{
    public int Id { get; set; }
    public int UsuarioDestinoId { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string Mensaje { get; set; } = string.Empty;
    /// <summary>Id del tipo de evento (tabla TiposEvento).</summary>
    public int Tipo { get; set; }
    public bool Leida { get; set; } = false;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime? FechaLeida { get; set; }

    public Usuario UsuarioDestino { get; set; } = null!;
}
