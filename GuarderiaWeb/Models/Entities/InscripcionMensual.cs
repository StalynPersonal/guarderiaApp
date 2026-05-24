namespace GuarderiaWeb.Models.Entities;

public class InscripcionMensual
{
    public int Id { get; set; }
    public int NinoId { get; set; }
    public int TandaId { get; set; }
    public int Mes { get; set; }
    public int Anio { get; set; }
    public DateTime FechaInscripcion { get; set; } = DateTime.UtcNow;
    public bool Activo { get; set; } = true;

    public Nino Nino { get; set; } = null!;
    public TandaHorario Tanda { get; set; } = null!;
}
