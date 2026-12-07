namespace Pos.Shared;

// Detalle completo de una venta: cabecera, cliente, importes, líneas, pagos y datos de la compañía.
public sealed record SaleDetailDto(
    int Id,
    string Name,
    DateTime DateOrderUtc,
    string State,
    string? SessionName,
    string? CashierName,
    string? CustomerName,
    string? CustomerIdentification,
    decimal AmountTax,
    decimal AmountTotal,
    decimal AmountPaid,
    IReadOnlyList<SaleDetailLineDto> Lines,
    IReadOnlyList<SalePaymentDto> Payments,
    decimal AmountReturn = 0,
    CompanyDto? Company = null);
