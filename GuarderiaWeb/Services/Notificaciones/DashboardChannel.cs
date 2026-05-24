using GuarderiaWeb.Components.Hubs;
using GuarderiaWeb.Data;
using GuarderiaWeb.Models.Entities;
using Microsoft.AspNetCore.SignalR;

namespace GuarderiaWeb.Services.Notificaciones;

/// <summary>
/// Canal de notificaciones en el dashboard.
/// Persiste la notificación en la base de datos y la envía en tiempo real
/// al usuario conectado a través de SignalR.
/// </summary>
public class DashboardChannel(
    ApplicationDbContext db,
    IHubContext<NotificacionHub> hubContext)
{
    /// <summary>
    /// Guarda la notificación en BD y hace push al usuario si está conectado.
    /// La notificación queda persistida aunque el usuario no esté en línea.
    /// </summary>
    public async Task EnviarAsync(
        int usuarioId,
        int tipo,
        PlantillaNotificacion? plantilla,
        Dictionary<string, string> datos)
    {
        var titulo  = ResolverPlaceholders(plantilla?.Asunto ?? tipo.ToString(), datos);
        var mensaje = ResolverPlaceholders(plantilla?.Cuerpo ?? "", datos);

        var notificacion = new Notificacion
        {
            UsuarioDestinoId = usuarioId,
            Titulo           = titulo,
            Mensaje          = mensaje,
            Tipo             = tipo,
            Leida            = false,
            FechaCreacion    = DateTime.UtcNow
        };

        db.Notificaciones.Add(notificacion);
        await db.SaveChangesAsync();

        await hubContext.Clients
            .Group($"user-{usuarioId}")
            .SendAsync("RecibirNotificacion", new
            {
                notificacion.Id,
                notificacion.Titulo,
                notificacion.Mensaje,
                notificacion.Tipo,
                notificacion.FechaCreacion
            });
    }

    /// <summary>Sustituye los placeholders {{Clave}} en el texto con los valores del diccionario.</summary>
    private static string ResolverPlaceholders(string texto, Dictionary<string, string> datos)
    {
        foreach (var (clave, valor) in datos)
            texto = texto.Replace($"{{{{{clave}}}}}", valor);
        return texto;
    }
}
