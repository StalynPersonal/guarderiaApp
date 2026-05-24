namespace GuarderiaWeb.Models.Entities;

public class Alimento
{
    public int Id { get; set; }
    public int CategoriaId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public bool Activo { get; set; } = true;
    public int Orden { get; set; } = 0;

    public CategoriaAlimento Categoria { get; set; } = null!;
    public ICollection<ActividadAlimento> ActividadAlimentos { get; set; } = [];
}
