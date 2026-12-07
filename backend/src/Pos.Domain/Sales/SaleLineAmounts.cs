using Pos.Domain.Catalog;

namespace Pos.Domain.Sales;

// Importes calculados de una línea: precio, descuento, subtotal sin IVA, IVA exacto y subtotal con IVA.
public sealed record SaleLineAmounts(
    int ProductId,
    string ProductName,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountPercent,
    decimal SubtotalWithoutTax,
    decimal ExactTax,
    decimal SubtotalWithTax);
