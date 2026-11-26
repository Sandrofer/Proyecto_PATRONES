using Pos.Domain.Catalog;

namespace Pos.Domain.Sales;

// Una línea de la venta: un producto y la cantidad que se vende.
public sealed class SaleLine
{
    // Solo el dominio (la venta) puede crear líneas.
    internal SaleLine(CatalogProduct product, decimal quantity)
    {
        Product = product;
        Quantity = quantity;
    }

    public CatalogProduct Product { get; }
    public decimal Quantity { get; }

    // Misma regla que aplica Odoo a una línea del POS: el descuento es un porcentaje
    // del precio unitario y los impuestos se calculan por línea, redondeados a la moneda.
    internal SaleLineAmounts Calculate(decimal discountPercent)
    {
        decimal discountedAmount = Product.UnitPrice * (1 - discountPercent / 100m) * Quantity;
        TaxBreakdown taxes = Product.Taxes.Apply(discountedAmount);

        return new SaleLineAmounts(
            Product.Id,
            Product.Name,
            Quantity,
            Product.UnitPrice,
            discountPercent,
            taxes.Untaxed,
            taxes.ExactTax,
            taxes.Total);
    }
}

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
