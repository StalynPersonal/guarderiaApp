using GuarderiaWeb.Models.Enums;

namespace GuarderiaWeb.Services.Notificaciones;

/// <summary>
/// Punto de entrada único para enviar notificaciones.
/// Internamente enruta a los canales activos (Dashboard, Email, WhatsApp)
/// según la configuración en base de datos para cada tipo de evento.
/// </summary>
public interface INotificacionDispatcher
{
    /// <summary>
    /// Envía una notificación por todos los canales configurados como activos para el evento.
    /// </summary>
    /// <param name="evento">Id del tipo de evento (tabla TiposEvento en BD).</param>
    /// <param name="usuarioDestinoId">ID del usuario que recibirá la notificación.</param>
    /// <param name="datos">
    /// Diccionario de placeholders para rellenar la plantilla del mensaje.
    /// Ej: { "NombreNino" = "Juan", "Hora" = "14:00", "Telefono" = "+18091234567" }
    /// </param>
    Task EnviarAsync(int evento, int usuarioDestinoId, Dictionary<string, string> datos);

    /// <summary>
    /// Envía una notificación a todos los usuarios con el rol indicado (ej. Administrador).
    /// </summary>
    Task EnviarARolAsync(int evento, RolUsuario rol, Dictionary<string, string> datos);

    /// <summary>
    /// Envía una notificación de prueba con datos ficticios.
    /// Solo para uso desde el panel de configuración del administrador.
    /// Cada parámetro de contacto es opcional: si es null/vacío se omite ese canal
    /// aunque esté activo en la configuración.
    /// </summary>
    /// <param name="evento">Id del tipo de evento.</param>
    /// <param name="emailDestino">Correo de destino para prueba del canal Email (null = omitir).</param>
    /// <param name="telefonoDestino">Teléfono de destino para prueba del canal WhatsApp (null = omitir).</param>
    Task EnviarPruebaAsync(int evento, string? emailDestino, string? telefonoDestino);
}
