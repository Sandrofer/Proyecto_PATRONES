namespace Pos.Frontend.Web;

// Ayudas de presentación (solo formato, sin reglas de negocio).
public static class Ui
{
    // Formatea un monto como dinero: "$ 1,234.50"; un valor nulo se muestra como "—".
    public static string Money(decimal value) => "$ " + value.ToString("N2");
    public static string Money(decimal? value) => value is null ? "—" : Money(value.Value);
    // Formatea una cantidad sin ceros innecesarios (2 en lugar de 2.00).
    public static string Qty(decimal value) => value.ToString("0.##");

    // Traduce el estado de Odoo a un texto en español.
    public static string StatusLabel(string? state) => state switch
    {
        "paid" => "Pagada",
        "done" => "Cerrada",
        "invoiced" => "Facturada",
        "draft" => "Borrador",
        "cancel" => "Anulada",
        _ => state ?? "—"
    };

    // Clase de color de la etiqueta según el estado: verde, rojo o neutro.
    public static string StatusClass(string? state) => state switch
    {
        "paid" or "done" or "invoiced" => "ok",
        "cancel" => "error",
        _ => "neutral"
    };

    // Iniciales del nombre (las dos primeras palabras) para el avatar.
    public static string Initials(string name) =>
        string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0])));
}
