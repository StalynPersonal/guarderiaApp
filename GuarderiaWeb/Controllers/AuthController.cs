using GuarderiaWeb.Models.ViewModels;
using GuarderiaWeb.Services;
using Microsoft.AspNetCore.Mvc;

namespace GuarderiaWeb.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(IAuthService authService, IWebHostEnvironment env) : ControllerBase
{
    // Secure=true solo en producción (HTTPS); en desarrollo funciona sobre HTTP
    private bool EsHttps => !env.IsDevelopment();

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginVM model)
    {
        model.IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var (exito, token, error) = await authService.LoginAsync(model);

        if (!exito)
            return Unauthorized(new { mensaje = error });

        Response.Cookies.Append("auth_token", token!, new CookieOptions
        {
            HttpOnly = true,
            Secure = EsHttps,
            SameSite = SameSiteMode.Strict,
            Expires = DateTimeOffset.UtcNow.AddHours(8)
        });

        return Ok(new { mensaje = "Sesión iniciada" });
    }

    /// <summary>
    /// Cierra la sesión eliminando la cookie JWT y redirige al login.
    /// Es GET para que funcione con NavigateTo (forceLoad) desde Blazor.
    /// </summary>
    /// <summary>
    /// Verifica el email del padre mediante el token recibido por correo.
    /// Redirige a /login con mensaje de éxito, o a /verificar-email con el error.
    /// </summary>
    [HttpGet("verificar-email")]
    public async Task<IActionResult> VerificarEmail([FromQuery] string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return Redirect("/verificar-email?error=token_invalido");

        var (exito, error) = await authService.VerificarEmailAsync(token);

        if (!exito)
        {
            var errorCode = error?.Contains("expirado") == true ? "token_expirado"
                          : error?.Contains("verificado") == true ? "ya_verificado"
                          : "token_invalido";
            return Redirect($"/verificar-email?error={errorCode}");
        }

        return Redirect("/login?verificado=1");
    }

    /// <summary>
    /// Procesa el formulario de nueva contraseña enviado desde /cambiar-contrasena.
    /// </summary>
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordVM model)
    {
        if (string.IsNullOrWhiteSpace(model.Token) || string.IsNullOrWhiteSpace(model.NuevaPassword))
            return BadRequest(new { mensaje = "Datos inválidos." });

        var (exito, error) = await authService.ResetPasswordAsync(model.Token, model.NuevaPassword);

        if (!exito)
            return BadRequest(new { mensaje = error });

        return Ok(new { mensaje = "Contraseña actualizada correctamente." });
    }

    [HttpGet("logout")]
    public IActionResult Logout()
    {
        Response.Cookies.Delete("auth_token", new CookieOptions
        {
            HttpOnly = true,
            Secure = EsHttps,
            SameSite = SameSiteMode.Strict
        });
        return Redirect("/login");
    }

    [HttpPost("registro")]
    public async Task<IActionResult> Registro([FromBody] RegistroPadreVM model)
    {
        if (!ModelState.IsValid)
        {
            var errores = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault() ?? "Datos inválidos.";
            return BadRequest(new { mensaje = errores });
        }

        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        var (exito, error, emailEnviado) = await authService.RegistrarPadreAsync(model, baseUrl);

        if (!exito)
            return BadRequest(new { mensaje = error });

        // Se indica al cliente si el correo fue enviado para mostrar el mensaje correcto
        return Ok(new
        {
            mensaje      = emailEnviado
                ? "Registro exitoso. Revise su correo para verificar su cuenta."
                : "Registro exitoso. El SMTP no está configurado — un administrador verificará su cuenta manualmente.",
            emailEnviado
        });
    }
}
