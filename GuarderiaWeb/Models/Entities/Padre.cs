using GuarderiaWeb.Models.Enums;

namespace GuarderiaWeb.Models.Entities;

public class Padre
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public string Telefono { get; set; } = string.Empty;
    public string? Direccion { get; set; }

    /// <summary>Estado actual de verificación del padre en el flujo de 3 pasos.</summary>
    public EstadoVerificacionPadre EstadoVerificacion { get; set; } = EstadoVerificacionPadre.Pendiente;

    /// <summary>Token GUID enviado por correo para verificar el email. Null una vez usado.</summary>
    public string? TokenVerificacion { get; set; }

    /// <summary>Fecha límite del token de verificación (24 horas desde el registro).</summary>
    public DateTime? TokenExpiracion { get; set; }

    /// <summary>Fecha en que el admin aprobó la cuenta (auditoría).</summary>
    public DateTime? FechaVerificacion { get; set; }

    /// <summary>Id del admin que aprobó la cuenta (auditoría).</summary>
    public int? VerificadoPorAdminId { get; set; }

    /// <summary>Fecha en que se registró el padre en el sistema.</summary>
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

    public bool EstaVerificado => EstadoVerificacion == EstadoVerificacionPadre.Verificado;
    public bool EmailVerificado => EstadoVerificacion >= EstadoVerificacionPadre.EmailVerificado;

    public Usuario Usuario { get; set; } = null!;
    public DatosFiscales? DatosFiscales { get; set; }
    public ICollection<Nino> Ninos { get; set; } = [];
    public ICollection<Factura> Facturas { get; set; } = [];
}
