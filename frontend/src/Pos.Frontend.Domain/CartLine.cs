namespace Pos.Frontend.Domain;

// Una línea del carrito: un producto y su cantidad.
public sealed record CartLine(CartProduct Product, decimal Quantity)
{
    // Subtotal de la línea con IVA, sin descuento.
    public decimal Subtotal => Taxes(Product, Product.UnitPrice * Quantity).Total;

    // Calcula subtotal sin IVA, IVA y total de un monto; si el IVA ya viene incluido en el precio, lo separa.
    internal static (decimal Untaxed, decimal Tax, decimal Total) Taxes(CartProduct product, decimal amount)
    {
        decimal untaxed = product.TaxIncluded ? amount / (1 + product.TaxPercent / 100m) : amount;
        decimal tax = Math.Round(untaxed * product.TaxPercent / 100m, 2, MidpointRounding.AwayFromZero);
        untaxed = Math.Round(untaxed, 2, MidpointRounding.AwayFromZero);
        return (untaxed, tax, untaxed + tax);
    }
}
