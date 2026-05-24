namespace GuarderiaWeb.Models.Entities;

public class Nino
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public DateTime FechaNacimiento { get; set; }
    public string? Alergias { get; set; }
    public string? Medicamentos { get; set; }
    public string? AutorizacionMedica { get; set; }
    public int PadreId { get; set; }
    public int? GrupoId { get; set; }
    public bool GrupoAsignadoManualmente { get; set; } = false;
    public bool Activo { get; set; } = true;
    public DateTime FechaInscripcion { get; set; } = DateTime.UtcNow;

    public int EdadEnMeses =>
        (int)((DateTime.Today - FechaNacimiento.Date).TotalDays / 30.4375);

    public string NombreCompleto => $"{Nombre} {Apellido}";

    public Padre Padre { get; set; } = null!;
    public Grupo? Grupo { get; set; }
    public ICollection<InscripcionMensual> Inscripciones { get; set; } = [];
    public ICollection<AsistenciaDiaria> Asistencias { get; set; } = [];
    public ICollection<ActividadDiaria> Actividades { get; set; } = [];
    public ICollection<Factura> Facturas { get; set; } = [];
}
