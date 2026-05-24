using GuarderiaWeb.Data;
using GuarderiaWeb.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace GuarderiaWeb.Services;

public interface IAuditoriaService
{
    /// <summary>
    /// Registra una acción de auditoría. El guardado se hace de forma independiente
    /// para no interferir con la transacción principal.
    /// </summary>
    Task RegistrarAsync(string accion, string entidad, int? entidadId, string descripcion, int? usuarioId = null, string usuarioNombre = "");
}

public class AuditoriaService(IDbContextFactory<ApplicationDbContext> dbFactory, ILogger<AuditoriaService> logger) : IAuditoriaService
{
    public async Task RegistrarAsync(string accion, string entidad, int? entidadId, string descripcion, int? usuarioId = null, string usuarioNombre = "")
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync();
            db.Auditoria.Add(new RegistroAuditoria
            {
                Fecha         = DateTime.UtcNow,
                Accion        = accion,
                Entidad       = entidad,
                EntidadId     = entidadId,
                Descripcion   = descripcion,
                UsuarioId     = usuarioId,
                UsuarioNombre = usuarioNombre
            });
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // La auditoría no debe romper el flujo principal
            logger.LogWarning(ex, "No se pudo registrar auditoría: {Accion} {Entidad} {Id}", accion, entidad, entidadId);
        }
    }
}
