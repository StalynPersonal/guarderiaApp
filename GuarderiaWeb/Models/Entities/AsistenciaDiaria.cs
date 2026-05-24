using GuarderiaWeb.Models.Enums;

namespace GuarderiaWeb.Models.Entities;

public class AsistenciaDiaria
{
    public int Id { get; set; }
    public int NinoId { get; set; }
    public DateOnly Fecha { get; set; }
    public TimeOnly? HoraEntrada { get; set; }
    public TimeOnly? HoraSalida { get; set; }
    public int? TandaId { get; set; }
    public EstadoAsistencia Estado { get; set; } = EstadoAsistencia.Ausente;
    public int? RegistradaPorEducadoraId { get; set; }
    public bool CheckInPorPadre { get; set; } = false;
    public bool CheckOutPorPadre { get; set; } = false;

    /// <summary>
    /// Observación de la educadora cuando el niño está ausente.
    /// Ej: "Llamó el padre, niño enfermo", "Vacaciones familiares".
    /// </summary>
    public string? ObservacionAusencia { get; set; }

    public Nino Nino { get; set; } = null!;
    public TandaHorario? Tanda { get; set; }
    public Educadora? RegistradaPorEducadora { get; set; }
    public HoraExtra? HoraExtra { get; set; }
}
