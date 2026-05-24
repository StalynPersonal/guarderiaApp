namespace GuarderiaWeb.Models.Entities;

public class Grupo
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public int EdadMinMeses { get; set; }
    public int EdadMaxMeses { get; set; }
    public int? EducadoraId { get; set; }

    public Educadora? Educadora { get; set; }
    public ICollection<Nino> Ninos { get; set; } = [];
}
