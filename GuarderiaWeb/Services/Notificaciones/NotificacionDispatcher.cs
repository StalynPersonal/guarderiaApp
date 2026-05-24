using GuarderiaWeb.Data;
using GuarderiaWeb.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace GuarderiaWeb.Services.Notificaciones;

/// <summary>
/// Orquestador central de notificaciones. Lee la configuración de canales activos
/// desde la BD y delega a cada canal (Dashboard, Email, WhatsApp).
/// </summary>
public class NotificacionDispatcher(
    ApplicationDbContext db,
    DashboardChannel dashboardChannel,
    EmailChannel emailChannel,
    WhatsAppChannel whatsAppChannel,
    ILogger<NotificacionDispatcher> logger) : INotificacionDispatcher
{
    /// <summary>
    /// Envía la notificación al usuario indicado por todos los canales activos para el evento.
    /// Si un canal falla, registra el error pero continúa con los demás canales.
    /// </summary>
    public async Task EnviarAsync(int evento, int usuarioDestinoId, Dictionary<string, string> datos)
    {
        // Obtener la configuración de canales para este tipo de evento
        var configEvento = await db.ConfiguracionesNotificacion
            .Include(c => c.Plantillas)
            .FirstOrDefaultAsync(c => c.TipoEvento == evento);

        if (configEvento == null)
        {
            logger.LogWarning("No hay configuración de notificación para el evento {Evento}", evento);
            return;
        }

        // Cargar datos del usuario destino (para email y teléfono)
        var usuario = await db.Usuarios
            .Include(u => u.Padre)
            .FirstOrDefaultAsync(u => u.Id == usuarioDestinoId);

        if (usuario == null)
        {
            logger.LogWarning("Usuario destino ID {Id} no encontrado para notificación {Evento}", usuarioDestinoId, evento);
            return;
        }

        // Agregar datos del usuario a los placeholders
        datos["NombrePadre"] = usuario.NombreCompleto;
        datos["Email"] = usuario.Email;

        // Canal Dashboard — siempre persiste en BD y envía push por SignalR
        if (configEvento.CanalDashboard)
        {
            try
            {
                var plantilla = configEvento.Plantillas.FirstOrDefault(p => p.Canal == CanalNotificacion.Dashboard);
                await dashboardChannel.EnviarAsync(usuarioDestinoId, evento, plantilla, datos);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error en canal Dashboard para evento {Evento}", evento);
            }
        }

        // Canal Email
        if (configEvento.CanalEmail && !string.IsNullOrEmpty(usuario.Email))
        {
            try
            {
                var plantilla = configEvento.Plantillas.FirstOrDefault(p => p.Canal == CanalNotificacion.Email);
                await emailChannel.EnviarAsync(usuario.Email, usuario.NombreCompleto, plantilla, datos);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error en canal Email para evento {Evento}", evento);
            }
        }

        // Canal WhatsApp — solo si el padre tiene teléfono registrado
        if (configEvento.CanalWhatsApp && datos.TryGetValue("Telefono", out var telefono) && !string.IsNullOrEmpty(telefono))
        {
            try
            {
                var plantilla = configEvento.Plantillas.FirstOrDefault(p => p.Canal == CanalNotificacion.WhatsApp);
                await whatsAppChannel.EnviarAsync(telefono, plantilla, datos);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error en canal WhatsApp para evento {Evento}", evento);
            }
        }
    }

    /// <summary>
    /// Envía la notificación a todos los usuarios con el rol indicado.
    /// Útil para alertas que deben llegar a todos los administradores.
    /// </summary>
    public async Task EnviarARolAsync(int evento, RolUsuario rol, Dictionary<string, string> datos)
    {
        // Obtener todos los usuarios activos con ese rol
        var usuariosIds = await db.Usuarios
            .Where(u => u.Rol == rol && u.Activo)
            .Select(u => u.Id)
            .ToListAsync();

        foreach (var id in usuariosIds)
        {
            // Cada envío tiene su propio diccionario para evitar contaminación entre iteraciones
            await EnviarAsync(evento, id, new Dictionary<string, string>(datos));
        }
    }

    /// <summary>
    /// Envía una notificación de prueba con datos ficticios usando solo los canales activos
    /// para los que se haya provisto un destino. Los canales sin destino se omiten.
    /// </summary>
    public async Task EnviarPruebaAsync(int evento, string? emailDestino, string? telefonoDestino)
    {
        // Datos de prueba genéricos para rellenar placeholders de la plantilla
        var datosPrueba = new Dictionary<string, string>
        {
            ["NombreNino"]       = "Juan Pérez (prueba)",
            ["NombrePadre"]      = "María García (prueba)",
            ["Hora"]             = DateTime.Now.ToString("HH:mm"),
            ["Monto"]            = "1,500.00",
            ["FechaVencimiento"] = DateTime.Today.AddDays(5).ToString("dd/MM/yyyy"),
            ["NombreGuarderia"]  = "Guardería Ejemplo",
            ["NumeroFactura"]    = "F01-2025-000001"
        };

        // Cargar configuración de canales activos para este evento
        var configEvento = await db.ConfiguracionesNotificacion
            .Include(c => c.Plantillas)
            .FirstOrDefaultAsync(c => c.TipoEvento == evento);

        // Canal Dashboard — crear notificación de prueba para el administrador
        if (configEvento?.CanalDashboard == true)
        {
            try
            {
                var adminId = await db.Usuarios
                    .Where(u => u.Rol == RolUsuario.Administrador && u.Activo)
                    .Select(u => u.Id)
                    .FirstOrDefaultAsync();

                if (adminId != 0)
                {
                    var plantilla = configEvento.Plantillas.FirstOrDefault(p => p.Canal == CanalNotificacion.Dashboard);
                    await dashboardChannel.EnviarAsync(adminId, evento, plantilla, datosPrueba);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error en canal Dashboard (prueba) para evento {Evento}", evento);
            }
        }

        // Canal Email — solo si se proporcionó un email de destino
        if (configEvento?.CanalEmail == true && !string.IsNullOrWhiteSpace(emailDestino))
        {
            try
            {
                var plantilla = configEvento?.Plantillas.FirstOrDefault(p => p.Canal == CanalNotificacion.Email)
                    ?? await db.PlantillasNotificacion.FirstOrDefaultAsync(p => p.TipoEvento == evento && p.Canal == CanalNotificacion.Email);

                await emailChannel.EnviarAsync(emailDestino.Trim(), "Administrador", plantilla, datosPrueba);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error en canal Email (prueba) para evento {Evento} a {Email}", evento, emailDestino);
                throw;
            }
        }

        // Canal WhatsApp — usa el template "hello_world" para pruebas porque:
        // 1. Las plantillas del sistema aún no tienen NombreTemplateMeta configurado
        // 2. El texto libre requiere ventana de 24h activa (el padre debió escribir primero)
        // En producción, EnviarAsync usa el template real si NombreTemplateMeta está configurado.
        if (configEvento?.CanalWhatsApp == true && !string.IsNullOrWhiteSpace(telefonoDestino))
        {
            try
            {
                await whatsAppChannel.EnviarPruebaHelloWorldAsync(telefonoDestino.Trim());
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error en canal WhatsApp (prueba) para evento {Evento} a {Telefono}", evento, telefonoDestino);
                throw;
            }
        }
    }
}
