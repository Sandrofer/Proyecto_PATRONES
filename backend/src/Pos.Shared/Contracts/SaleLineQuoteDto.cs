namespace Pos.Shared;

// Línea de una cotización con sus importes calculados por el servidor.
public sealed record SaleLineQuoteDto(
    int ProductId,
    string ProductName,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountPercent,
    decimal SubtotalWithoutTax,
    decimal SubtotalWithTax);
