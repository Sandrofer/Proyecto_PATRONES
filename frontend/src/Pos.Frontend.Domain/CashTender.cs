namespace Pos.Frontend.Domain;

// Misma regla que el CashTender de la API (RF-11, pago en efectivo): el navegador lo usa
// para mostrar el vuelto y avisar de inmediato; la API lo comprueba de nuevo.
public static class CashTender
{
    // Vuelto máximo permitido, igual que en la API.
    public const decimal MaxChange = 100m;

    // Billetes que un cliente suele entregar (Ecuador, USD).
    static readonly decimal[] Bills = [1m, 5m, 10m, 20m, 50m, 100m];

    // tendered null = monto exacto. Devuelve un mensaje de error o null.
    public static string? Validate(decimal amountDue, decimal? tendered)
    {
        if (tendered is not decimal amount)
            return null;
        if (amount <= 0)
            return "El efectivo recibido debe ser mayor que cero.";
        if (decimal.Round(amount, 2) != amount)
            return "El efectivo recibido admite como máximo 2 decimales (centavos).";
        if (amount < amountDue)
            return $"El efectivo recibido ($ {amount:N2}) no cubre el total ($ {amountDue:N2}).";
        if (amount - amountDue > MaxChange)
            return $"El vuelto no puede superar $ {MaxChange:N2}: revise el efectivo recibido.";
        return null;
    }

    // Vuelto a devolver: lo recibido menos lo que se debe (0 si es exacto o insuficiente).
    public static decimal Change(decimal amountDue, decimal? tendered) =>
        tendered is decimal amount && amount > amountDue ? amount - amountDue : 0m;

    // Hasta tres billetes que cubren el total, para ingresarlos con un clic.
    public static IReadOnlyList<decimal> SuggestedBills(decimal amountDue) =>
        Bills.Where(b => b > amountDue && b - amountDue <= MaxChange).Take(3).ToList();
}
