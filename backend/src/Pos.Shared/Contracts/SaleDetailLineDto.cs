namespace Pos.Shared;

// Línea del detalle de una venta.
public sealed record SaleDetailLineDto(
    string ProductName,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountPercent,
    decimal SubtotalWithoutTax,
    decimal SubtotalWithTax);
