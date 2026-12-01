namespace Pos.Frontend.Application;

// Búsqueda en el historial: página y filtros (cajero solo aplica a administradores).
public sealed record SalesSearch(int Page = 1, string? Receipt = null, string? Customer = null, string? Cashier = null);
