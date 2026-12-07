namespace Pos.Shared;

// Respuesta de registrar una venta: resultado, mensaje y datos de la orden de Odoo.
public sealed record SaleRegistrationDto(
    SaleRegistrationOutcome Outcome,
    string Message,
    int? OrderId,
    string? OrderName,
    string? State,
    decimal? AmountTotal,
    // Vuelto entregado al cliente, tal como lo guarda Odoo.
    decimal? Change = null);
