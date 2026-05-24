namespace GuarderiaWeb.Models.Entities;

public class TipoComprobanteFiscal
{
    public int Id { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public int SecuencialDesde { get; set; } = 1;
    public int SecuencialHasta { get; set; } = 999999999;
    public int SecuencialActual { get; set; } = 0;
    public int Longitud { get; set; } = 11;
    public DateTime? FechaVencimiento { get; set; }
    public bool Activo { get; set; } = true;

    /// <summary>Indica si los padres pueden seleccionar este tipo al registrar sus datos fiscales.</summary>
    public bool VisibleParaPadres { get; set; } = true;

    /// <summary>Devuelve el próximo NCF formateado: código + secuencial rellenado con ceros.</summary>
    public string ProximoNCF =>
        Codigo + (SecuencialActual + 1).ToString().PadLeft(Longitud - Codigo.Length, '0');

    /// <summary>Indica si el secuencial ya alcanzó el límite autorizado.</summary>
    public bool RangoAgotado => SecuencialActual >= SecuencialHasta;

    /// <summary>Indica si la autorización está vencida.</summary>
    public bool Vencido => FechaVencimiento.HasValue && FechaVencimiento.Value < DateTime.Today;

    public ICollection<Factura> Facturas { get; set; } = [];
    public ICollection<DatosFiscales> DatosFiscalesDefault { get; set; } = [];
}
