using GuarderiaWeb.Data;
using GuarderiaWeb.Models.Entities;
using GuarderiaWeb.Models.Enums;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;
using System.Globalization;

namespace GuarderiaWeb.Services;

public interface IConfiguracionService
{
    Task<string> GetAsync(string clave, string valorDefault = "");
    Task<T> GetAsync<T>(string clave, T valorDefault = default!) where T : IParsable<T>;
    Task<TimeOnly> GetHoraAsync(string clave, TimeOnly valorDefault);
    Task SetAsync(string clave, string valor, int? usuarioId = null);
    Task<List<ConfiguracionSistema>> ObtenerPorGrupoAsync(string grupo);
    Task<List<string>> ObtenerGruposAsync();
    void InvalidarCache();
}

/// <summary>
/// Servicio Scoped que lee y escribe configuraciones del sistema desde BD,
/// con caché en memoria que expira cada 5 minutos.
/// </summary>
public class ConfiguracionService(ApplicationDbContext db) : IConfiguracionService
{
    // Caché compartida entre instancias (static) para que persista más allá de un scope Blazor.
    // El SemáForo protege la recarga concurrente.
    private static readonly ConcurrentDictionary<string, string> _cache = new();
    private static DateTime _ultimaCarga = DateTime.MinValue;
    private static readonly TimeSpan TiempoCache = TimeSpan.FromMinutes(5);
    private static readonly SemaphoreSlim _semaforo = new(1, 1);

    public async Task<string> GetAsync(string clave, string valorDefault = "")
    {
        await CargarCacheAsync();
        return _cache.TryGetValue(clave, out var valor) ? valor : valorDefault;
    }

    public async Task<T> GetAsync<T>(string clave, T valorDefault = default!) where T : IParsable<T>
    {
        var valor = await GetAsync(clave);
        if (string.IsNullOrEmpty(valor)) return valorDefault;

        return T.TryParse(valor, CultureInfo.InvariantCulture, out var resultado)
            ? resultado
            : valorDefault;
    }

    public async Task<TimeOnly> GetHoraAsync(string clave, TimeOnly valorDefault)
    {
        var valor = await GetAsync(clave);
        return TimeOnly.TryParseExact(valor, "HH:mm", out var hora) ? hora : valorDefault;
    }

    public async Task SetAsync(string clave, string valor, int? usuarioId = null)
    {
        var config = await db.Configuraciones.FirstOrDefaultAsync(c => c.Clave == clave);
        if (config == null)
            throw new KeyNotFoundException($"Configuración '{clave}' no existe.");

        config.Valor = valor;
        config.FechaActualizacion = DateTime.UtcNow;
        config.ActualizadoPorId = usuarioId;

        await db.SaveChangesAsync();

        // Actualizar caché estática inmediatamente
        _cache[clave] = valor;
    }

    public async Task<List<ConfiguracionSistema>> ObtenerPorGrupoAsync(string grupo)
    {
        return await db.Configuraciones
            .Where(c => c.Grupo == grupo)
            .OrderBy(c => c.Clave)
            .ToListAsync();
    }

    public async Task<List<string>> ObtenerGruposAsync()
    {
        return await db.Configuraciones
            .Select(c => c.Grupo)
            .Distinct()
            .OrderBy(g => g)
            .ToListAsync();
    }

    public void InvalidarCache()
    {
        _cache.Clear();
        _ultimaCarga = DateTime.MinValue;
    }

    /// <summary>Carga todas las configuraciones de BD al caché si expiró el TTL.</summary>
    private async Task CargarCacheAsync()
    {
        if (DateTime.UtcNow - _ultimaCarga < TiempoCache && _cache.Count > 0)
            return;

        await _semaforo.WaitAsync();
        try
        {
            // Doble verificación tras adquirir el lock
            if (DateTime.UtcNow - _ultimaCarga < TiempoCache && _cache.Count > 0)
                return;

            var configs = await db.Configuraciones.ToListAsync();

            foreach (var c in configs)
                _cache[c.Clave] = c.Valor;

            _ultimaCarga = DateTime.UtcNow;
        }
        finally
        {
            _semaforo.Release();
        }
    }
}
