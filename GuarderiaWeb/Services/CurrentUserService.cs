using GuarderiaWeb.Data;
using GuarderiaWeb.Models.Enums;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace GuarderiaWeb.Services;

/// <summary>
/// Servicio scoped que expone el UsuarioId, PadreId/EducadoraId y estado de verificación
/// del usuario autenticado. Usa IDbContextFactory para crear su propio DbContext aislado
/// y evitar colisiones con el DbContext inyectado directamente en las páginas.
/// </summary>
public interface ICurrentUserService
{
    Task<int> GetUsuarioIdAsync();
    Task<int> GetPadreIdAsync();
    Task<int> GetEducadoraIdAsync();
    Task<EstadoVerificacionPadre?> GetEstadoVerificacionAsync();
}

public class CurrentUserService(
    AuthenticationStateProvider authStateProvider,
    IDbContextFactory<ApplicationDbContext> dbFactory) : ICurrentUserService
{
    private int _usuarioId;
    private int _padreId;
    private int _educadoraId;
    private EstadoVerificacionPadre? _estadoVerificacion;
    private bool _cargado;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public async Task<int> GetUsuarioIdAsync()
    {
        await EnsureCargadoAsync();
        return _usuarioId;
    }

    public async Task<int> GetPadreIdAsync()
    {
        await EnsureCargadoAsync();
        return _padreId;
    }

    public async Task<int> GetEducadoraIdAsync()
    {
        await EnsureCargadoAsync();
        return _educadoraId;
    }

    public async Task<EstadoVerificacionPadre?> GetEstadoVerificacionAsync()
    {
        await EnsureCargadoAsync();
        return _estadoVerificacion;
    }

    private async Task EnsureCargadoAsync()
    {
        if (_cargado) return;

        await _lock.WaitAsync();
        try
        {
            if (_cargado) return;

            var authState = await authStateProvider.GetAuthenticationStateAsync();
            var idStr = authState.User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(idStr, out _usuarioId) || _usuarioId == 0)
            {
                _cargado = true;
                return;
            }

            // Contexto propio — no comparte instancia con el Db inyectado en las páginas
            await using var db = await dbFactory.CreateDbContextAsync();

            var padreInfo = await db.Padres
                .Where(p => p.UsuarioId == _usuarioId)
                .Select(p => new { p.Id, p.EstadoVerificacion })
                .FirstOrDefaultAsync();

            if (padreInfo is not null)
            {
                _padreId            = padreInfo.Id;
                _estadoVerificacion = padreInfo.EstadoVerificacion;
            }

            _educadoraId = await db.Educadoras
                .Where(e => e.UsuarioId == _usuarioId)
                .Select(e => e.Id)
                .FirstOrDefaultAsync();

            _cargado = true;
        }
        finally
        {
            _lock.Release();
        }
    }
}
