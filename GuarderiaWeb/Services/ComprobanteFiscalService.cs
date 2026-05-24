using GuarderiaWeb.Data;
using GuarderiaWeb.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace GuarderiaWeb.Services;

/// <summary>
/// Gestiona la numeración y el catálogo de tipos de comprobante fiscal (NCF) para la DGII.
/// </summary>
public interface IComprobanteFiscalService
{
    /// <summary>Genera el siguiente número de comprobante secuencial para el tipo indicado.</summary>
    Task<string> GenerarNumeroAsync(int tipoId);

    /// <summary>Obtiene todos los tipos de comprobante activos.</summary>
    Task<List<TipoComprobanteFiscal>> ObtenerTodosAsync();

    /// <summary>Crea o actualiza un tipo de comprobante fiscal.</summary>
    Task GuardarAsync(TipoComprobanteFiscal tipo);

    /// <summary>Desactiva un tipo de comprobante (no se puede eliminar si tiene facturas).</summary>
    Task<bool> DesactivarAsync(int id);
}

public class ComprobanteFiscalService(ApplicationDbContext db) : IComprobanteFiscalService
{
    /// <summary>
    /// Incrementa el secuencial del tipo de comprobante de forma atómica usando una transacción.
    /// Formato resultante: {Codigo}-{Año}-{Secuencial 6 dígitos}, ej. F01-2025-000123
    /// </summary>
    public async Task<string> GenerarNumeroAsync(int tipoId)
    {
        // CreateExecutionStrategy() es requerido cuando la retry strategy está activa (Azure SQL)
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            try
            {
                var tipo = await db.TiposComprobante
                    .Where(t => t.Id == tipoId && t.Activo)
                    .FirstOrDefaultAsync()
                    ?? throw new InvalidOperationException($"Tipo de comprobante ID {tipoId} no existe o está inactivo.");

                tipo.SecuencialActual++;
                await db.SaveChangesAsync();
                await tx.CommitAsync();

                // Formato: Codigo + secuencial rellenado con ceros hasta Longitud (ej. E3100000002)
                return tipo.Codigo + tipo.SecuencialActual
                    .ToString()
                    .PadLeft(tipo.Longitud - tipo.Codigo.Length, '0');
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        });
    }

    /// <summary>Devuelve la lista de todos los tipos de comprobante.</summary>
    public async Task<List<TipoComprobanteFiscal>> ObtenerTodosAsync() =>
        await db.TiposComprobante.OrderBy(t => t.Codigo).ToListAsync();

    /// <summary>Inserta o actualiza un tipo de comprobante en la base de datos.</summary>
    public async Task GuardarAsync(TipoComprobanteFiscal tipo)
    {
        if (tipo.Id == 0)
            db.TiposComprobante.Add(tipo);
        else
            db.TiposComprobante.Update(tipo);

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Marca el tipo de comprobante como inactivo.
    /// Retorna false si ya tiene facturas emitidas (no se puede desactivar).
    /// </summary>
    public async Task<bool> DesactivarAsync(int id)
    {
        // No permitir desactivar si ya tiene facturas emitidas
        var tieneFacturas = await db.Facturas.AnyAsync(f => f.TipoComprobanteFiscalId == id);
        if (tieneFacturas) return false;

        var tipo = await db.TiposComprobante.FindAsync(id);
        if (tipo == null) return false;

        tipo.Activo = false;
        await db.SaveChangesAsync();
        return true;
    }
}
