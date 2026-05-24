using System.Text;
using System.Xml;
using GuarderiaWeb.Models;

namespace GuarderiaWeb.Helpers;

/// <summary>
/// Genera el XML e-CF compatible con el formato de la DGII (República Dominicana).
/// Opera sobre el FacturaSnapshot — no requiere acceso a la BD.
/// </summary>
public interface IGeneradorXML
{
    /// <summary>
    /// Valida que el snapshot tenga todos los campos requeridos por la DGII.
    /// Retorna lista de errores; lista vacía significa datos completos.
    /// </summary>
    List<string> ValidarDatos(FacturaSnapshot snapshot);

    /// <summary>
    /// Genera el XML e-CF en memoria y lo retorna como bytes UTF-8.
    /// Incluye el código de seguridad provisto por la DGII.
    /// </summary>
    byte[] GenerarEcf(FacturaSnapshot snapshot, string codigoSeguridad);
}

public class GeneradorXML : IGeneradorXML
{
    /// <summary>
    /// Valida que ningún campo obligatorio para la DGII esté vacío o nulo.
    /// </summary>
    public List<string> ValidarDatos(FacturaSnapshot snapshot)
    {
        var errores = new List<string>();

        // Emisor (guardería)
        if (string.IsNullOrWhiteSpace(snapshot.Guarderia.RNC))
            errores.Add("Falta el RNC de la guardería (Configuración → Parámetros → Guarderia.RNC).");

        if (string.IsNullOrWhiteSpace(snapshot.Guarderia.Nombre))
            errores.Add("Falta el nombre de la guardería (Configuración → Parámetros → Guarderia.Nombre).");

        if (string.IsNullOrWhiteSpace(snapshot.Guarderia.Direccion))
            errores.Add("Falta la dirección de la guardería (Configuración → Parámetros → Guarderia.Direccion).");

        // Receptor (padre)
        if (string.IsNullOrWhiteSpace(snapshot.Padre.RncCedula))
            errores.Add("El padre no tiene RNC/Cédula registrado en sus datos fiscales.");

        if (string.IsNullOrWhiteSpace(snapshot.Padre.NombreCompleto))
            errores.Add("El padre no tiene nombre registrado.");

        // Comprobante
        if (string.IsNullOrWhiteSpace(snapshot.NumeroComprobante))
            errores.Add("Falta el número de comprobante (NCF).");

        if (string.IsNullOrWhiteSpace(snapshot.TipoComprobante))
            errores.Add("Falta el tipo de comprobante fiscal.");

        // Detalles
        if (snapshot.Detalles.Count == 0)
            errores.Add("La factura no tiene líneas de detalle.");

        foreach (var d in snapshot.Detalles.Where(d => string.IsNullOrWhiteSpace(d.Descripcion)))
            errores.Add("Hay una línea de detalle sin descripción.");

        // Montos
        if (snapshot.Total <= 0)
            errores.Add("El total de la factura debe ser mayor que cero.");

        return errores;
    }

    /// <summary>
    /// Construye el XML e-CF según el esquema de la DGII RD.
    /// Formato basado en el Manual de Estándares e-CF versión 1.0 de la DGII.
    /// </summary>
    public byte[] GenerarEcf(FacturaSnapshot snapshot, string codigoSeguridad)
    {
        using var ms = new MemoryStream();
        var settings = new XmlWriterSettings
        {
            Indent          = true,
            Encoding        = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            OmitXmlDeclaration = false
        };

        using var writer = XmlWriter.Create(ms, settings);

        writer.WriteStartDocument();
        writer.WriteStartElement("DGII_CF");
        writer.WriteAttributeString("version", "1.0");

        // ── ECF ──────────────────────────────────────────────────────────────
        writer.WriteStartElement("ECF");

        // ── Encabezado ───────────────────────────────────────────────────────
        writer.WriteStartElement("Encabezado");

        writer.WriteStartElement("IdDoc");
        writer.WriteElementString("TipoeCF",                    ExtraerTipoEcf(snapshot.NumeroComprobante));
        writer.WriteElementString("eNCF",                       snapshot.NumeroComprobante);
        writer.WriteElementString("FechaVencimientoSecuencia",  snapshot.FechaVencimiento.ToString("MM-dd-yyyy"));
        writer.WriteElementString("IndicadorMontoGravado",      "1"); // 1 = monto gravado con ITBIS
        writer.WriteElementString("TipoIngresos",               "01"); // 01 = Ingresos por operaciones
        writer.WriteElementString("TipoPago",                   "2"); // 2 = Crédito
        writer.WriteElementString("FechaLimitePago",            snapshot.FechaVencimiento.ToString("MM-dd-yyyy"));
        writer.WriteElementString("TotalPaginas",               "1");
        writer.WriteEndElement(); // IdDoc

        writer.WriteStartElement("Emisor");
        writer.WriteElementString("RNCEmisor",          LimpiarRnc(snapshot.Guarderia.RNC));
        writer.WriteElementString("RazonSocialEmisor",  snapshot.Guarderia.Nombre);
        writer.WriteElementString("DireccionEmisor",    snapshot.Guarderia.Direccion);
        writer.WriteElementString("FechaEmision",       snapshot.FechaEmision.ToString("MM-dd-yyyy"));
        writer.WriteEndElement(); // Emisor

        writer.WriteStartElement("Comprador");
        writer.WriteElementString("RNCComprador",           LimpiarRnc(snapshot.Padre.RncCedula));
        writer.WriteElementString("RazonSocialComprador",   !string.IsNullOrWhiteSpace(snapshot.Padre.RazonSocial)
                                                                ? snapshot.Padre.RazonSocial
                                                                : snapshot.Padre.NombreCompleto);
        if (!string.IsNullOrWhiteSpace(snapshot.Padre.Direccion))
            writer.WriteElementString("DireccionComprador", snapshot.Padre.Direccion);
        if (!string.IsNullOrWhiteSpace(snapshot.Padre.CorreoFacturacion))
            writer.WriteElementString("CorreoComprador",    snapshot.Padre.CorreoFacturacion);
        writer.WriteEndElement(); // Comprador

        writer.WriteStartElement("Totales");
        writer.WriteElementString("MontoGravadoTotal",  snapshot.Subtotal.ToString("F2"));
        writer.WriteElementString("MontoGravadoI1",     snapshot.Subtotal.ToString("F2"));
        writer.WriteElementString("MontoExento",        "0.00");
        writer.WriteElementString("ITBIS1",             snapshot.PorcentajeItbis.ToString("0"));
        writer.WriteElementString("TotalITBIS1",        snapshot.Itbis.ToString("F2"));
        writer.WriteElementString("TotalITBIS",         snapshot.Itbis.ToString("F2"));
        writer.WriteElementString("MontoTotal",         snapshot.Total.ToString("F2"));
        writer.WriteEndElement(); // Totales

        writer.WriteEndElement(); // Encabezado

        // ── Ítems ────────────────────────────────────────────────────────────
        writer.WriteStartElement("DetallesItems");
        int linea = 1;
        foreach (var d in snapshot.Detalles)
        {
            writer.WriteStartElement("Item");
            writer.WriteElementString("NumeroLinea",             linea.ToString());
            writer.WriteElementString("IndicadorBienoServicio",  "2"); // 2 = Servicio
            writer.WriteElementString("NombreBienServicio",      d.Descripcion);
            writer.WriteElementString("CantidadItem",            d.Cantidad.ToString("F2"));
            writer.WriteElementString("PrecioUnitarioItem",      d.PrecioUnitario.ToString("F2"));
            writer.WriteElementString("DescuentoMonto",          "0.00");

            writer.WriteStartElement("TablaSubcalculosItem");
            writer.WriteStartElement("SubcalculoItem");
            writer.WriteElementString("TipoSubcalculo",   "2"); // 2 = ITBIS
            writer.WriteElementString("IndicadorITBIS",   "1"); // 1 = Gravado al 18%
            writer.WriteEndElement(); // SubcalculoItem
            writer.WriteEndElement(); // TablaSubcalculosItem

            writer.WriteElementString("MontoItem", d.Subtotal.ToString("F2"));
            writer.WriteEndElement(); // Item
            linea++;
        }
        writer.WriteEndElement(); // DetallesItems

        // ── Paginación ───────────────────────────────────────────────────────
        writer.WriteStartElement("Paginacion");
        writer.WriteStartElement("Pagina");
        writer.WriteElementString("PaginaNo",                        "1");
        writer.WriteElementString("NoLineaDesde",                    "1");
        writer.WriteElementString("NoLineaHasta",                    (linea - 1).ToString());
        writer.WriteElementString("SubtotalMontoGravadoPagina",      snapshot.Subtotal.ToString("F2"));
        writer.WriteElementString("SubtotalMontoExentoPagina",       "0.00");
        writer.WriteElementString("SubtotalITBISPagina",             snapshot.Itbis.ToString("F2"));
        writer.WriteElementString("SubtotalMontoTotalPagina",        snapshot.Total.ToString("F2"));
        writer.WriteEndElement(); // Pagina
        writer.WriteEndElement(); // Paginacion

        // ── Código de seguridad ──────────────────────────────────────────────
        writer.WriteStartElement("CodigoSeguridadeCF");
        writer.WriteElementString("CodigoSeguridad", codigoSeguridad);
        writer.WriteEndElement(); // CodigoSeguridadeCF

        writer.WriteEndElement(); // ECF
        writer.WriteEndElement(); // DGII_CF
        writer.WriteEndDocument();
        writer.Flush();

        return ms.ToArray();
    }

    // ── Helpers privados ──────────────────────────────────────────────────────

    /// <summary>
    /// Extrae los dos dígitos numéricos del tipo de comprobante desde el NCF.
    /// Ej: "E3100000001" → "31", "B0100000001" → "01"
    /// </summary>
    private static string ExtraerTipoEcf(string ncf)
    {
        if (ncf.Length >= 3 && char.IsLetter(ncf[0]))
            return ncf.Substring(1, 2);
        return "31"; // default: Factura de Crédito Fiscal
    }

    /// <summary>Elimina guiones y espacios del RNC/Cédula para la DGII.</summary>
    private static string LimpiarRnc(string rnc) =>
        rnc.Replace("-", "").Replace(" ", "").Trim();
}
