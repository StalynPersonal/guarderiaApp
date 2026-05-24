namespace GuarderiaWeb.Models.Entities;

public class CategoriaAlimento
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public string? Icono { get; set; }   // nombre de icono Bootstrap o emoji
    public int Orden { get; set; } = 0;
    public bool Activo { get; set; } = true;

    public ICollection<Alimento> Alimentos { get; set; } = [];
}
