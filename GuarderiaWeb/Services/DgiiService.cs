using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GuarderiaWeb.Data;
using GuarderiaWeb.Helpers;
using GuarderiaWeb.Models;
using GuarderiaWeb.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace GuarderiaWeb.Services;

/// <summary>
/// Gestiona el ciclo completo del e-CF con la DGII:
/// validación de datos → código de seguridad → generación XML → envío → registro de respuesta.
/// Todas las URLs y credenciales se leen desde la tabla Configuraciones.
/// </summary>
public interface IDgiiService
{
    /// <summary>
    /// Procesa y envía el e-CF de una factura a la DGII.
    /// Valida datos → obtiene código de seguridad → genera XML → envía.
    /// </summary>
    Task<(bool Exito, string Mensaje)> EnviarEcfAsync(int facturaId);
}

public class DgiiService(
    ApplicationDbContext db,
    IConfiguracionService config,
    IGeneradorXML generadorXml,
    IHttpClientFactory httpClientFactory) : IDgiiService
{
    private static readonly JsonSerializerOptions _jsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>
    /// Ciclo completo de envío del e-CF a la DGII.
    /// 1. Carga factura y snapshot.
    /// 2. Valida datos requeridos.
    /// 3. Obtiene código de seguridad de la DGII.
    /// 4. Genera XML en memoria.
    /// 5. Envía XML a la DGII.
    /// 6. Persiste resultado (KeyXml, RespuestaDGII, EstadoEnvioDGII).
    /// </summary>
    public async Task<(bool Exito, string Mensaje)> EnviarEcfAsync(int facturaId)
    {
        // ── 1. Cargar factura ─────────────────────────────────────────────────
        var factura = await db.Facturas.FindAsync(facturaId)
            ?? throw new InvalidOperationException($"Factura ID {facturaId} no encontrada.");

        if (factura.EstadoEnvioDGII == EstadoEnvioDGII.Enviado)
            return (false, "Esta factura ya fue enviada a la DGII correctamente.");

        if (string.IsNullOrWhiteSpace(factura.SnapshotJson))
            return (false, "La factura no tiene snapshot JSON. Regenere la factura.");

        var snapshot = JsonSerializer.Deserialize<FacturaSnapshot>(factura.SnapshotJson)
            ?? throw new InvalidOperationException("No se pudo deserializar el snapshot JSON de la factura.");

        // ── 2. Validar datos requeridos ───────────────────────────────────────
        var errores = generadorXml.ValidarDatos(snapshot);
        if (errores.Count > 0)
        {
            var mensaje = "Datos incompletos para envío a la DGII:\n" + string.Join("\n", errores.Select(e => $"• {e}"));
            await GuardarRespuestaAsync(factura, null, null, EstadoEnvioDGII.Error, mensaje);
            return (false, mensaje);
        }

        // ── 3. Obtener código de seguridad ────────────────────────────────────
        string codigoSeguridad;
        try
        {
            codigoSeguridad = await ObtenerCodigoSeguridadAsync(snapshot);
        }
        catch (Exception ex)
        {
            var msg = $"Error al obtener código de seguridad de la DGII: {ex.Message}";
            await GuardarRespuestaAsync(factura, null, null, EstadoEnvioDGII.Error, msg);
            return (false, msg);
        }

        // ── 4. Generar XML en memoria ─────────────────────────────────────────
        var xmlBytes = generadorXml.GenerarEcf(snapshot, codigoSeguridad);

        // ── 5. Enviar XML a la DGII ───────────────────────────────────────────
        string keyXml;
        string respuesta;
        try
        {
            (keyXml, respuesta) = await EnviarXmlAsync(snapshot.NumeroComprobante, xmlBytes);
        }
        catch (Exception ex)
        {
            var msg = $"Error al enviar XML a la DGII: {ex.Message}";
            await GuardarRespuestaAsync(factura, codigoSeguridad, null, EstadoEnvioDGII.Error, msg);
            return (false, msg);
        }

        // ── 6. Persistir resultado ────────────────────────────────────────────
        await GuardarRespuestaAsync(factura, codigoSeguridad, keyXml, EstadoEnvioDGII.Enviado, respuesta);
        return (true, $"e-CF enviado correctamente. KeyXml: {keyXml}");
    }

    // ── Métodos privados ──────────────────────────────────────────────────────

    /// <summary>
    /// Llama a la API de la DGII para obtener el código de seguridad del NCF.
    /// URL configurada en: DGII.Api.UrlCodigoSeguridad
    /// </summary>
    private async Task<string> ObtenerCodigoSeguridadAsync(FacturaSnapshot snapshot)
    {
        var url        = await config.GetAsync("DGII.Api.UrlCodigoSeguridad");
        var rncEmisor  = await config.GetAsync("DGII.Api.RncEmisor");
        var token      = await config.GetAsync("DGII.Api.Token");

        if (string.IsNullOrWhiteSpace(url))
            throw new InvalidOperationException("URL de código de seguridad DGII no configurada (DGII.Api.UrlCodigoSeguridad).");

        var cliente = httpClientFactory.CreateClient("DGII");
        AplicarAuth(cliente, token);

        var payload = new
        {
            RNCEmisor = LimpiarRnc(snapshot.Guarderia.RNC),
            eNCF      = snapshot.NumeroComprobante
        };

        var content  = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        var response = await cliente.PostAsync(url, content);
        var body     = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"HTTP {(int)response.StatusCode}: {body}");

        // La DGII devuelve { "CodigoSeguridad": "XXXX" } o similar
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        if (root.TryGetProperty("CodigoSeguridad", out var cs) && cs.GetString() is { } codigo && !string.IsNullOrWhiteSpace(codigo))
            return codigo;

        // Fallback: intentar propiedad en minúsculas
        if (root.TryGetProperty("codigoSeguridad", out var cs2) && cs2.GetString() is { } codigo2 && !string.IsNullOrWhiteSpace(codigo2))
            return codigo2;

        throw new InvalidOperationException($"La DGII no retornó un código de seguridad válido. Respuesta: {body}");
    }

    /// <summary>
    /// Envía el XML e-CF a la API de la DGII.
    /// URL configurada en: DGII.Api.UrlEnviarXml
    /// Retorna (KeyXml, MensajeRespuesta).
    /// </summary>
    private async Task<(string KeyXml, string Respuesta)> EnviarXmlAsync(string ncf, byte[] xmlBytes)
    {
        var url   = await config.GetAsync("DGII.Api.UrlEnviarXml");
        var token = await config.GetAsync("DGII.Api.Token");

        if (string.IsNullOrWhiteSpace(url))
            throw new InvalidOperationException("URL de envío de XML DGII no configurada (DGII.Api.UrlEnviarXml).");

        var cliente = httpClientFactory.CreateClient("DGII");
        AplicarAuth(cliente, token);

        // La DGII acepta el XML como multipart/form-data o application/xml según la versión del API
        using var form = new MultipartFormDataContent();
        var xmlContent = new ByteArrayContent(xmlBytes);
        xmlContent.Headers.ContentType = new MediaTypeHeaderValue("application/xml");
        form.Add(xmlContent, "xml", $"{ncf}.xml");

        var response = await cliente.PostAsync(url, form);
        var body     = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"HTTP {(int)response.StatusCode}: {body}");

        // La DGII devuelve { "trackId": "...", "estado": "ACEPTADO", "mensaje": "..." }
        string keyXml   = string.Empty;
        string mensaje  = body;

        try
        {
            using var doc  = JsonDocument.Parse(body);
            var root = doc.RootElement;

            if (root.TryGetProperty("trackId", out var tk))   keyXml  = tk.GetString() ?? string.Empty;
            else if (root.TryGetProperty("TrackId", out var tk2)) keyXml = tk2.GetString() ?? string.Empty;

            if (root.TryGetProperty("mensaje", out var mj))   mensaje = mj.GetString() ?? body;
            else if (root.TryGetProperty("Mensaje", out var mj2)) mensaje = mj2.GetString() ?? body;
        }
        catch
        {
            // Si la respuesta no es JSON válido, usamos el body completo como mensaje
        }

        return (keyXml, mensaje);
    }

    /// <summary>
    /// Persiste el resultado del envío en la BD.
    /// Se llama tanto en éxito como en error.
    /// </summary>
    private async Task GuardarRespuestaAsync(
        GuarderiaWeb.Models.Entities.Factura factura,
        string? codigoSeguridad,
        string? keyXml,
        EstadoEnvioDGII estado,
        string respuesta)
    {
        if (codigoSeguridad is not null) factura.CodigoSeguridad = codigoSeguridad;
        if (keyXml         is not null) factura.KeyXml          = keyXml;
        factura.RespuestaDGII    = respuesta;
        factura.EstadoEnvioDGII  = estado;
        await db.SaveChangesAsync();
    }

    /// <summary>Aplica autenticación Bearer si hay token configurado.</summary>
    private static void AplicarAuth(HttpClient cliente, string? token)
    {
        if (!string.IsNullOrWhiteSpace(token))
            cliente.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", token);
    }

    /// <summary>Elimina guiones y espacios del RNC/Cédula.</summary>
    private static string LimpiarRnc(string rnc) =>
        rnc.Replace("-", "").Replace(" ", "").Trim();
}
