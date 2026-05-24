namespace GuarderiaWeb.Models.Entities;

// Tabla puente: qué alimentos se le dieron al niño en un registro de actividad de alimentación
public class ActividadAlimento
{
    public int Id { get; set; }
    public int ActividadDiariaId { get; set; }
    public int AlimentoId { get; set; }
    public string? Cantidad { get; set; }   // ej. "1 porción", "medio plato"
    public string? Observacion { get; set; }

    public ActividadDiaria ActividadDiaria { get; set; } = null!;
    public Alimento Alimento { get; set; } = null!;
}
