namespace GuarderiaWeb.Models.Entities;

public class DetalleFactura
{
    public int Id { get; set; }
    public int FacturaId { get; set; }
    public string Descripcion { get; set; } = string.Empty;
    public decimal Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public decimal Subtotal { get; set; }
    /// <summary>true cuando esta línea corresponde a la mensualidad de tanda; false para horas extra u otros cargos.</summary>
    public bool EsTanda { get; set; }

    public Factura Factura { get; set; } = null!;
}
