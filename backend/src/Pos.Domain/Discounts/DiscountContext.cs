namespace Pos.Domain.Discounts;

// Datos con los que una política decide: monto antes de descuento, porcentaje pedido y si hay cliente identificado.
public sealed record DiscountContext(decimal AmountBeforeDiscount, decimal? RequestedPercent,
    bool HasIdentifiedCustomer = false);
