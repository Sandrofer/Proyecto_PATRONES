namespace Pos.Shared;

// Resumen de una venta para el historial.
public sealed record SaleSummaryDto(
    int Id,
    string Name,
    DateTime DateOrderUtc,
    string State,
    decimal AmountTotal,
    string? SessionName,
    string? CashierName,
    string? CustomerName = null);
