using GuarderiaWeb.Data;
using GuarderiaWeb.Models.Entities;
using GuarderiaWeb.Models.Enums;
using GuarderiaWeb.Services.Notificaciones;
using Microsoft.EntityFrameworkCore;

namespace GuarderiaWeb.Services;

/// <summary>
/// Gestiona el ciclo de vida de los pagos: registro de comprobante por el padre,
/// validación por el admin y rechazo con motivo.
/// </summary>
public interface IPagoService
{
    /// <summary>Registra el pago subido por el padre. El comprobante (archivo) es opcional.</summary>
    Task<Pago> RegistrarComprobanteAsync(int facturaId, int padreId, Stream? archivo,
        string? nombreArchivo, string? contentType, string metodoPago,
        string? referencia, decimal monto, string? notas);

    /// <summary>El admin valida el comprobante y marca la factura como pagada.</summary>
    Task<bool> ValidarPagoAsync(int pagoId, int adminId);

    /// <summary>El admin rechaza el comprobante con un motivo.</summary>
    Task<bool> RechazarPagoAsync(int pagoId, int adminId, string motivo);

    /// <summary>Obtiene los pagos pendientes de validación (para la vista del admin).</summary>
    Task<List<Pago>> ObtenerPendientesValidacionAsync();

    /// <summary>Obtiene el historial de pagos de un padre.</summary>
    Task<List<Pago>> ObtenerHistorialPadreAsync(int padreId);
}

public class PagoService(
    ApplicationDbContext db,
    INotificacionDispatcher notificaciones,
    IAuditoriaService auditoria) : IPagoService
{
    /// <summary>
    /// Recibe el archivo de comprobante, lo serializa en Base64 y lo guarda directamente en la BD.
    /// No depende de Azure Blob Storage ni de ningún almacenamiento externo.
    /// </summary>
    public async Task<Pago> RegistrarComprobanteAsync(
        int facturaId, int padreId,
        Stream? archivo, string? nombreArchivo, string? contentType,
        string metodoPago, string? referencia, decimal monto, string? notas)
    {
        // Validar que la factura existe y pertenece al padre
        var factura = await db.Facturas
            .FirstOrDefaultAsync(f => f.Id == facturaId && f.PadreId == padreId)
            ?? throw new InvalidOperationException("Factura no encontrada.");

        if (factura.EstadoPago == EstadoPago.Pagada)
            throw new InvalidOperationException("Esta factura ya fue pagada.");

        if (factura.EstadoPago == EstadoPago.Anulada)
            throw new InvalidOperationException("No se puede pagar una factura anulada.");

        // Registrar el pago — el comprobante puede ser null si el padre no adjuntó archivo
        var pago = new Pago
        {
            FacturaId              = facturaId,
            // Se guarda el número de factura original para que aparezca en el recibo
            // sin necesidad de hacer un JOIN posterior a la tabla Facturas
            NumeroFacturaOriginal  = factura.NumeroFactura,
            FechaPago              = DateTime.UtcNow,
            Monto                  = monto,
            MetodoPago             = metodoPago,
            ReferenciaBancaria     = referencia,
            Notas                  = notas
        };

        db.Pagos.Add(pago);
        await db.SaveChangesAsync(); // → genera pago.Id

        // Si el padre adjuntó un archivo, guardarlo como bytes en la tabla separada.
        // Se usa VARBINARY(MAX) directamente — sin overhead del 33 % de Base64.
        if (archivo is not null && !string.IsNullOrEmpty(nombreArchivo))
        {
            using var ms = new MemoryStream();
            await archivo.CopyToAsync(ms);

            var comprobante = new PagoComprobante
            {
                PagoId        = pago.Id,
                Datos         = ms.ToArray(),
                ContentType   = contentType ?? "application/octet-stream",
                NombreArchivo = nombreArchivo,
                FechaSubida   = DateTime.UtcNow
            };

            db.PagosComprobantes.Add(comprobante);
            await db.SaveChangesAsync();
        }

        // Asignar número interno único P-{Año}-{Seq:D4}
        var anioPago = pago.FechaPago.Year;
        var totalPagos = await db.Pagos.CountAsync(p => p.FechaPago.Year == anioPago);
        pago.NumeroPago = $"P-{anioPago}-{totalPagos:D4}";
        await db.SaveChangesAsync();

        // Registrar auditoría: comprobante subido por padre
        try
        {
            var numFactura = (await db.Facturas
                .Where(f => f.Id == facturaId)
                .Select(f => f.NumeroFactura)
                .FirstOrDefaultAsync()) ?? $"ID {facturaId}";

            await auditoria.RegistrarAsync(
                "Recibir", "Pago", pago.Id,
                $"{pago.NumeroPago} — ${pago.Monto:N2} — {metodoPago} — Factura {numFactura}",
                padreId);
        }
        catch { /* Auditoría no bloquea la operación */ }

        return pago;
    }

    /// <summary>
    /// El admin confirma el comprobante. Marca el pago como validado y la factura como Pagada.
    /// Envía notificación al padre por todos los canales configurados.
    /// </summary>
    public async Task<bool> ValidarPagoAsync(int pagoId, int adminId)
    {
        var pago = await db.Pagos
            .Include(p => p.Factura).ThenInclude(f => f.Padre).ThenInclude(p => p.Usuario)
            .FirstOrDefaultAsync(p => p.Id == pagoId);

        if (pago == null || pago.Rechazado) return false;

        // Actualizar estado del pago
        pago.ValidadoPorAdminId = adminId;
        pago.FechaValidacion = DateTime.UtcNow;

        // Marcar la factura como pagada
        pago.Factura.EstadoPago = EstadoPago.Pagada;

        await db.SaveChangesAsync();

        // Registrar auditoría: pago aprobado
        try
        {
            await auditoria.RegistrarAsync(
                "Aprobar", "Pago", pagoId,
                $"{pago.NumeroPago} aprobado. Factura {pago.Factura.NumeroFactura} marcada como Pagada. Monto: ${pago.Monto:N2}",
                adminId);
        }
        catch { /* Auditoría no bloquea la operación */ }

        // Notificar al padre por todos los canales activos
        await notificaciones.EnviarAsync(5, pago.Factura.Padre.UsuarioId, new() // 5 = PagoValidado
        {
            ["NombreNino"] = (await db.Ninos.FindAsync(pago.Factura.NinoId))?.NombreCompleto ?? "",
            ["NumeroComprobante"] = pago.Factura.NumeroComprobante,
            ["Monto"] = pago.Monto.ToString("N2"),
            ["Telefono"] = pago.Factura.Padre.Telefono
        });

        return true;
    }

    /// <summary>
    /// El admin rechaza el comprobante indicando el motivo.
    /// El padre recibirá una notificación para que suba uno nuevo.
    /// </summary>
    public async Task<bool> RechazarPagoAsync(int pagoId, int adminId, string motivo)
    {
        var pago = await db.Pagos
            .Include(p => p.Factura).ThenInclude(f => f.Padre).ThenInclude(p => p.Usuario)
            .FirstOrDefaultAsync(p => p.Id == pagoId);

        if (pago == null) return false;

        pago.Rechazado = true;
        pago.MotivoRechazo = motivo;
        pago.ValidadoPorAdminId = adminId;
        pago.FechaValidacion = DateTime.UtcNow;

        await db.SaveChangesAsync();

        // Registrar auditoría: pago rechazado
        try
        {
            await auditoria.RegistrarAsync(
                "Rechazar", "Pago", pagoId,
                $"{pago.NumeroPago} rechazado. Factura {pago.Factura.NumeroFactura}. Motivo: {motivo}",
                adminId);
        }
        catch { /* Auditoría no bloquea la operación */ }

        // Notificar al padre del rechazo
        await notificaciones.EnviarAsync(6, pago.Factura.Padre.UsuarioId, new() // 6 = PagoRechazado
        {
            ["NumeroComprobante"] = pago.Factura.NumeroComprobante,
            ["Motivo"] = motivo,
            ["Telefono"] = pago.Factura.Padre.Telefono
        });

        return true;
    }

    /// <summary>Retorna pagos sin validar ni rechazar, ordenados del más antiguo al más reciente.</summary>
    public async Task<List<Pago>> ObtenerPendientesValidacionAsync() =>
        await db.Pagos
            .Include(p => p.Factura).ThenInclude(f => f.Nino)
            .Include(p => p.Factura).ThenInclude(f => f.Padre).ThenInclude(p => p.Usuario)
            .Where(p => p.ValidadoPorAdminId == null && !p.Rechazado)
            .OrderBy(p => p.FechaPago)
            .ToListAsync();

    /// <summary>Retorna todo el historial de pagos de un padre, incluyendo rechazados.</summary>
    public async Task<List<Pago>> ObtenerHistorialPadreAsync(int padreId) =>
        await db.Pagos
            .Include(p => p.Factura).ThenInclude(f => f.Nino)
            .Where(p => p.Factura.PadreId == padreId)
            .OrderByDescending(p => p.FechaPago)
            .ToListAsync();
}
