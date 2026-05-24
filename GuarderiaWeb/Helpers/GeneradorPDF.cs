using GuarderiaWeb.Models.Entities;
using GuarderiaWeb.Services;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GuarderiaWeb.Helpers;

/// <summary>
/// Interfaz para el generador de PDF de facturas.
/// </summary>
public interface IGeneradorPDF
{
    /// <summary>Genera el PDF de la factura y retorna los bytes.</summary>
    Task<byte[]> GenerarFacturaPdfAsync(Factura factura);
}

/// <summary>
/// Genera el PDF de la factura usando QuestPDF.
/// Incluye: encabezado con logo, datos fiscales, tabla de detalles,
/// subtotal/ITBIS/total, código QR e instrucciones de pago.
/// </summary>
public class GeneradorPDF(IConfiguracionService config) : IGeneradorPDF
{
    public async Task<byte[]> GenerarFacturaPdfAsync(Factura factura)
    {
        // Cargar datos de configuración de la guardería para el encabezado
        var nombreGuarderia = await config.GetAsync("Guarderia.Nombre", "Guardería");
        var rncGuarderia = await config.GetAsync("Guarderia.RNC");
        var direccionGuarderia = await config.GetAsync("Guarderia.Direccion");
        var telefonoGuarderia = await config.GetAsync("Guarderia.Telefono");
        var banco = await config.GetAsync("Factura.DatoBancario.Banco");
        var cuenta = await config.GetAsync("Factura.DatoBancario.Cuenta");
        var titular = await config.GetAsync("Factura.DatoBancario.Titular");

        // Generar el QR con datos fiscales de la factura
        var qrBytes = GeneradorQR.GenerarQrFactura(
            factura.NumeroComprobante,
            factura.FechaEmision,
            factura.Total,
            rncGuarderia);

        // Configurar licencia de QuestPDF (Community license es gratuita)
        QuestPDF.Settings.License = LicenseType.Community;

        // Construir el documento PDF
        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter);
                page.Margin(40);
                page.DefaultTextStyle(t => t.FontSize(10).FontFamily("Arial"));

                // ── Encabezado con datos de la guardería ──────────────────
                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        // Datos del emisor a la izquierda
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text(nombreGuarderia).Bold().FontSize(16);
                            c.Item().Text($"RNC: {rncGuarderia}");
                            c.Item().Text(direccionGuarderia);
                            c.Item().Text($"Tel: {telefonoGuarderia}");
                        });

                        // QR a la derecha
                        row.ConstantItem(80).Image(qrBytes);
                    });

                    // Línea separadora
                    col.Item().BorderBottom(1).PaddingBottom(5);

                    // Datos del NCF destacados
                    col.Item().Background(Colors.Grey.Lighten3).Padding(8).Row(row =>
                    {
                        row.RelativeItem().Text($"COMPROBANTE FISCAL: {factura.NumeroComprobante}").Bold().FontSize(12);
                        row.RelativeItem().AlignRight().Text($"Fecha: {factura.FechaEmision:dd/MM/yyyy}");
                    });
                });

                // ── Cuerpo de la factura ──────────────────────────────────
                page.Content().Column(col =>
                {
                    col.Spacing(10);

                    // Datos del receptor
                    col.Item().Border(1).Padding(8).Column(c =>
                    {
                        c.Item().Text("DATOS DEL CLIENTE").Bold().FontSize(11);
                        c.Item().Text($"Nombre: {factura.Padre.DatosFiscales?.RazonSocial ?? factura.Padre.Usuario.NombreCompleto}");
                        c.Item().Text($"RNC/Cédula: {factura.Padre.DatosFiscales?.RncCedula ?? "N/A"}");
                        c.Item().Text($"Servicio: {factura.Nino.NombreCompleto} — {factura.Mes}/{factura.Anio}");
                    });

                    // Tabla de detalles
                    col.Item().Table(table =>
                    {
                        // Definir columnas de la tabla
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(5);  // Descripción
                            cols.RelativeColumn(1);  // Cantidad
                            cols.RelativeColumn(2);  // Precio Unitario
                            cols.RelativeColumn(2);  // Subtotal
                        });

                        // Encabezado de la tabla
                        table.Header(h =>
                        {
                            h.Cell().Background(Colors.Blue.Darken3).Padding(4)
                                .Text("Descripción").FontColor(Colors.White).Bold();
                            h.Cell().Background(Colors.Blue.Darken3).Padding(4)
                                .Text("Cant.").FontColor(Colors.White).Bold().AlignCenter();
                            h.Cell().Background(Colors.Blue.Darken3).Padding(4)
                                .Text("Precio Unit.").FontColor(Colors.White).Bold().AlignRight();
                            h.Cell().Background(Colors.Blue.Darken3).Padding(4)
                                .Text("Subtotal").FontColor(Colors.White).Bold().AlignRight();
                        });

                        // Filas de detalle
                        var alterno = false;
                        foreach (var detalle in factura.Detalles)
                        {
                            var bg = alterno ? Colors.Grey.Lighten4 : Colors.White;
                            table.Cell().Background(bg).Padding(4).Text(detalle.Descripcion);
                            table.Cell().Background(bg).Padding(4).AlignCenter().Text(detalle.Cantidad.ToString("F0"));
                            table.Cell().Background(bg).Padding(4).AlignRight().Text($"RD$ {detalle.PrecioUnitario:N2}");
                            table.Cell().Background(bg).Padding(4).AlignRight().Text($"RD$ {detalle.Subtotal:N2}");
                            alterno = !alterno;
                        }
                    });

                    // Totales (subtotal, ITBIS, total)
                    col.Item().AlignRight().Width(250).Column(totales =>
                    {
                        totales.Item().Row(r =>
                        {
                            r.RelativeItem().Text("Subtotal:");
                            r.ConstantItem(120).AlignRight().Text($"RD$ {factura.Subtotal:N2}");
                        });
                        totales.Item().Row(r =>
                        {
                            r.RelativeItem().Text("ITBIS (18%):");
                            r.ConstantItem(120).AlignRight().Text($"RD$ {factura.Itbis:N2}");
                        });
                        totales.Item().BorderTop(2).Row(r =>
                        {
                            r.RelativeItem().Text("TOTAL:").Bold().FontSize(12);
                            r.ConstantItem(120).AlignRight().Text($"RD$ {factura.Total:N2}").Bold().FontSize(12);
                        });
                    });

                    // Instrucciones de pago si están configuradas
                    if (!string.IsNullOrEmpty(banco))
                    {
                        col.Item().Background(Colors.Yellow.Lighten4).Border(1).Padding(8).Column(c =>
                        {
                            c.Item().Text("INSTRUCCIONES DE PAGO").Bold();
                            c.Item().Text($"Banco: {banco}");
                            c.Item().Text($"Cuenta: {cuenta}");
                            c.Item().Text($"Titular: {titular}");
                            c.Item().Text("Transferencia bancaria o depósito en efectivo.");
                        });
                    }
                });

                // ── Pie de página ─────────────────────────────────────────
                page.Footer().AlignCenter()
                    .Text(t =>
                    {
                        t.Span("Fecha de vencimiento: ").Bold();
                        t.Span(factura.FechaVencimiento.ToString("dd/MM/yyyy"));
                        t.Span("   |   Estado: ").Bold();
                        t.Span(factura.EstadoPago.ToString());
                    });
            });
        });

        return document.GeneratePdf();
    }
}
