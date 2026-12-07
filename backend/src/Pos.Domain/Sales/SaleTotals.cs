using Pos.Domain.Catalog;
using Pos.Domain.Customers;
using Pos.Domain.Discounts;

namespace Pos.Domain.Sales;

// Resultado del cálculo de una venta: detalle por línea, subtotal sin IVA, IVA y total.
public sealed record SaleTotals(
    IReadOnlyList<SaleLineAmounts> Lines,
    decimal AmountUntaxed,
    decimal AmountTax,
    decimal AmountTotal);
