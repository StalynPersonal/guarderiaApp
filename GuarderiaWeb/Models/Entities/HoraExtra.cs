namespace GuarderiaWeb.Models.Entities;

public class HoraExtra
{
    public int Id { get; set; }
    public int AsistenciaId { get; set; }
    public int MinutosExtra { get; set; }
    public decimal CostoCalculado { get; set; }
    public bool Aplicado { get; set; } = false;

    public AsistenciaDiaria Asistencia { get; set; } = null!;
}
