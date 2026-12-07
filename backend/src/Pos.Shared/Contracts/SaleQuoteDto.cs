namespace Pos.Shared;

// Cotización: totales oficiales calculados por el servidor.
public sealed record SaleQuoteDto(
    IReadOnlyList<SaleLineQuoteDto> Lines,
    decimal DiscountPercent,
    decimal AmountUntaxed,
    decimal AmountTax,
    decimal AmountTotal);
