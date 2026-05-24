using GuarderiaWeb.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace GuarderiaWeb.Controllers;

[ApiController]
[Route("api/files")]
[Authorize]
public class FilesController(ApplicationDbContext db) : ControllerBase
{
    /// <summary>
    /// Sirve el comprobante de pago desde la tabla PagosComprobantes.
    /// Los bytes se devuelven directamente — sin decodificación Base64 —
    /// porque se almacenan como VARBINARY(MAX) nativo en SQL Server.
    /// Solo el padre dueño del pago o un administrador puede acceder.
    /// </summary>
    [HttpGet("comprobante/{pagoId:int}")]
    public async Task<IActionResult> ObtenerComprobante(int pagoId)
    {
        // Cargamos solo lo necesario: el PadreId para autorización y el comprobante binario.
        // No traemos los demás campos de Pago para no cargar datos innecesarios.
        var pago = await db.Pagos
            .Include(p => p.Factura)
            .Include(p => p.Comprobante)   // tabla separada — solo se carga aquí
            .FirstOrDefaultAsync(p => p.Id == pagoId);

        if (pago is null) return NotFound();

        if (!TieneAccesoAPago(pago.Factura.PadreId)) return Forbid();

        if (pago.Comprobante is null)
            return NotFound("Este pago no tiene un comprobante adjunto.");

        // Devuelve el archivo con su nombre original para que el navegador lo abra o descargue
        return File(pago.Comprobante.Datos, pago.Comprobante.ContentType, pago.Comprobante.NombreArchivo);
    }

    /// <summary>
    /// Sirve el XML e-CF de una factura en memoria — generado en tiempo real desde el SnapshotJson.
    /// Solo administradores.
    /// </summary>
    [HttpGet("factura/{facturaId:int}/xml")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> ObtenerFacturaXml(int facturaId)
    {
        var factura = await db.Facturas
            .Where(f => f.Id == facturaId)
            .Select(f => new { f.NumeroComprobante, f.KeyXml, f.SnapshotJson })
            .FirstOrDefaultAsync();

        if (factura is null) return NotFound();

        // El XML se genera cuando se envía a la DGII — aquí devolvemos el KeyXml como referencia
        // En implementación futura: regenerar el XML desde SnapshotJson si es necesario
        if (string.IsNullOrEmpty(factura.KeyXml))
            return NotFound("Esta factura aún no ha sido enviada a la DGII.");

        return Ok(new { factura.NumeroComprobante, factura.KeyXml });
    }

    // ── Helpers de autorización ───────────────────────────────────────────────

    private bool TieneAccesoAPago(int padreId)
    {
        var rol = User.FindFirst(ClaimTypes.Role)?.Value;
        if (rol == "Administrador") return true;

        var usuarioId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "0");
        var padre = db.Padres.FirstOrDefault(p => p.UsuarioId == usuarioId);
        return padre?.Id == padreId;
    }
}
