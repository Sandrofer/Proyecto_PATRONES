using Pos.Domain.Sales;

namespace Pos.Application.Ports;

// Todo lo necesario para registrar una venta en Odoo: la venta, sus totales,
// la sesión, el método de pago, quién cobra y el efectivo recibido.
public sealed record OrderSubmission(
    Sale Sale,
    SaleTotals Totals,
    PosSession Session,
    PaymentMethod PaymentMethod,
    string OperatorName,
    int? OperatorUserId,
    CashTender? Cash = null);
