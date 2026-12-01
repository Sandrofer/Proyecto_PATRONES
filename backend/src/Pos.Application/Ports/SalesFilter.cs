namespace Pos.Application.Ports;

// Filtros del historial. SellerUserId limita a las ventas de un usuario (null = todos los cajeros).
public sealed record SalesFilter(int? SellerUserId, string? Receipt = null, string? Customer = null, string? Cashier = null);
