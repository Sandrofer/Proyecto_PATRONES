using System.Globalization;

namespace Pos.Frontend.Application;

// Lee los números que escribe el cajero. La coma es separador decimal, nunca de miles
// ("1,5" no es 15).
public static class DecimalInput
{
    // Devuelve false si el texto no es un número. Un texto vacío es válido y da null.
    public static bool TryParse(string? text, out decimal? value)
    {
        value = null;
        string normalized = (text ?? "").Trim().Replace(',', '.');
        if (normalized.Length == 0)
            return true;
        if (!decimal.TryParse(normalized, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal number))
            return false;
        value = number;
        return true;
    }
}
