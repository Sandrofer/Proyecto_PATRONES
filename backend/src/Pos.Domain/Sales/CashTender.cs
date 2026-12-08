namespace Pos.Domain.Sales;

// Efectivo entregado por el cliente y el vuelto devuelto (RF-11, pago en
// efectivo). Objeto de valor: solo puede existir con importes válidos.
public sealed record CashTender
{
    // Una venta de mostrador nunca devuelve más de un billete de $100 de vuelto; un
    // monto mayor casi siempre es un error de digitación (p. ej. 500 en vez de 5.00).
    public const decimal MaxChange = 100m;
    public const decimal MaxChangeWithoutCustomer = 20m;

    // Total que debe pagar el cliente.
    public decimal AmountDue { get; }
    // Efectivo que entregó el cliente.
    public decimal AmountTendered { get; }
    // Vuelto: lo entregado menos lo que se debe.
    public decimal Change => AmountTendered - AmountDue;

    CashTender(decimal due, decimal tendered)
    {
        AmountDue = due;
        AmountTendered = tendered;
    }

    // tendered null = el cliente pagó el monto exacto.
    public static CashTender Create(decimal amountDue, decimal? tendered, bool hasIdentifiedCustomer=true)
    {
        if (amountDue < 0)
            throw new DomainException("El total a cobrar no puede ser negativo.");
        if (tendered is not decimal amount)
            return new CashTender(amountDue, amountDue);
        if (amount <= 0)
            throw new DomainException("El efectivo recibido debe ser mayor que cero.");
        if (decimal.Round(amount, 2) != amount)
            throw new DomainException("El efectivo recibido admite como máximo 2 decimales (centavos).");
        if (amount < amountDue)
            throw new DomainException($"El efectivo recibido ($ {amount:N2}) no cubre el total ($ {amountDue:N2}).");
        if (amount - amountDue > MaxChange)
            throw new DomainException($"El vuelto no puede superar $ {MaxChange:N2}: revise el efectivo recibido.");
        if(!hasIdentifiedCustomer && amount - amountDue > MaxChangeWithoutCustomer)
            throw new DomainException($"Para un vuelto mayor a {MaxChangeWithoutCustomer:N2}: debe identificar al cliente.");
        return new CashTender(amountDue, amount);
    }
}
