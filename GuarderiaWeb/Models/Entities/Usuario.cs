using GuarderiaWeb.Models.Enums;

namespace GuarderiaWeb.Models.Entities;

public class Usuario
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public RolUsuario Rol { get; set; }
    public bool Activo { get; set; } = true;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime? UltimoAcceso { get; set; }

    /// <summary>Token GUID para restablecer contraseña. Null cuando no hay solicitud activa.</summary>
    public string? TokenResetPassword { get; set; }

    /// <summary>Fecha límite del token de reset (1 hora desde la solicitud).</summary>
    public DateTime? TokenResetExpiracion { get; set; }

    public string NombreCompleto => $"{Nombre} {Apellido}";

    public Padre? Padre { get; set; }
    public Educadora? Educadora { get; set; }
    public ICollection<Notificacion> Notificaciones { get; set; } = [];
}
