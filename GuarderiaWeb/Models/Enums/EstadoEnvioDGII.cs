namespace GuarderiaWeb.Models.Enums;

public enum EstadoEnvioDGII
{
    /// <summary>Aún no se ha intentado el envío.</summary>
    Pendiente,

    /// <summary>XML enviado y aceptado por la DGII.</summary>
    Enviado,

    /// <summary>Error al obtener código de seguridad o al enviar el XML.</summary>
    Error,

    /// <summary>Factura anulada — no aplica envío a la DGII.</summary>
    NoAplica
}
