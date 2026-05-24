using GuarderiaWeb.Data;
using GuarderiaWeb.Helpers;
using GuarderiaWeb.Models.Entities;
using GuarderiaWeb.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace GuarderiaWeb.Services;

/// <summary>
/// Gestiona el registro y administración de niños,
/// incluyendo la asignación automática y manual de grupos.
/// </summary>
public interface INinoService
{
    /// <summary>Registra un nuevo niño y lo asigna automáticamente al grupo según su edad.</summary>
    Task<Nino> RegistrarAsync(RegistroNinoDto dto, int padreId);

    /// <summary>Actualiza los datos del niño.</summary>
    Task ActualizarAsync(Nino nino);

    /// <summary>El admin reasigna el grupo del niño manualmente.</summary>
    Task ReasignarGrupoAsync(int ninoId, int grupoId, int adminId);

    /// <summary>Obtiene todos los niños activos de un padre.</summary>
    Task<List<Nino>> ObtenerPorPadreAsync(int padreId);

    /// <summary>Obtiene un niño por ID verificando que pertenece al padre indicado.</summary>
    Task<Nino?> ObtenerPorIdYPadreAsync(int ninoId, int padreId);

    /// <summary>Obtiene todos los niños activos de un grupo.</summary>
    Task<List<Nino>> ObtenerPorGrupoAsync(int grupoId);

    /// <summary>Asigna la tanda mensual al niño para el mes/año indicado.</summary>
    Task<InscripcionMensual> AsignarTandaAsync(int ninoId, int tandaId, int mes, int anio);

    /// <summary>Obtiene la inscripción mensual activa del niño para el mes/año.</summary>
    Task<InscripcionMensual?> ObtenerInscripcionAsync(int ninoId, int mes, int anio);
}

/// <summary>DTO para el registro de un niño.</summary>
public record RegistroNinoDto(
    string Nombre,
    string Apellido,
    DateTime FechaNacimiento,
    string? Alergias,
    string? Medicamentos,
    string? AutorizacionMedica,
    int TandaId
);

public class NinoService(
    ApplicationDbContext db,
    IConfiguracionService config) : INinoService
{
    /// <summary>
    /// Registra el niño y lo asigna automáticamente al grupo según su edad en meses.
    /// El rango de cada grupo se lee desde la configuración en BD.
    /// </summary>
    public async Task<Nino> RegistrarAsync(RegistroNinoDto dto, int padreId)
    {
        // Calcular edad actual en meses
        var edadMeses = CalculadoraHoras.EdadEnMeses(DateOnly.FromDateTime(dto.FechaNacimiento));

        // Buscar el grupo que corresponde a esa edad leyendo desde la BD
        var grupo = await DeterminarGrupoAsync(edadMeses);

        var nino = new Nino
        {
            Nombre = dto.Nombre.Trim(),
            Apellido = dto.Apellido.Trim(),
            FechaNacimiento = dto.FechaNacimiento,
            Alergias = dto.Alergias?.Trim(),
            Medicamentos = dto.Medicamentos?.Trim(),
            AutorizacionMedica = dto.AutorizacionMedica?.Trim(),
            PadreId = padreId,
            GrupoId = grupo?.Id,
            GrupoAsignadoManualmente = false,
            Activo = true,
            FechaInscripcion = DateTime.UtcNow
        };

        db.Ninos.Add(nino);
        await db.SaveChangesAsync();

        // Crear la inscripción mensual para el mes actual con la tanda seleccionada
        var hoy = DateTime.Today;
        await AsignarTandaAsync(nino.Id, dto.TandaId, hoy.Month, hoy.Year);

        return nino;
    }

    /// <summary>Actualiza los datos básicos del niño (sin cambiar grupo ni padre).</summary>
    public async Task ActualizarAsync(Nino nino)
    {
        db.Ninos.Update(nino);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Permite al administrador reasignar el grupo del niño manualmente.
    /// La flag GrupoAsignadoManualmente evita que se sobreescriba en recálculos automáticos.
    /// </summary>
    public async Task ReasignarGrupoAsync(int ninoId, int grupoId, int adminId)
    {
        var nino = await db.Ninos.FindAsync(ninoId)
            ?? throw new InvalidOperationException("Niño no encontrado.");

        nino.GrupoId = grupoId;
        nino.GrupoAsignadoManualmente = true;

        await db.SaveChangesAsync();
    }

    /// <summary>Retorna los niños activos del padre, incluyendo grupo e inscripción del mes actual.</summary>
    public async Task<List<Nino>> ObtenerPorPadreAsync(int padreId)
    {
        var hoy = DateTime.Today;
        return await db.Ninos
            .Include(n => n.Grupo)
            .Include(n => n.Inscripciones.Where(i => i.Mes == hoy.Month && i.Anio == hoy.Year && i.Activo))
                .ThenInclude(i => i.Tanda)
            .Where(n => n.PadreId == padreId && n.Activo)
            .ToListAsync();
    }

    /// <summary>Busca el niño por ID verificando que pertenece al padre.</summary>
    public async Task<Nino?> ObtenerPorIdYPadreAsync(int ninoId, int padreId) =>
        await db.Ninos
            .Include(n => n.Grupo)
            .FirstOrDefaultAsync(n => n.Id == ninoId && n.PadreId == padreId && n.Activo);

    /// <summary>Retorna los niños activos de un grupo, útil para la vista de la educadora.</summary>
    public async Task<List<Nino>> ObtenerPorGrupoAsync(int grupoId) =>
        await db.Ninos
            .Include(n => n.Padre).ThenInclude(p => p.Usuario)
            .Where(n => n.GrupoId == grupoId && n.Activo)
            .OrderBy(n => n.Nombre)
            .ToListAsync();

    /// <summary>
    /// Crea o actualiza la inscripción mensual del niño con la tanda seleccionada.
    /// Si ya existe inscripción activa para el mes, la reemplaza.
    /// </summary>
    public async Task<InscripcionMensual> AsignarTandaAsync(int ninoId, int tandaId, int mes, int anio)
    {
        // Desactivar inscripción existente si la hay
        var existente = await db.Inscripciones
            .FirstOrDefaultAsync(i => i.NinoId == ninoId && i.Mes == mes && i.Anio == anio && i.Activo);

        if (existente != null)
            existente.Activo = false;

        var nueva = new InscripcionMensual
        {
            NinoId = ninoId,
            TandaId = tandaId,
            Mes = mes,
            Anio = anio,
            FechaInscripcion = DateTime.UtcNow,
            Activo = true
        };

        db.Inscripciones.Add(nueva);
        await db.SaveChangesAsync();
        return nueva;
    }

    /// <summary>Retorna la inscripción mensual activa del niño para el mes/año indicado.</summary>
    public async Task<InscripcionMensual?> ObtenerInscripcionAsync(int ninoId, int mes, int anio) =>
        await db.Inscripciones
            .Include(i => i.Tanda)
            .FirstOrDefaultAsync(i => i.NinoId == ninoId && i.Mes == mes && i.Anio == anio && i.Activo);

    // ─── Métodos privados ─────────────────────────────────────────────────────

    /// <summary>
    /// Determina el grupo correspondiente a la edad del niño consultando
    /// la configuración de rangos en BD (no hardcodeado).
    /// </summary>
    private async Task<Grupo?> DeterminarGrupoAsync(int edadMeses)
    {
        // Leer rangos de edad de la configuración en BD
        var gateadoresMin = await config.GetAsync<int>("Grupo.Gateadores.EdadMin", 14);
        var gateadoresMax = await config.GetAsync<int>("Grupo.Gateadores.EdadMax", 18);
        var caminantesMin = await config.GetAsync<int>("Grupo.Caminantes.EdadMin", 19);
        var caminantesMax = await config.GetAsync<int>("Grupo.Caminantes.EdadMax", 24);

        if (edadMeses >= gateadoresMin && edadMeses <= gateadoresMax)
            return await db.Grupos.FirstOrDefaultAsync(g => g.Nombre == "Gateadores");

        if (edadMeses >= caminantesMin && edadMeses <= caminantesMax)
            return await db.Grupos.FirstOrDefaultAsync(g => g.Nombre == "Caminantes");

        return null; // Fuera de rango, el admin asigna manualmente
    }
}
