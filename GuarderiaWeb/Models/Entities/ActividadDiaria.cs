using GuarderiaWeb.Models.Enums;

namespace GuarderiaWeb.Models.Entities;

public class ActividadDiaria
{
    public int Id { get; set; }
    public int NinoId { get; set; }
    public DateOnly Fecha { get; set; }
    public TipoActividad Tipo { get; set; }
    public TimeOnly Hora { get; set; }
    public string? Descripcion { get; set; }
    public int EducadoraId { get; set; }

    // Campos específicos por tipo
    public TimeOnly? HoraFin { get; set; }         // Para siesta
    public string? SubTipo { get; set; }            // Para pañal: "mojado"/"sucio", alimentación: tipo
    public EstadoAnimo? Animo { get; set; }         // Para estado de ánimo
    public string? NotaIncidente { get; set; }      // Para incidente

    public Nino Nino { get; set; } = null!;
    public Educadora Educadora { get; set; } = null!;
    public ICollection<ActividadAlimento> AlimentosDados { get; set; } = [];
}
