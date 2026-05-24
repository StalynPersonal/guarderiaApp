namespace GuarderiaWeb.Models.Entities;

public class TandaHorario
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public TimeOnly HoraEntrada { get; set; }
    public TimeOnly HoraSalida { get; set; }
    public decimal CostoMensual { get; set; }
    public bool Activo { get; set; } = true;

    public string Descripcion => $"{HoraEntrada:HH:mm} - {HoraSalida:HH:mm}";

    public ICollection<InscripcionMensual> Inscripciones { get; set; } = [];
}
