namespace GuarderiaWeb.Models.Entities;

public class Educadora
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }

    /// <summary>Número de teléfono de contacto de la educadora (obligatorio).</summary>
    public string Telefono { get; set; } = string.Empty;

    /// <summary>Fecha en que se registró la educadora en el sistema.</summary>
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

    public Usuario Usuario { get; set; } = null!;

    /// <summary>Grupos que tiene asignados esta educadora (relación N:1 — varios grupos, una educadora).</summary>
    public ICollection<Grupo> Grupos { get; set; } = [];

    public ICollection<ActividadDiaria> Actividades { get; set; } = [];
    public ICollection<AsistenciaDiaria> AsistenciasRegistradas { get; set; } = [];
}
