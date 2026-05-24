using System.Text.RegularExpressions;

namespace GuarderiaWeb.Services.Validadores;

public static partial class ValidadorRNC
{
    // RNC dominicano: 9 dígitos (empresa) o cédula: 11 dígitos (persona)
    [GeneratedRegex(@"^\d{9}$")]
    private static partial Regex RegexRNC();

    [GeneratedRegex(@"^\d{11}$")]
    private static partial Regex RegexCedula();

    public static bool EsRNCValido(string valor)
    {
        var limpio = LimpiarFormato(valor);
        return RegexRNC().IsMatch(limpio);
    }

    public static bool EsCedulaValida(string valor)
    {
        var limpio = LimpiarFormato(valor);
        return RegexCedula().IsMatch(limpio) && ValidarDigitoVerificador(limpio);
    }

    public static bool EsValido(string valor) =>
        EsRNCValido(valor) || EsCedulaValida(valor);

    public static string FormatearRNC(string valor)
    {
        var limpio = LimpiarFormato(valor);
        return limpio.Length == 9
            ? $"{limpio[..3]}-{limpio[3..8]}-{limpio[8]}"
            : limpio;
    }

    public static string FormatearCedula(string valor)
    {
        var limpio = LimpiarFormato(valor);
        return limpio.Length == 11
            ? $"{limpio[..3]}-{limpio[3..10]}-{limpio[10]}"
            : limpio;
    }

    private static string LimpiarFormato(string valor) =>
        Regex.Replace(valor ?? string.Empty, @"[^0-9]", "");

    // Algoritmo Módulo 10 para cédula dominicana
    private static bool ValidarDigitoVerificador(string cedula)
    {
        if (cedula.Length != 11) return false;

        int[] pesos = [1, 2, 1, 2, 1, 2, 1, 2, 1, 2];
        int suma = 0;

        for (int i = 0; i < 10; i++)
        {
            int producto = int.Parse(cedula[i].ToString()) * pesos[i];
            suma += producto > 9 ? producto - 9 : producto;
        }

        int digitoEsperado = (10 - (suma % 10)) % 10;
        return int.Parse(cedula[10].ToString()) == digitoEsperado;
    }
}
