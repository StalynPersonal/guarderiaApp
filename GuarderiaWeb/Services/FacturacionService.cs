using System.Text.Json;
using GuarderiaWeb.Data;
using GuarderiaWeb.Models;
using GuarderiaWeb.Models.Entities;
using GuarderiaWeb.Models.Enums;
using GuarderiaWeb.Services.Notificaciones;
using Microsoft.EntityFrameworkCore;

namespace GuarderiaWeb.Services;

/// <summary>
/// Servicio principal de facturación. Genera facturas mensuales por niño,
/// valida las reglas de negocio y serializa un snapshot JSON completo.
/// </summary>
public interface IFacturacionService
{
    /// <summary>Genera la factura mensual para un niño específico.</summary>
    Task<Factura> GenerarFacturaMensualAsync(int ninoId, int mes, int anio, int adminId = 0);

    /// <summary>Genera facturas para todos los niños activos del mes indicado.</summary>
    Task<List<(int NinoId, bool Exito, string? Error)>> GenerarFacturacionMasivaAsync(int mes, int anio);

    /// <summary>Anula una factura si aún no ha sido pagada.</summary>
    Task<bool> AnularFacturaAsync(int facturaId, string motivo, int adminId = 0);

    /// <summary>Obtiene todas las facturas de un padre.</summary>
    Task<List<Factura>> ObtenerFacturasPadreAsync(int padreId);

    /// <summary>Obtiene facturas vencidas (sin pago pasados los días de vencimiento configurados).</summary>
    Task<List<Factura>> ObtenerFacturasVencidasAsync();

    /// <summary>Obtiene facturas próximas a vencer dentro de X días.</summary>
    Task<List<Factura>> ObtenerFacturasProximasAVencerAsync(int diasAnticipacion);
}

public class FacturacionService(
    ApplicationDbContext db,
    IComprobanteFiscalService comprobanteService,
    IConfiguracionService config,
    INotificacionDispatcher notificaciones,
    IAuditoriaService auditoria) : IFacturacionService
{
    private static readonly JsonSerializerOptions _jsonOpts = new() { WriteIndented = false };

    /// <summary>
    /// Genera la factura mensual de un niño.
    /// Valida: tanda asignada, días hábiles mínimos y datos fiscales del padre.
    /// Calcula: tanda base + horas extra del mes + ITBIS configurable.
    /// Persiste un snapshot JSON completo de la factura en la BD.
    /// </summary>
    public async Task<Factura> GenerarFacturaMensualAsync(int ninoId, int mes, int anio, int adminId = 0)
    {
        // ── 1. Niño — proyección plana para evitar CTEs de EF Core 9 ──────────
        var ninoRow = await db.Ninos
            .Where(n => n.Id == ninoId && n.Activo)
            .Select(n => new { n.Id, n.Nombre, n.Apellido, n.PadreId })
            .FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("Niño no encontrado o inactivo.");

        // ── 2. Padre + Usuario — query separada ───────────────────────────────
        var padreRow = await (
            from p in db.Padres
            join u in db.Usuarios on p.UsuarioId equals u.Id
            where p.Id == ninoRow.PadreId
            select new { p.Id, p.UsuarioId, u.Nombre, u.Apellido, u.Email, p.Telefono }
        ).FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("El padre del niño no fue encontrado.");

        // ── 3. Datos fiscales — query separada ────────────────────────────────
        var datosFiscales = await db.DatosFiscales
            .Where(d => d.PadreId == ninoRow.PadreId)
            .Select(d => new
            {
                d.RncCedula, d.RazonSocial, d.Direccion,
                d.CorreoFacturacion, d.TipoComprobantePorDefectoId
            })
            .FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("El padre no tiene datos fiscales registrados.");

        // ── 4. Inscripción + Tanda — JOIN sin Include ─────────────────────────
        var inscripcionRow = await (
            from i in db.Inscripciones
            join t in db.Tandas on i.TandaId equals t.Id
            where i.NinoId == ninoId && i.Mes == mes && i.Anio == anio && i.Activo
            select new
            {
                i.TandaId,
                TandaNombre      = t.Nombre,
                TandaDescripcion = t.Descripcion,
                t.CostoMensual
            }
        ).FirstOrDefaultAsync()
            ?? throw new InvalidOperationException($"El niño no tiene tanda asignada para {mes}/{anio}.");

        // ── 5. Validar días hábiles (0 = sin restricción) ────────────────────
        var minDias = await config.GetAsync<int>("Factura.MinDiasHabiles", 0);
        if (minDias > 0)
        {
            var diasHabiles = await ContarDiasHabilesConAsistenciaAsync(ninoId, mes, anio);
            if (diasHabiles < minDias)
                throw new InvalidOperationException(
                    $"El niño solo tuvo {diasHabiles} días hábiles en {mes}/{anio}. Mínimo requerido: {minDias}.");
        }

        // ── 6. Verificar factura existente ────────────────────────────────────
        var facturaExistente = await db.Facturas
            .AnyAsync(f => f.NinoId == ninoId && f.Mes == mes && f.Anio == anio
                           && f.EstadoPago != EstadoPago.Anulada);

        if (facturaExistente)
            throw new InvalidOperationException($"Ya existe una factura activa para {mes}/{anio}.");

        // ── 7. Horas extra — JOIN para evitar CTE de EF Core 9 ───────────────
        var horasExtraRows = await (
            from h in db.HorasExtra
            join a in db.Asistencias on h.AsistenciaId equals a.Id
            where a.NinoId == ninoId
               && a.Fecha.Month == mes
               && a.Fecha.Year == anio
               && !h.Aplicado
            select new { h.Id, h.CostoCalculado, h.MinutosExtra }
        ).ToListAsync();

        // Obtener configuración
        var porcentajeItbis = await config.GetAsync<decimal>("Itbis.Porcentaje", 18m);
        var diasVencimiento = await config.GetAsync<int>("Factura.DiasVencimiento", 15);

        // Determinar tipo de comprobante
        var tipoComprobanteId = datosFiscales.TipoComprobantePorDefectoId
            ?? (await db.TiposComprobante.Where(t => t.Activo).OrderBy(t => t.Id).FirstOrDefaultAsync())?.Id
            ?? throw new InvalidOperationException("No hay tipos de comprobante fiscal configurados.");

        var tipoComprobante = await db.TiposComprobante.FindAsync(tipoComprobanteId)!;

        // Generar número de comprobante secuencial
        var numeroComprobante = await comprobanteService.GenerarNumeroAsync(tipoComprobanteId);

        // Construir los detalles de la factura
        var detalles = new List<DetalleFactura>
        {
            new()
            {
                Descripcion    = $"Tanda {inscripcionRow.TandaNombre} — {inscripcionRow.TandaDescripcion} ({mes}/{anio})",
                Cantidad       = 1,
                PrecioUnitario = inscripcionRow.CostoMensual,
                Subtotal       = inscripcionRow.CostoMensual,
                EsTanda        = true
            }
        };

        var totalHorasExtra = horasExtraRows.Sum(h => h.CostoCalculado);
        if (totalHorasExtra > 0)
        {
            detalles.Add(new DetalleFactura
            {
                Descripcion    = $"Horas extra — {horasExtraRows.Sum(h => h.MinutosExtra)} minutos ({mes}/{anio})",
                Cantidad       = 1,
                PrecioUnitario = totalHorasExtra,
                Subtotal       = totalHorasExtra,
                EsTanda        = false
            });
        }

        var subtotal = detalles.Sum(d => d.Subtotal);
        var itbis    = Math.Round(subtotal * porcentajeItbis / 100, 2);
        var total    = subtotal + itbis;

        var fechaEmision     = DateTime.UtcNow;
        var fechaVencimiento = fechaEmision.AddDays(diasVencimiento);

        // Crear la factura
        var factura = new Factura
        {
            NumeroComprobante       = numeroComprobante,
            TipoComprobanteFiscalId = tipoComprobanteId,
            PadreId                 = ninoRow.PadreId,
            NinoId                  = ninoId,
            Mes                     = mes,
            Anio                    = anio,
            FechaEmision            = fechaEmision,
            FechaVencimiento        = fechaVencimiento,
            Subtotal                = subtotal,
            Itbis                   = itbis,
            Total                   = total,
            EstadoPago              = EstadoPago.Pendiente,
            Detalles                = detalles
        };

        db.Facturas.Add(factura);

        // Marcar horas extra como aplicadas
        foreach (var h in horasExtraRows)
        {
            var horaExtra = await db.HorasExtra.FindAsync(h.Id);
            if (horaExtra != null) horaExtra.Aplicado = true;
        }

        await db.SaveChangesAsync(); // → genera factura.Id

        // Asignar número interno único F-{Año}-{Seq:D4}
        factura.NumeroFactura = await GenerarNumeroFacturaAsync(db, anio, factura.Id);

        // Construir y guardar el snapshot JSON
        factura.SnapshotJson = await ConstruirSnapshotAsync(
            factura,
            ninoNombre:     ninoRow.Nombre + " " + ninoRow.Apellido,
            padreNombre:    padreRow.Nombre + " " + padreRow.Apellido,
            rncCedula:      datosFiscales.RncCedula,
            razonSocial:    datosFiscales.RazonSocial ?? string.Empty,
            dirPadre:       datosFiscales.Direccion ?? string.Empty,
            correoPadre:    datosFiscales.CorreoFacturacion ?? string.Empty,
            tipoComprobante: tipoComprobante!.Descripcion,
            detalles,
            subtotal, itbis, total, porcentajeItbis,
            fechaEmision, fechaVencimiento);

        await db.SaveChangesAsync();

        // Registrar auditoría: creación de factura
        try
        {
            await auditoria.RegistrarAsync(
                "Crear", "Factura", factura.Id,
                $"Factura {factura.NumeroFactura} ({factura.NumeroComprobante}) — {NombreMes(mes)} {anio} — Total: ${factura.Total:N2}",
                adminId == 0 ? null : adminId);
        }
        catch { /* Auditoría no bloquea la operación */ }

        // Notificar al padre — no-fatal
        try
        {
            await notificaciones.EnviarAsync(4, padreRow.UsuarioId, // 4 = FacturaGenerada
                new Dictionary<string, string>
                {
                    ["NumeroComprobante"] = factura.NumeroComprobante,
                    ["Total"]             = factura.Total.ToString("N2"),
                    ["Mes"]               = mes.ToString(),
                    ["Anio"]              = anio.ToString(),
                    ["NombreNino"]        = ninoRow.Nombre + " " + ninoRow.Apellido
                });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[FacturacionService] Advertencia: no se pudo enviar notificación para factura {factura.NumeroComprobante}: {ex.Message}");
        }

        return factura;
    }

    /// <summary>
    /// Genera facturas en lote para todos los niños activos del mes.
    /// Retorna una lista de resultados indicando éxito o error por niño.
    /// </summary>
    public async Task<List<(int NinoId, bool Exito, string? Error)>> GenerarFacturacionMasivaAsync(int mes, int anio)
    {
        var resultados = new List<(int, bool, string?)>();

        var ninos = await db.Ninos
            .Where(n => n.Activo && n.Inscripciones.Any(i => i.Mes == mes && i.Anio == anio && i.Activo))
            .Select(n => n.Id)
            .ToListAsync();

        foreach (var ninoId in ninos)
        {
            try
            {
                await GenerarFacturaMensualAsync(ninoId, mes, anio);
                resultados.Add((ninoId, true, null));
            }
            catch (Exception ex)
            {
                resultados.Add((ninoId, false, ex.Message));
            }
        }

        return resultados;
    }

    /// <summary>
    /// Anula una factura. No permite anular facturas ya pagadas.
    /// </summary>
    public async Task<bool> AnularFacturaAsync(int facturaId, string motivo, int adminId = 0)
    {
        var factura = await db.Facturas.FindAsync(facturaId);
        if (factura == null) return false;

        if (factura.EstadoPago == EstadoPago.Pagada)
            throw new InvalidOperationException("No se puede anular una factura que ya fue pagada.");

        factura.EstadoPago      = EstadoPago.Anulada;
        factura.MotivoAnulacion = motivo;

        await db.SaveChangesAsync();

        // Registrar auditoría: anulación de factura
        try
        {
            await auditoria.RegistrarAsync(
                "Anular", "Factura", facturaId,
                $"Factura {factura.NumeroFactura} ({factura.NumeroComprobante}) anulada. Motivo: {motivo}",
                adminId == 0 ? null : adminId);
        }
        catch { /* Auditoría no bloquea la operación */ }

        return true;
    }

    /// <summary>Obtiene todas las facturas de un padre, ordenadas de más reciente a más antigua.</summary>
    public async Task<List<Factura>> ObtenerFacturasPadreAsync(int padreId) =>
        await db.Facturas
            .Include(f => f.Nino)
            .Include(f => f.TipoComprobanteFiscal)
            .Include(f => f.Detalles)
            .Where(f => f.PadreId == padreId)
            .OrderByDescending(f => f.FechaEmision)
            .ToListAsync();

    /// <summary>Obtiene facturas con estado Pendiente cuya fecha de vencimiento ya pasó.</summary>
    public async Task<List<Factura>> ObtenerFacturasVencidasAsync() =>
        await db.Facturas
            .Include(f => f.Padre).ThenInclude(p => p.Usuario)
            .Include(f => f.Nino)
            .Where(f => f.EstadoPago == EstadoPago.Pendiente
                     && f.FechaVencimiento < DateTime.UtcNow)
            .OrderBy(f => f.FechaVencimiento)
            .ToListAsync();

    /// <summary>Obtiene facturas pendientes que vencerán dentro de los próximos X días.</summary>
    public async Task<List<Factura>> ObtenerFacturasProximasAVencerAsync(int diasAnticipacion)
    {
        var limite = DateTime.UtcNow.AddDays(diasAnticipacion);
        return await db.Facturas
            .Include(f => f.Padre).ThenInclude(p => p.Usuario)
            .Include(f => f.Nino)
            .Where(f => f.EstadoPago == EstadoPago.Pendiente
                     && f.FechaVencimiento <= limite
                     && f.FechaVencimiento > DateTime.UtcNow)
            .OrderBy(f => f.FechaVencimiento)
            .ToListAsync();
    }

    // ─── Métodos privados ─────────────────────────────────────────────────────

    /// <summary>Cuenta los días hábiles en que el niño tuvo asistencia marcada como Presente.</summary>
    private async Task<int> ContarDiasHabilesConAsistenciaAsync(int ninoId, int mes, int anio)
    {
        var asistencias = await db.Asistencias
            .Where(a => a.NinoId == ninoId
                    && a.Fecha.Month == mes
                    && a.Fecha.Year == anio
                    && a.Estado == EstadoAsistencia.Presente)
            .ToListAsync();

        return asistencias.Count(a =>
            a.Fecha.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday);
    }

    /// <summary>
    /// Construye el snapshot JSON con todos los datos necesarios para mostrar
    /// la factura sin consultas adicionales ni archivos externos.
    /// Recibe valores planos para evitar dependencias en navegaciones de EF.
    /// </summary>
    private async Task<string> ConstruirSnapshotAsync(
        Factura factura,
        string ninoNombre,
        string padreNombre,
        string rncCedula,
        string razonSocial,
        string dirPadre,
        string correoPadre,
        string tipoComprobante,
        List<DetalleFactura> detalles,
        decimal subtotal, decimal itbis, decimal total, decimal porcentajeItbis,
        DateTime fechaEmision, DateTime fechaVencimiento)
    {
        // Leer datos de la guardería vía IConfiguracionService (caché en memoria,
        // evita el CTE que EF Core 9 genera con Contains sobre listas locales)
        var guarNombre   = await config.GetAsync("Guarderia.Nombre");
        var guarRnc      = await config.GetAsync("Guarderia.RNC");
        var guarDir      = await config.GetAsync("Guarderia.Direccion");
        var guarTel      = await config.GetAsync("Guarderia.Telefono");
        var bancoBanco   = await config.GetAsync("Factura.DatoBancario.Banco");
        var bancoCuenta  = await config.GetAsync("Factura.DatoBancario.Cuenta");
        var bancoTitular = await config.GetAsync("Factura.DatoBancario.Titular");

        var snapshot = new FacturaSnapshot
        {
            NumeroComprobante = factura.NumeroComprobante,
            TipoComprobante   = tipoComprobante,
            NombreNino        = ninoNombre,
            Mes               = factura.Mes,
            Anio              = factura.Anio,
            FechaEmision      = fechaEmision,
            FechaVencimiento  = fechaVencimiento,
            Subtotal          = subtotal,
            Itbis             = itbis,
            PorcentajeItbis   = porcentajeItbis,
            Total             = total,

            Guarderia = new FacturaSnapshot.InfoGuarderia
            {
                Nombre    = guarNombre,
                RNC       = guarRnc,
                Direccion = guarDir,
                Telefono  = guarTel
            },

            Padre = new FacturaSnapshot.InfoPadre
            {
                NombreCompleto    = padreNombre,
                RncCedula         = rncCedula,
                RazonSocial       = razonSocial,
                Direccion         = dirPadre,
                CorreoFacturacion = correoPadre
            },

            Banco = new FacturaSnapshot.InfoBanco
            {
                NombreBanco  = bancoBanco,
                NumeroCuenta = bancoCuenta,
                Titular      = bancoTitular
            },

            Detalles = detalles.Select(d => new FacturaSnapshot.LineaDetalle
            {
                Descripcion    = d.Descripcion,
                Cantidad       = d.Cantidad,
                PrecioUnitario = d.PrecioUnitario,
                Subtotal       = d.Subtotal,
                EsTanda        = d.EsTanda
            }).ToList()
        };

        return JsonSerializer.Serialize(snapshot, _jsonOpts);
    }

    /// <summary>Convierte un número de mes (1-12) al nombre en español.</summary>
    private static string NombreMes(int mes) => mes switch
    {
        1 => "Enero", 2 => "Febrero", 3 => "Marzo", 4 => "Abril",
        5 => "Mayo", 6 => "Junio", 7 => "Julio", 8 => "Agosto",
        9 => "Septiembre", 10 => "Octubre", 11 => "Noviembre", 12 => "Diciembre",
        _ => mes.ToString()
    };

    /// <summary>
    /// Genera el número interno de factura en formato F-{año}-{seq:D4}.
    /// El secuencial es el conteo de facturas del año + 1; si hay empate en
    /// concurrencia el índice único en BD lo detectará. Para el volumen de
    /// una guardería (≤50 facturas/mes) la probabilidad es despreciable.
    /// </summary>
    private static async Task<string> GenerarNumeroFacturaAsync(
        ApplicationDbContext db, int anio, int facturaId)
    {
        // Contar facturas del año (incluye la recién insertada)
        var total = await db.Facturas
            .CountAsync(f => f.Anio == anio);
        return $"F-{anio}-{total:D4}";
    }
}
