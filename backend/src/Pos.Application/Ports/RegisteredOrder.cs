namespace Pos.Application.Ports;

// Orden confirmada por Odoo: su id, nombre (comprobante), estado, total y vuelto.
public sealed record RegisteredOrder(int Id, string Name, string State, decimal AmountTotal, decimal AmountReturn = 0);
