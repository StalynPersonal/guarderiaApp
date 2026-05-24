using GuarderiaWeb.Data;
using GuarderiaWeb.Models.Entities;
using GuarderiaWeb.Models.Enums;
using GuarderiaWeb.Services.Notificaciones;
using Microsoft.EntityFrameworkCore;

namespace GuarderiaWeb.Services;

public interface INotaCreditoService
{
    /// <summary>Emite una nota de crédito sobre una factura pagada.</summary>
    Task<NotaCredito> EmitirAsync(int facturaId, decimal monto, string motivo, int adminId);

    /// <summary>Retorna todas las notas de crédito de una factura.</summary>
    Task<List<NotaCredito>> ObtenerPorFacturaAsync(int facturaId);

    /// <summary>Suma total ya acreditado sobre una factura (para validar límite).</summary>
    Task<decimal> ObtenerTotalAcreditadoAsync(int facturaId);
}

/// <summary>
/// Gestiona la emisión de notas de crédito sobre facturas pagadas.
/// Valida que el monto no supere el saldo disponible de la factura original,
/// genera el NCF tipo NC de forma atómica y notifica al padre.
/// </summary>
public class NotaCreditoService(
    ApplicationDbContext db,
    IComprobanteFiscalService comprobanteService,
    ICurrentUserService currentUser,
    INotificacionDispatcher notificaciones,
    IAuditoriaService auditoria) : INotaCreditoService
{
    /// <summary>
    /// Emite una nota de crédito sobre la factura indicada.
    /// Reglas de negocio:
    ///   — Solo facturas con EstadoPago = Pagada.
    ///   — Monto mínimo: $0.01.
    ///   — Monto máximo: Total de la factura menos las NCs ya emitidas.
    /// </summary>
    public async Task<NotaCredito> EmitirAsync(int facturaId, decimal monto, string motivo, int adminId)
    {
        // ── 1. Cargar factura ────────────────────────────────────────────────
        var factura = await db.Facturas
            .Include(f => f.Padre).ThenInclude(p => p.Usuario)
            .FirstOrDefaultAsync(f => f.Id == facturaId)
            ?? throw new InvalidOperationException("Factura no encontrada.");

        if (factura.EstadoPago != EstadoPago.Pagada)
            throw new InvalidOperationException("Solo se pueden emitir notas de crédito sobre facturas pagadas.");

        // ── 2. Validar monto disponible ──────────────────────────────────────
        var yaAcreditado = await ObtenerTotalAcreditadoAsync(facturaId);
        var disponible   = factura.Total - yaAcreditado;

        if (monto <= 0)
            throw new InvalidOperationException("El monto de la nota de crédito debe ser mayor a cero.");

        if (monto > disponible)
            throw new InvalidOperationException(
                $"El monto ${monto:N2} supera el saldo disponible de la factura (${disponible:N2}).");

        // ── 3. Obtener tipo Nota de Crédito — código E34 según DGII RD ──────
        var tipoNc = await db.TiposComprobante
            .FirstOrDefaultAsync(t => t.Codigo == "E34" && t.Activo)
            ?? throw new InvalidOperationException("No hay un tipo de comprobante 'E34' (Nota de Crédito) activo configurado.");

        // ── 4. Generar NCF atómico ───────────────────────────────────────────
        var ncf = await comprobanteService.GenerarNumeroAsync(tipoNc.Id);

        // ── 5. Crear y guardar la nota de crédito ────────────────────────────
        var notaCredito = new NotaCredito
        {
            FacturaId             = facturaId,
            NumeroComprobante     = ncf,
            NCFOriginal           = factura.NumeroComprobante,
            NumeroFacturaOriginal = factura.NumeroFactura,
            Motivo                = motivo.Trim(),
            Monto                 = monto,
            FechaEmision          = DateTime.UtcNow,
            GeneradaPorAdminId    = adminId
        };

        db.NotasCredito.Add(notaCredito);
        await db.SaveChangesAsync(); // → genera notaCredito.Id

        // Asignar número interno único N-{Año}-{Seq:D4}
        var anioNc = notaCredito.FechaEmision.Year;
        var totalNc = await db.NotasCredito.CountAsync(nc => nc.FechaEmision.Year == anioNc);
        notaCredito.NumeroNotaCredito = $"N-{anioNc}-{totalNc:D4}";
        await db.SaveChangesAsync();

        // ── 6. Registrar auditoría: nota de crédito emitida ──────────────────
        try
        {
            await auditoria.RegistrarAsync(
                "Emitir", "NotaCredito", notaCredito.Id,
                $"{notaCredito.NumeroNotaCredito} ({ncf}) — ${monto:N2}. Factura afectada: {factura.NumeroFactura}. Motivo: {motivo}",
                adminId);
        }
        catch { /* Auditoría no bloquea la operación */ }

        // ── 8. Notificar al padre (no fatal) ─────────────────────────────────
        try
        {
            await notificaciones.EnviarAsync(
                12, // 12 = NotaCreditoEmitida
                factura.Padre.UsuarioId,
                new Dictionary<string, string>
                {
                    ["NumeroComprobante"] = ncf,
                    ["NCFOriginal"]       = factura.NumeroComprobante,
                    ["Monto"]             = monto.ToString("N2"),
                    ["Motivo"]            = motivo
                });
        }
        catch
        {
            // Notificación no crítica — la NC ya fue guardada
        }

        return notaCredito;
    }

    /// <summary>
    /// Retorna las notas de crédito de una factura, incluyendo el admin que las generó,
    /// ordenadas de más reciente a más antigua.
    /// </summary>
    public async Task<List<NotaCredito>> ObtenerPorFacturaAsync(int facturaId) =>
        await db.NotasCredito
            .Include(nc => nc.GeneradaPorAdmin)
            .Where(nc => nc.FacturaId == facturaId)
            .OrderByDescending(nc => nc.FechaEmision)
            .ToListAsync();

    /// <summary>Suma el monto de todas las NCs ya emitidas sobre una factura.</summary>
    public async Task<decimal> ObtenerTotalAcreditadoAsync(int facturaId) =>
        await db.NotasCredito
            .Where(nc => nc.FacturaId == facturaId)
            .SumAsync(nc => (decimal?)nc.Monto) ?? 0m;
}
