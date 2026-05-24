using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace GuarderiaWeb.Components.Hubs;

/// <summary>
/// Hub de SignalR para notificaciones en tiempo real en el dashboard.
/// Cada usuario se une a su grupo personal al conectarse.
/// </summary>
[Authorize]
public class NotificacionHub : Hub
{
    /// <summary>
    /// Al conectarse, el usuario se une a su grupo personal (por ID) y al grupo de su rol.
    /// Esto permite enviar notificaciones tanto individuales como por rol (ej. todos los admins).
    /// </summary>
    public override async Task OnConnectedAsync()
    {
        var userId = Context.UserIdentifier;
        var rol = Context.User?.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;

        if (userId != null)
        {
            // Grupo personal: "user-{id}"
            await Groups.AddToGroupAsync(Context.ConnectionId, $"user-{userId}");

            // Grupo por rol: "rol-Administrador", "rol-Padre", etc.
            if (rol != null)
                await Groups.AddToGroupAsync(Context.ConnectionId, $"rol-{rol}");
        }

        await base.OnConnectedAsync();
    }
}
