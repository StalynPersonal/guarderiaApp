namespace GuarderiaWeb.Models.Entities;

/// <summary>
/// Registro inmutable de cada acción relevante realizada en el sistema (crear, editar, desactivar, etc.).
/// Solo se inserta, nunca se modifica ni elimina.
/// </summary>
public class RegistroAuditoria
{
    public int Id { get; set; }

    /// <summary>Momento exacto (UTC) en que ocurrió la acción.</summary>
    public DateTime Fecha { get; set; } = DateTime.UtcNow;

    /// <summary>Id del usuario que ejecutó la acción (null = sistema/seed).</summary>
    public int? UsuarioId { get; set; }

    /// <summary>Nombre completo del usuario en el momento del registro (snapshot).</summary>
    public string UsuarioNombre { get; set; } = string.Empty;

    /// <summary>Tipo de acción: Crear, Editar, Desactivar, Activar, Eliminar, Login, etc.</summary>
    public string Accion { get; set; } = string.Empty;

    /// <summary>Nombre de la entidad afectada: Nino, Padre, Usuario, Factura, etc.</summary>
    public string Entidad { get; set; } = string.Empty;

    /// <summary>Id del registro afectado.</summary>
    public int? EntidadId { get; set; }

    /// <summary>Descripción legible de lo que cambió.</summary>
    public string Descripcion { get; set; } = string.Empty;

    public Usuario? Usuario { get; set; }
}
