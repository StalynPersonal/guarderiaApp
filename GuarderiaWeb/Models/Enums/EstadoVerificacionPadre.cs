namespace GuarderiaWeb.Models.Enums;

public enum EstadoVerificacionPadre
{
    /// <summary>Recién registrado — no ha verificado el correo electrónico.</summary>
    Pendiente = 1,

    /// <summary>Verificó el correo — espera aprobación del administrador.</summary>
    EmailVerificado = 2,

    /// <summary>Aprobado por el administrador — acceso completo.</summary>
    Verificado = 3
}
