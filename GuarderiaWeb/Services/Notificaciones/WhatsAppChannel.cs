using GuarderiaWeb.Models.Entities;
using GuarderiaWeb.Services;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace GuarderiaWeb.Services.Notificaciones;

/// <summary>
/// Canal de notificaciones por WhatsApp usando la Meta Cloud API (oficial, gratuita
/// hasta 1.000 conversaciones/mes). No requiere SDK externo — usa HttpClient directo.
///
/// IMPORTANTE: Meta requiere plantillas (templates) pre-aprobadas para mensajes
/// iniciados por el negocio. Los mensajes de texto libre solo están disponibles
/// dentro de una ventana de 24 h después de que el usuario haya escrito primero.
/// Para todas las notificaciones del sistema se usan templates aprobados.
///
/// Configuración necesaria en la tabla Configuraciones (Admin → Configuración):
///   Notificaciones.Meta.PhoneNumberId  — ID del número en Meta for Developers
///   Notificaciones.Meta.AccessToken    — Token de acceso permanente (System User)
///
/// Cómo obtener las credenciales:
///   1. Crear app en https://developers.facebook.com  (tipo: Business)
///   2. Agregar producto "WhatsApp" a la app
///   3. En WhatsApp → Configuración de la API: copiar Phone Number ID y Access Token
///   4. Para producción: crear un System User en Business Manager con token permanente
/// </summary>
public class WhatsAppChannel(
    IConfiguracionService config,
    IHttpClientFactory httpClientFactory,
    ILogger<WhatsAppChannel> logger)
{
    // URL base de la Meta Graph API
    private const string GraphApiVersion = "v21.0";
    private const string GraphApiBase    = "https://graph.facebook.com";

    /// <summary>
    /// Envía un mensaje de WhatsApp usando el template aprobado asociado a la plantilla.
    /// Si la plantilla no tiene nombre de template configurado, usa texto libre
    /// (solo funciona dentro de la ventana de 24h de conversación activa).
    /// </summary>
    public async Task EnviarAsync(
        string telefonoDestino,
        PlantillaNotificacion? plantilla,
        Dictionary<string, string> datos)
    {
        var (phoneNumberId, accessToken) = await ObtenerCredencialesAsync();
        if (phoneNumberId is null) return; // warning ya logueado en ObtenerCredencialesAsync

        var telefono = NormalizarTelefono(telefonoDestino);
        var url      = $"{GraphApiBase}/{GraphApiVersion}/{phoneNumberId}/messages";

        // Si la plantilla tiene un nombre de template de Meta, usarlo (recomendado).
        // Si no, intentar texto libre (solo funciona con ventana 24h abierta).
        object payload;
        if (!string.IsNullOrWhiteSpace(plantilla?.NombreTemplateMeta))
        {
            // Mensaje por template aprobado — funciona siempre, sin ventana de 24h
            payload = new
            {
                messaging_product = "whatsapp",
                to                = telefono,
                type              = "template",
                template          = new
                {
                    name     = plantilla.NombreTemplateMeta,
                    language = new { code = "es" }
                }
            };
        }
        else
        {
            // Texto libre — requiere ventana de 24h activa (padre escribió primero)
            var cuerpo = ResolverPlaceholders(plantilla?.Cuerpo ?? string.Empty, datos);
            if (string.IsNullOrWhiteSpace(cuerpo))
            {
                logger.LogWarning("Plantilla de WhatsApp vacía. Mensaje no enviado a {Telefono}", telefono);
                return;
            }
            payload = new
            {
                messaging_product = "whatsapp",
                recipient_type    = "individual",
                to                = telefono,
                type              = "text",
                text              = new { preview_url = false, body = cuerpo }
            };
        }

        await PostAsync(url, accessToken!, payload, telefono);
    }

    /// <summary>
    /// Envía el template "hello_world" pre-aprobado por Meta.
    /// Usado exclusivamente por el botón de prueba del panel de administración
    /// para verificar que las credenciales y el número son correctos.
    /// </summary>
    public async Task EnviarPruebaHelloWorldAsync(string telefonoDestino)
    {
        var (phoneNumberId, accessToken) = await ObtenerCredencialesAsync();
        if (phoneNumberId is null) return;

        var telefono = NormalizarTelefono(telefonoDestino);
        var url      = $"{GraphApiBase}/{GraphApiVersion}/{phoneNumberId}/messages";

        // "hello_world" es el template en inglés que Meta aprueba automáticamente
        // en todas las cuentas. Sirve solo para verificar la conectividad.
        var payload = new
        {
            messaging_product = "whatsapp",
            to                = telefono,
            type              = "template",
            template          = new
            {
                name     = "hello_world",
                language = new { code = "en_US" }
            }
        };

        await PostAsync(url, accessToken!, payload, telefono);
    }

    // ── Privados ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Lee PhoneNumberId y AccessToken desde la configuración.
    /// Retorna (null, null) si alguno falta, registrando un warning.
    /// </summary>
    private async Task<(string? PhoneNumberId, string? AccessToken)> ObtenerCredencialesAsync()
    {
        var phoneNumberId = await config.GetAsync("Notificaciones.Meta.PhoneNumberId");
        var accessToken   = await config.GetAsync("Notificaciones.Meta.AccessToken");

        if (string.IsNullOrWhiteSpace(phoneNumberId) || string.IsNullOrWhiteSpace(accessToken))
        {
            logger.LogWarning(
                "WhatsApp (Meta) no configurado. " +
                "Configure Notificaciones.Meta.PhoneNumberId y Notificaciones.Meta.AccessToken.");
            return (null, null);
        }

        return (phoneNumberId, accessToken);
    }

    /// <summary>
    /// Normaliza el número de teléfono al formato que espera Meta:
    /// solo dígitos con código de país "1" (Rep. Dom. / EE.UU.), sin "+", espacios ni guiones.
    /// Si el número tiene 10 dígitos (sin código de país), antepone "1" automáticamente.
    /// Ejemplos:
    ///   "8298558029"    → "18298558029"  (10 dígitos → agrega código de país)
    ///   "+18298558029"  → "18298558029"  (quita el +)
    ///   "1-829-855-8029"→ "18298558029"  (quita guiones)
    /// </summary>
    private static string NormalizarTelefono(string telefono)
    {
        // Quitar +, espacios y guiones
        var limpio = telefono.Trim()
            .Replace(" ", "")
            .Replace("-", "")
            .TrimStart('+');

        // Si tiene 10 dígitos es un número local sin código de país — agregar "1"
        if (limpio.Length == 10 && !limpio.StartsWith('1'))
            limpio = "1" + limpio;

        return limpio;
    }

    /// <summary>Ejecuta el POST a la Meta API y maneja errores de forma uniforme.</summary>
    private async Task PostAsync(string url, string accessToken, object payload, string telefono)
    {
        var json   = JsonSerializer.Serialize(payload);
        var client = httpClientFactory.CreateClient("MetaWhatsApp");

        // El token se establece por request para no contaminar instancias reutilizadas
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            var response = await client.PostAsync(
                url,
                new StringContent(json, Encoding.UTF8, "application/json"));

            if (response.IsSuccessStatusCode)
            {
                logger.LogInformation(
                    "WhatsApp (Meta) enviado a {Telefono}. Status: {Status}",
                    telefono, response.StatusCode);
                return;
            }

            var errorBody = await response.Content.ReadAsStringAsync();
            logger.LogError(
                "Error WhatsApp (Meta) a {Telefono}. Status: {Status}. Respuesta: {Error}",
                telefono, response.StatusCode, errorBody);

            throw new InvalidOperationException(
                $"Meta API rechazó el mensaje ({response.StatusCode}): {errorBody}");
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Error de red al enviar WhatsApp (Meta) a {Telefono}", telefono);
            throw;
        }
    }

    /// <summary>Sustituye los placeholders {{Clave}} en el texto del mensaje.</summary>
    private static string ResolverPlaceholders(string texto, Dictionary<string, string> datos)
    {
        foreach (var (clave, valor) in datos)
            texto = texto.Replace($"{{{{{clave}}}}}", valor);
        return texto;
    }
}
