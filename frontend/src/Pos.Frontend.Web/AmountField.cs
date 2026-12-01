using System.Globalization;
using Pos.Frontend.Application;

namespace Pos.Frontend.Web;

// Estado de un campo numérico: conserva lo que el cajero escribió, aunque no sea un número,
// para que el campo y el aviso siempre coincidan.
public sealed class AmountField
{
    public string Text { get; private set; } = "";
    public bool IsNotNumber { get; private set; }

    // El cajero escribió: devuelve el número leído, o null si está vacío o no es válido.
    public decimal? Type(string? text)
    {
        Text = text ?? "";
        IsNotNumber = !DecimalInput.TryParse(Text, out decimal? value);
        return value;
    }

    // Muestra un valor puesto por la aplicación (por ejemplo, un billete sugerido).
    public void Show(decimal? value, string? format = null)
    {
        IsNotNumber = false;
        Text = value?.ToString(format, CultureInfo.InvariantCulture) ?? "";
    }

    public void Clear() => Show(null);
}
