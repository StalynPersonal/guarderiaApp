using GuarderiaWeb.Data;
using GuarderiaWeb.Helpers;
using GuarderiaWeb.Models.Entities;
using GuarderiaWeb.Models.Enums;
using GuarderiaWeb.Services.Notificaciones;
using Microsoft.EntityFrameworkCore;

namespace GuarderiaWeb.Services;

/// <summary>
/// Gestiona el check-in/check-out diario, calcula horas extra y genera alertas de horario.
/// Todas las horas límite se leen desde la configuración en BD para permitir ajustes sin código.
/// </summary>
public interface IHorarioService
{
    /// <summary>Registra la hora de entrada del niño (check-in por el padre).</summary>
    Task<AsistenciaDiaria> CheckInAsync(int ninoId, int padreId);

    /// <summary>Registra la hora de salida del niño (check-out por el padre) y calcula horas extra.</summary>
    Task<(AsistenciaDiaria asistencia, HoraExtra? horaExtra)> CheckOutAsync(int ninoId, int padreId);

    /// <summary>
    /// La educadora marca asistencia manualmente para la fecha indicada.
    /// Permite corregir asistencia de días anteriores sin afectar el registro de hoy.
    /// </summary>
    Task<AsistenciaDiaria> MarcarAsistenciaAsync(int ninoId, int educadoraId, EstadoAsistencia estado, string? observacion, DateOnly? fecha = null);

    /// <summary>Obtiene la asistencia de hoy de un niño.</summary>
    Task<AsistenciaDiaria?> ObtenerAsistenciaHoyAsync(int ninoId);

    /// <summary>Verifica si la hora actual está dentro del rango permitido de check-in.</summary>
    Task<bool> EsHoraCheckInValidaAsync();
}

public class HorarioService(
    ApplicationDbContext db,
    IConfiguracionService config,
    INotificacionDispatcher notificaciones) : IHorarioService
{
    /// <summary>
    /// Registra el check-in del niño a la hora actual del servidor.
    /// Valida que la hora esté dentro del rango configurado.
    /// </summary>
    public async Task<AsistenciaDiaria> CheckInAsync(int ninoId, int padreId)
    {
        // Leer horas límite desde la configuración en BD
        var horaMin = await config.GetHoraAsync("CheckIn.HoraMinima", new TimeOnly(6, 30));
        var horaMax = await config.GetHoraAsync("CheckIn.HoraMaxima", new TimeOnly(9, 0));
        var horaActual = TimeOnly.FromDateTime(DateTime.Now);

        if (horaActual < horaMin || horaActual > horaMax)
            throw new InvalidOperationException(
                $"Check-in solo permitido entre {horaMin:HH:mm} y {horaMax:HH:mm}.");

        // Verificar que el padre es dueño del niño
        var nino = await db.Ninos
            .FirstOrDefaultAsync(n => n.Id == ninoId && n.PadreId == padreId && n.Activo)
            ?? throw new InvalidOperationException("Niño no encontrado.");

        var hoy = DateOnly.FromDateTime(DateTime.Today);

        // Verificar que no haya check-in duplicado hoy
        var existente = await db.Asistencias
            .FirstOrDefaultAsync(a => a.NinoId == ninoId && a.Fecha == hoy);

        if (existente?.HoraEntrada != null)
            throw new InvalidOperationException("El niño ya tiene check-in registrado hoy.");

        // Obtener la tanda inscrita para el mes actual
        var inscripcion = await db.Inscripciones
            .FirstOrDefaultAsync(i => i.NinoId == ninoId
                                   && i.Mes == hoy.Month
                                   && i.Anio == hoy.Year
                                   && i.Activo);

        // Determinar si es tardanza (llegó después de la hora de entrada de la tanda)
        var esTardanza = inscripcion != null && horaActual > inscripcion.Tanda.HoraEntrada.AddMinutes(15);

        if (existente == null)
        {
            // Crear el registro de asistencia del día
            existente = new AsistenciaDiaria
            {
                NinoId = ninoId,
                Fecha = hoy,
                TandaId = inscripcion?.TandaId,
                CheckInPorPadre = true
            };
            db.Asistencias.Add(existente);
        }

        existente.HoraEntrada = horaActual;
        existente.Estado = esTardanza ? EstadoAsistencia.TardanzaEntrada : EstadoAsistencia.Presente;

        await db.SaveChangesAsync();
        return existente;
    }

    /// <summary>
    /// Registra el check-out del niño. Si excede la tanda más el margen de gracia,
    /// crea un registro de HoraExtra con el costo calculado.
    /// </summary>
    public async Task<(AsistenciaDiaria asistencia, HoraExtra? horaExtra)> CheckOutAsync(int ninoId, int padreId)
    {
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var horaActual = TimeOnly.FromDateTime(DateTime.Now);

        // Cargar la asistencia de hoy con la tanda
        var asistencia = await db.Asistencias
            .Include(a => a.Tanda)
            .Include(a => a.Nino)
            .FirstOrDefaultAsync(a => a.NinoId == ninoId && a.Fecha == hoy)
            ?? throw new InvalidOperationException("No hay check-in registrado hoy.");

        if (asistencia.HoraEntrada == null)
            throw new InvalidOperationException("No hay check-in registrado hoy.");

        // Verificar que el padre es el dueño
        if (asistencia.Nino.PadreId != padreId)
            throw new UnauthorizedAccessException("No autorizado.");

        asistencia.HoraSalida = horaActual;
        asistencia.CheckOutPorPadre = true;

        HoraExtra? horaExtra = null;

        // Calcular horas extra si el niño tiene tanda asignada
        if (asistencia.Tanda != null)
        {
            var minutosGracia = await config.GetAsync<int>("HoraExtra.MinutosGracia", 15);
            var costoPor30Min = await config.GetAsync<decimal>("HoraExtra.CostoPor30Min", 3.00m);

            var minutosExtra = CalculadoraHoras.CalcularMinutosExtra(
                horaActual, asistencia.Tanda.HoraSalida, minutosGracia);

            if (minutosExtra > 0)
            {
                var costo = CalculadoraHoras.CalcularCostoExtra(minutosExtra, costoPor30Min);
                horaExtra = new HoraExtra
                {
                    AsistenciaId = asistencia.Id,
                    MinutosExtra = minutosExtra,
                    CostoCalculado = costo,
                    Aplicado = false   // Se aplicará al generar la factura mensual
                };
                db.HorasExtra.Add(horaExtra);
            }
        }

        await db.SaveChangesAsync();
        return (asistencia, horaExtra);
    }

    /// <summary>
    /// La educadora marca la asistencia manualmente para la fecha indicada (por defecto hoy).
    /// Si ya existe un registro para esa fecha, lo actualiza en lugar de crear uno nuevo.
    /// Limpia ObservacionAusencia cuando el estado ya no es Ausente.
    /// </summary>
    public async Task<AsistenciaDiaria> MarcarAsistenciaAsync(
        int ninoId, int educadoraId, EstadoAsistencia estado, string? observacion, DateOnly? fecha = null)
    {
        var dia = fecha ?? DateOnly.FromDateTime(DateTime.Today);

        var asistencia = await db.Asistencias
            .FirstOrDefaultAsync(a => a.NinoId == ninoId && a.Fecha == dia);

        if (asistencia == null)
        {
            // Obtener la tanda del mes para el registro
            var inscripcion = await db.Inscripciones
                .FirstOrDefaultAsync(i => i.NinoId == ninoId
                                       && i.Mes == dia.Month
                                       && i.Anio == dia.Year
                                       && i.Activo);

            asistencia = new AsistenciaDiaria
            {
                NinoId = ninoId,
                Fecha = dia,
                TandaId = inscripcion?.TandaId
            };
            db.Asistencias.Add(asistencia);
        }

        asistencia.Estado = estado;
        asistencia.RegistradaPorEducadoraId = educadoraId > 0 ? educadoraId : null;

        // Actualizar observación: guardar si ausente, limpiar si cambia a otro estado
        asistencia.ObservacionAusencia = estado == EstadoAsistencia.Ausente ? observacion : null;

        await db.SaveChangesAsync();
        return asistencia;
    }

    /// <summary>Retorna el registro de asistencia de hoy para el niño, o null si no existe.</summary>
    public async Task<AsistenciaDiaria?> ObtenerAsistenciaHoyAsync(int ninoId)
    {
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        return await db.Asistencias
            .Include(a => a.Tanda)
            .Include(a => a.HoraExtra)
            .FirstOrDefaultAsync(a => a.NinoId == ninoId && a.Fecha == hoy);
    }

    /// <summary>Verifica si la hora actual del servidor está dentro del rango de check-in configurado.</summary>
    public async Task<bool> EsHoraCheckInValidaAsync()
    {
        var horaMin = await config.GetHoraAsync("CheckIn.HoraMinima", new TimeOnly(6, 30));
        var horaMax = await config.GetHoraAsync("CheckIn.HoraMaxima", new TimeOnly(9, 0));
        var horaActual = TimeOnly.FromDateTime(DateTime.Now);
        return horaActual >= horaMin && horaActual <= horaMax;
    }
}
