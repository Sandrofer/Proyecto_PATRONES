namespace Pos.Shared;

// Una línea de la solicitud de venta: solo producto y cantidad (el precio nunca viene del navegador).
public sealed record SaleLineRequest(int ProductId, decimal Quantity);
