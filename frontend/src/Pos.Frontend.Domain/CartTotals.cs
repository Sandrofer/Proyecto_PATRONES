namespace Pos.Frontend.Domain;

// Totales del carrito: subtotal sin IVA, IVA y total.
public sealed record CartTotals(decimal Untaxed, decimal Tax, decimal Total);
