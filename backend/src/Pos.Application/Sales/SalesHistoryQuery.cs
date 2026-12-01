namespace Pos.Application.Sales;

// Parámetros de consulta del historial tal como los pide el cajero.
public sealed record SalesHistoryQuery(int? Page = null, string? Receipt = null, string? Customer = null, string? Cashier = null);
