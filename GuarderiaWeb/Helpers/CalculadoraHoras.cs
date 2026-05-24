namespace GuarderiaWeb.Helpers;

public static class CalculadoraHoras
{
    /// <summary>
    /// Calcula los minutos extra que exceden la tanda, descontando el margen de gracia.
    /// </summary>
    public static int CalcularMinutosExtra(TimeOnly horaSalida, TimeOnly finTanda, int minutosGracia)
    {
        var minutosExcedidos = (horaSalida - finTanda).TotalMinutes;

        if (minutosExcedidos <= minutosGracia)
            return 0;

        return (int)Math.Ceiling(minutosExcedidos - minutosGracia);
    }

    /// <summary>
    /// Calcula el costo de horas extra. Se cobra por cada bloque de 30 min o fracción.
    /// </summary>
    public static decimal CalcularCostoExtra(int minutosExtra, decimal costoPor30Min)
    {
        if (minutosExtra <= 0) return 0;

        var bloques = Math.Ceiling(minutosExtra / 30.0);
        return (decimal)bloques * costoPor30Min;
    }

    /// <summary>
    /// Calcula edad en meses completos desde la fecha de nacimiento.
    /// </summary>
    public static int EdadEnMeses(DateOnly fechaNacimiento)
    {
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var meses = (hoy.Year - fechaNacimiento.Year) * 12 + hoy.Month - fechaNacimiento.Month;
        if (hoy.Day < fechaNacimiento.Day) meses--;
        return Math.Max(0, meses);
    }

    /// <summary>
    /// Cuenta días hábiles (lunes a viernes) en un rango de fechas.
    /// </summary>
    public static int ContarDiasHabiles(DateOnly inicio, DateOnly fin)
    {
        var count = 0;
        var fecha = inicio;
        while (fecha <= fin)
        {
            if (fecha.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday)
                count++;
            fecha = fecha.AddDays(1);
        }
        return count;
    }
}
