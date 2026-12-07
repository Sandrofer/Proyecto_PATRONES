namespace Pos.Shared;

// IsChange = la línea negativa que Odoo guarda por el vuelto devuelto en efectivo.
public sealed record SalePaymentDto(string PaymentMethodName, decimal Amount, bool IsChange = false);
