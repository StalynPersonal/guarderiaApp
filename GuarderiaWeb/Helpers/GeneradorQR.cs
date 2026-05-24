using QRCoder;

namespace GuarderiaWeb.Helpers;

/// <summary>
/// Genera imágenes QR en formato PNG para incluir en facturas PDF.
/// </summary>
public static class GeneradorQR
{
    /// <summary>
    /// Genera un código QR con el texto indicado y retorna los bytes PNG.
    /// </summary>
    /// <param name="texto">Contenido del QR (ej. número de comprobante, URL de verificación).</param>
    /// <param name="pixelsPorModulo">Tamaño de cada módulo del QR en píxeles (default: 4).</param>
    public static byte[] GenerarPng(string texto, int pixelsPorModulo = 4)
    {
        // Crear el generador de QR con nivel de corrección de errores Medio
        var qrGenerator = new QRCodeGenerator();
        var qrData = qrGenerator.CreateQrCode(texto, QRCodeGenerator.ECCLevel.M);

        // Renderizar como PNG en escala de grises (blanco y negro)
        var qrCode = new PngByteQRCode(qrData);
        return qrCode.GetGraphic(pixelsPorModulo);
    }

    /// <summary>
    /// Genera un código QR con datos de la factura para verificación.
    /// El texto del QR contiene: NCF|Fecha|Total|RNC emisor.
    /// </summary>
    public static byte[] GenerarQrFactura(string ncf, DateTime fecha, decimal total, string rncEmisor)
    {
        // Formato estándar para verificación fiscal
        var contenido = $"{ncf}|{fecha:yyyyMMdd}|{total:F2}|{rncEmisor}";
        return GenerarPng(contenido, pixelsPorModulo: 4);
    }
}
