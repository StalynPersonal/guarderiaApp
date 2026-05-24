using GuarderiaWeb.Models.Entities;
using GuarderiaWeb.Services;
using System.Net;
using System.Net.Mail;

namespace GuarderiaWeb.Services.Notificaciones;

/// <summary>
/// Canal de notificaciones por correo electrónico usando SMTP configurable desde BD.
/// Compatible con Gmail, Outlook y cualquier servidor SMTP estándar.
/// </summary>
public class EmailChannel(IConfiguracionService config, ILogger<EmailChannel> logger)
{
    /// <summary>
    /// Envía un correo al destinatario con la plantilla del evento.
    /// Si el SMTP no está configurado, registra una advertencia y omite el envío.
    /// </summary>
    public async Task EnviarAsync(
        string emailDestino,
        string nombreDestino,
        PlantillaNotificacion? plantilla,
        Dictionary<string, string> datos)
    {
        var smtpConfig = await ObtenerConfigSmtpAsync();
        if (smtpConfig is null)
        {
            logger.LogWarning("SMTP no configurado. Email no enviado a {Email}", emailDestino);
            return;
        }

        var asunto = ResolverPlaceholders(plantilla?.Asunto ?? "Notificación", datos);
        var cuerpo = ResolverPlaceholders(plantilla?.Cuerpo ?? "", datos);

        try
        {
            using var mensaje = new MailMessage
            {
                From       = new MailAddress(smtpConfig.Usuario, smtpConfig.RemitenteNombre),
                Subject    = asunto,
                Body       = GenerarHtml(asunto, cuerpo),
                IsBodyHtml = true
            };
            mensaje.To.Add(new MailAddress(emailDestino, nombreDestino));

            using var cliente = new SmtpClient(smtpConfig.Host, smtpConfig.Puerto)
            {
                EnableSsl             = smtpConfig.Ssl,
                Credentials           = new NetworkCredential(smtpConfig.Usuario, smtpConfig.Clave),
                DeliveryMethod        = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false
            };

            await cliente.SendMailAsync(mensaje);
            logger.LogInformation("Email enviado a {Email} — {Asunto}", emailDestino, asunto);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error al enviar email a {Email}", emailDestino);
            throw;
        }
    }

    /// <summary>
    /// Envía un correo transaccional simple (verificación de email, etc.) usando la config SMTP en BD.
    /// Devuelve true si el correo fue enviado, false si el SMTP no está configurado.
    /// </summary>
    public async Task<bool> EnviarVerificacionAsync(string emailDestino, string nombreDestino, string asunto, string cuerpo)
    {
        var smtpConfig = await ObtenerConfigSmtpAsync();
        if (smtpConfig is null)
        {
            logger.LogWarning("SMTP no configurado. Correo de verificación no enviado a {Email}", emailDestino);
            return false;
        }

        try
        {
            using var mensaje = new MailMessage
            {
                From       = new MailAddress(smtpConfig.Usuario, smtpConfig.RemitenteNombre),
                Subject    = asunto,
                Body       = GenerarHtml(asunto, cuerpo),
                IsBodyHtml = true
            };
            mensaje.To.Add(new MailAddress(emailDestino, nombreDestino));

            using var cliente = new SmtpClient(smtpConfig.Host, smtpConfig.Puerto)
            {
                EnableSsl             = smtpConfig.Ssl,
                Credentials           = new NetworkCredential(smtpConfig.Usuario, smtpConfig.Clave),
                DeliveryMethod        = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false
            };

            await cliente.SendMailAsync(mensaje);
            logger.LogInformation("Correo de verificación enviado a {Email}", emailDestino);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error al enviar correo de verificación a {Email}", emailDestino);
            throw;
        }
    }

    /// <summary>
    /// Envía un correo de prueba usando los parámetros pasados directamente (sin caché).
    /// Usado desde la página de configuración para verificar que el SMTP funciona.
    /// </summary>
    public async Task EnviarPruebaAsync(
        string emailDestino,
        string host, int puerto, string usuario, string clave, string nombreRemitente, bool ssl)
    {
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(usuario) || string.IsNullOrWhiteSpace(clave))
            throw new InvalidOperationException("Complete todos los campos SMTP antes de enviar la prueba.");

        using var mensaje = new MailMessage
        {
            From       = new MailAddress(usuario, nombreRemitente),
            Subject    = "✅ Correo de prueba — Creceré",
            Body       = GenerarHtml(
                "Correo de prueba — Creceré",
                "Este es un mensaje de prueba enviado desde el sistema Creceré.\n\n" +
                "Si lo recibió, la configuración SMTP está funcionando correctamente."),
            IsBodyHtml = true
        };
        mensaje.To.Add(emailDestino);

        using var cliente = new SmtpClient(host, puerto)
        {
            EnableSsl             = ssl,
            Credentials           = new NetworkCredential(usuario, clave),
            DeliveryMethod        = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false
        };

        await cliente.SendMailAsync(mensaje);
    }

    /// <summary>Lee y valida la configuración SMTP desde la BD. Devuelve null si falta algún campo.</summary>
    private async Task<SmtpConfig?> ObtenerConfigSmtpAsync()
    {
        var host    = await config.GetAsync("Email.Smtp.Host");
        var usuario = await config.GetAsync("Email.Smtp.Usuario");
        var clave   = await config.GetAsync("Email.Smtp.Clave");

        if (string.IsNullOrWhiteSpace(host) ||
            string.IsNullOrWhiteSpace(usuario) ||
            string.IsNullOrWhiteSpace(clave))
            return null;

        var puertoStr = await config.GetAsync("Email.Smtp.Puerto");
        var sslStr    = await config.GetAsync("Email.Smtp.Ssl");
        var nombre    = await config.GetAsync("Email.Smtp.RemitenteNombre");

        return new SmtpConfig
        {
            Host            = host,
            Puerto          = int.TryParse(puertoStr, out var p) ? p : 587,
            Usuario         = usuario,
            Clave           = clave,
            Ssl             = !string.Equals(sslStr, "false", StringComparison.OrdinalIgnoreCase),
            RemitenteNombre = string.IsNullOrWhiteSpace(nombre) ? "Creceré" : nombre
        };
    }

    /// <summary>Genera HTML del correo con encabezado azul y pie de página.</summary>
    private static string GenerarHtml(string asunto, string cuerpo) =>
        $"""
        <!DOCTYPE html>
        <html>
        <body style="margin:0;padding:0;background:#f4f6f8;font-family:Arial,sans-serif;">
          <table width="100%" cellpadding="0" cellspacing="0">
            <tr><td align="center" style="padding:30px 20px;">
              <table width="600" cellpadding="0" cellspacing="0" style="background:#fff;border-radius:8px;overflow:hidden;box-shadow:0 2px 8px rgba(0,0,0,0.1);">
                <tr>
                  <td style="background:linear-gradient(135deg,#1565c0,#1976d2);padding:28px 32px;">
                    <h1 style="margin:0;color:#fff;font-size:20px;font-weight:600;">{asunto}</h1>
                  </td>
                </tr>
                <tr>
                  <td style="padding:32px;">
                    <p style="margin:0;color:#333;font-size:15px;line-height:1.7;">
                      {cuerpo.Replace("\n", "<br/>")}
                    </p>
                  </td>
                </tr>
                <tr>
                  <td style="padding:16px 32px;background:#f8f9fa;border-top:1px solid #eee;">
                    <p style="margin:0;font-size:12px;color:#999;">
                      Este mensaje fue enviado automáticamente por el sistema Creceré. No responda a este correo.
                    </p>
                  </td>
                </tr>
              </table>
            </td></tr>
          </table>
        </body>
        </html>
        """;

    /// <summary>Sustituye placeholders {{Clave}} en el texto.</summary>
    private static string ResolverPlaceholders(string texto, Dictionary<string, string> datos)
    {
        foreach (var (clave, valor) in datos)
            texto = texto.Replace($"{{{{{clave}}}}}", valor);
        return texto;
    }

    private sealed class SmtpConfig
    {
        public string Host { get; set; } = string.Empty;
        public int Puerto { get; set; } = 587;
        public string Usuario { get; set; } = string.Empty;
        public string Clave { get; set; } = string.Empty;
        public bool Ssl { get; set; } = true;
        public string RemitenteNombre { get; set; } = "Creceré";
    }
}
