namespace Pos.Shared;

// Solicitud de venta o de cotización.
public sealed record SaleRequest(
    IReadOnlyList<SaleLineRequest> Lines,
    string? DiscountPolicyCode,
    decimal? DiscountPercent,
    int PaymentMethodId,
    // null = consumidor final.
    SaleCustomerRequest? Customer = null,
    // Efectivo entregado por el cliente; null = monto exacto (sin vuelto).
    decimal? AmountTendered = null);
