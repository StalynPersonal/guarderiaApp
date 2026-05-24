using GuarderiaWeb.Data;
using GuarderiaWeb.Helpers;
using GuarderiaWeb.Models.Entities;
using GuarderiaWeb.Models.Enums;
using GuarderiaWeb.Models.ViewModels;
using GuarderiaWeb.Services.Notificaciones;
using Microsoft.EntityFrameworkCore;

namespace GuarderiaWeb.Services;

public interface IAuthService
{
    Task<(bool exito, string? token, string? error)> LoginAsync(LoginVM model);
    Task<(bool exito, string? error, bool emailEnviado)> RegistrarPadreAsync(RegistroPadreVM model, string baseUrl);
    Task<(bool exito, string? error)> VerificarEmailAsync(string token);
    Task<(bool exito, string? error)> ReenviarVerificacionEmailAsync(int padreId, string baseUrl);
    Task<(bool exito, string? error)> EnviarResetPasswordAsync(int usuarioId, string email, string nombre, string baseUrl);
    Task<(bool exito, string? error)> ResetPasswordAsync(string token, string nuevaPassword);
    Task<Usuario?> ObtenerUsuarioPorIdAsync(int id);
    Task CambiarPasswordAsync(int usuarioId, string nuevaPassword);
    Task<bool> EmailExisteAsync(string email);
}

public class AuthService(
    ApplicationDbContext db,
    ITokenService tokenService,
    EmailChannel emailChannel,
    ILogger<AuthService> logger) : IAuthService
{
    // Rate limiting simple en memoria (IP → intentos fallidos)
    private static readonly Dictionary<string, (int intentos, DateTime hasta)> _intentosFallidos = [];
    private const int MaxIntentos = 5;
    private static readonly TimeSpan BloqueoTiempo = TimeSpan.FromMinutes(15);

    public async Task<(bool exito, string? token, string? error)> LoginAsync(LoginVM model)
    {
        if (EstaBloquedado(model.IpAddress))
            return (false, null, "Demasiados intentos fallidos. Intente de nuevo en 15 minutos.");

        var usuario = await db.Usuarios
            .FirstOrDefaultAsync(u => u.Email == model.Email.ToLower() && u.Activo);

        if (usuario == null || !PasswordHelper.Verify(model.Password, usuario.PasswordHash))
        {
            RegistrarIntentoFallido(model.IpAddress);
            return (false, null, "Credenciales incorrectas.");
        }

        LimpiarIntentosFallidos(model.IpAddress);

        usuario.UltimoAcceso = DateTime.UtcNow;
        await db.SaveChangesAsync();

        var token = tokenService.GenerarToken(usuario);
        return (true, token, null);
    }

    public async Task<(bool exito, string? error, bool emailEnviado)> RegistrarPadreAsync(RegistroPadreVM model, string baseUrl)
    {
        if (await EmailExisteAsync(model.Email))
            return (false, "El correo electrónico ya está registrado.", false);

        var usuario = new Usuario
        {
            Nombre    = model.Nombre.Trim(),
            Apellido  = model.Apellido.Trim(),
            Email     = model.Email.ToLower().Trim(),
            PasswordHash = PasswordHelper.Hash(model.Password),
            Rol       = RolUsuario.Padre,
            Activo    = true,
            FechaCreacion = DateTime.UtcNow
        };

        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();

        var tokenVerificacion = Guid.NewGuid().ToString("N");

        var padre = new Padre
        {
            UsuarioId          = usuario.Id,
            Telefono           = model.Telefono.Trim(),
            Direccion          = model.Direccion?.Trim(),
            EstadoVerificacion = EstadoVerificacionPadre.Pendiente,
            TokenVerificacion  = tokenVerificacion,
            TokenExpiracion    = DateTime.UtcNow.AddHours(24)
        };

        db.Padres.Add(padre);
        await db.SaveChangesAsync();

        // Intentar enviar correo de verificación e indicar si fue enviado exitosamente
        var emailEnviado = await EnviarEmailVerificacionAsync(usuario.Email, usuario.Nombre, tokenVerificacion, baseUrl);

        return (true, null, emailEnviado);
    }

    /// <summary>
    /// Genera un nuevo token de verificación y reenvía el correo al padre.
    /// Solo aplica si el estado es Pendiente; devuelve error si ya fue verificado.
    /// </summary>
    public async Task<(bool exito, string? error)> ReenviarVerificacionEmailAsync(int padreId, string baseUrl)
    {
        var padre = await db.Padres
            .Include(p => p.Usuario)
            .FirstOrDefaultAsync(p => p.Id == padreId);

        if (padre is null)
            return (false, "Padre no encontrado.");

        if (padre.EstadoVerificacion >= EstadoVerificacionPadre.EmailVerificado)
            return (false, "El correo ya fue verificado.");

        // Generar nuevo token con 24h de expiración
        padre.TokenVerificacion = Guid.NewGuid().ToString("N");
        padre.TokenExpiracion   = DateTime.UtcNow.AddHours(24);
        await db.SaveChangesAsync();

        await EnviarEmailVerificacionAsync(
            padre.Usuario.Email,
            padre.Usuario.Nombre,
            padre.TokenVerificacion,
            baseUrl);

        return (true, null);
    }

    /// <summary>
    /// Valida el token de verificación de email y cambia el estado del padre a EmailVerificado.
    /// Devuelve error si el token no existe, ya fue usado, o expiró.
    /// </summary>
    public async Task<(bool exito, string? error)> VerificarEmailAsync(string token)
    {
        var padre = await db.Padres
            .FirstOrDefaultAsync(p => p.TokenVerificacion == token);

        if (padre is null)
            return (false, "El enlace de verificación no es válido.");

        if (padre.EstadoVerificacion >= EstadoVerificacionPadre.EmailVerificado)
            return (false, "Este correo ya fue verificado anteriormente.");

        if (padre.TokenExpiracion < DateTime.UtcNow)
            return (false, "El enlace de verificación ha expirado. Solicite uno nuevo al administrador.");

        padre.EstadoVerificacion = EstadoVerificacionPadre.EmailVerificado;
        padre.TokenVerificacion  = null;
        padre.TokenExpiracion    = null;

        await db.SaveChangesAsync();
        return (true, null);
    }

    /// <summary>
    /// Genera un token de reset de contraseña (válido 1 hora) y envía el enlace al correo del usuario.
    /// Si el SMTP no está configurado, devuelve error descriptivo.
    /// </summary>
    public async Task<(bool exito, string? error)> EnviarResetPasswordAsync(
        int usuarioId, string email, string nombre, string baseUrl)
    {
        var usuario = await db.Usuarios.FindAsync(usuarioId);
        if (usuario is null)
            return (false, "Usuario no encontrado.");

        var token = Guid.NewGuid().ToString("N");
        usuario.TokenResetPassword  = token;
        usuario.TokenResetExpiracion = DateTime.UtcNow.AddHours(1);
        await db.SaveChangesAsync();

        try
        {
            var enlace = $"{baseUrl}/cambiar-contrasena?token={token}";
            var cuerpo =
                $"Hola {nombre},\n\n" +
                $"El administrador del sistema Creceré ha iniciado un restablecimiento de contraseña para su cuenta.\n\n" +
                $"Haga click en el siguiente enlace para establecer una nueva contraseña:\n\n" +
                $"{enlace}\n\n" +
                $"Este enlace expira en 1 hora.\n\n" +
                $"Si usted no solicitó este cambio, puede ignorar este mensaje.";

            await emailChannel.EnviarVerificacionAsync(email, nombre, "Restablecer contraseña — Creceré", cuerpo);
            return (true, null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No se pudo enviar el correo de reset a {Email}", email);
            return (false, "No se pudo enviar el correo. Verifique la configuración SMTP.");
        }
    }

    /// <summary>
    /// Valida el token de reset y aplica la nueva contraseña.
    /// Limpia el token tras el uso exitoso.
    /// </summary>
    public async Task<(bool exito, string? error)> ResetPasswordAsync(string token, string nuevaPassword)
    {
        var usuario = await db.Usuarios
            .FirstOrDefaultAsync(u => u.TokenResetPassword == token);

        if (usuario is null)
            return (false, "El enlace no es válido o ya fue utilizado.");

        if (usuario.TokenResetExpiracion < DateTime.UtcNow)
            return (false, "El enlace ha expirado. Solicite uno nuevo al administrador.");

        usuario.PasswordHash         = PasswordHelper.Hash(nuevaPassword);
        usuario.TokenResetPassword   = null;
        usuario.TokenResetExpiracion = null;
        await db.SaveChangesAsync();

        return (true, null);
    }

    public async Task<Usuario?> ObtenerUsuarioPorIdAsync(int id) =>
        await db.Usuarios.FirstOrDefaultAsync(u => u.Id == id && u.Activo);

    public async Task CambiarPasswordAsync(int usuarioId, string nuevaPassword)
    {
        var usuario = await db.Usuarios.FindAsync(usuarioId)
            ?? throw new InvalidOperationException("Usuario no encontrado");

        usuario.PasswordHash = PasswordHelper.Hash(nuevaPassword);
        await db.SaveChangesAsync();
    }

    public async Task<bool> EmailExisteAsync(string email) =>
        await db.Usuarios.AnyAsync(u => u.Email == email.ToLower());

    /// <summary>
    /// Envía el correo de verificación al padre recién registrado.
    /// Retorna true si el correo fue enviado, false si el SMTP no está configurado o falló el envío.
    /// No lanza excepciones — el registro siempre es exitoso aunque el email falle.
    /// </summary>
    private async Task<bool> EnviarEmailVerificacionAsync(
        string email, string nombre, string token, string baseUrl)
    {
        try
        {
            var enlace = $"{baseUrl}/api/auth/verificar-email?token={token}";

            // Plantilla inline — no depende de PlantillaNotificacion en BD
            var cuerpo =
                $"Hola {nombre},\n\n" +
                $"Gracias por registrarse en Creceré. Para verificar su correo electrónico haga click en el siguiente enlace:\n\n" +
                $"{enlace}\n\n" +
                $"Este enlace expira en 24 horas.\n\n" +
                $"Si usted no creó esta cuenta, ignore este mensaje.";

            // EnviarVerificacionAsync retorna false si el SMTP no está configurado
            return await emailChannel.EnviarVerificacionAsync(email, nombre, "Verifique su correo — Creceré", cuerpo);
        }
        catch (Exception ex)
        {
            // El registro fue exitoso aunque el correo falle — el admin puede verificar manualmente
            logger.LogWarning(ex, "No se pudo enviar el correo de verificación a {Email}", email);
            return false;
        }
    }

    private static bool EstaBloquedado(string? ip)
    {
        if (ip == null) return false;
        if (!_intentosFallidos.TryGetValue(ip, out var info)) return false;
        if (DateTime.UtcNow > info.hasta)
        {
            _intentosFallidos.Remove(ip);
            return false;
        }
        return info.intentos >= MaxIntentos;
    }

    private static void RegistrarIntentoFallido(string? ip)
    {
        if (ip == null) return;
        if (_intentosFallidos.TryGetValue(ip, out var info))
            _intentosFallidos[ip] = (info.intentos + 1, DateTime.UtcNow.Add(BloqueoTiempo));
        else
            _intentosFallidos[ip] = (1, DateTime.UtcNow.Add(BloqueoTiempo));
    }

    private static void LimpiarIntentosFallidos(string? ip)
    {
        if (ip != null) _intentosFallidos.Remove(ip);
    }
}
