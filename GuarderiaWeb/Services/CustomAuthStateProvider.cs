using Microsoft.AspNetCore.Components.Authorization;
using System.Security.Claims;

namespace GuarderiaWeb.Services;

public class CustomAuthStateProvider(
    IHttpContextAccessor httpContextAccessor,
    ITokenService tokenService) : AuthenticationStateProvider
{
    private static readonly AuthenticationState Anonimo =
        new(new ClaimsPrincipal(new ClaimsIdentity()));

    public override Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var context = httpContextAccessor.HttpContext;
        if (context == null)
            return Task.FromResult(Anonimo);

        var token = context.Request.Cookies["auth_token"];
        if (string.IsNullOrEmpty(token))
            return Task.FromResult(Anonimo);

        var principal = tokenService.ValidarToken(token);
        if (principal == null)
            return Task.FromResult(Anonimo);

        // Renovar cookie si queda menos de 1h de vida
        var expClaim = principal.FindFirst("exp")?.Value;
        if (expClaim != null && long.TryParse(expClaim, out var expUnix))
        {
            var expDate = DateTimeOffset.FromUnixTimeSeconds(expUnix).UtcDateTime;
            if (expDate - DateTime.UtcNow < TimeSpan.FromHours(1))
            {
                // El AuthService renueva en el siguiente login; aquí solo notificamos
                // La renovación real se hace en el controlador de auth
            }
        }

        return Task.FromResult(new AuthenticationState(principal));
    }

    public void NotificarCambioEstado() =>
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
}
