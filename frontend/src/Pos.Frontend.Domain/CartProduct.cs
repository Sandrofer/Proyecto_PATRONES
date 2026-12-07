namespace Pos.Frontend.Domain;

// Datos del producto que necesita el carrito. Los precios son los que Odoo informó a través de la API.
// QuantityAvailable: stock informado por Odoo; null = sin control de stock.
public sealed record CartProduct(int Id, string Name, string? Code, decimal UnitPrice, decimal TaxPercent, bool TaxIncluded,
    decimal? QuantityAvailable = null)
{
    // Un producto con stock cero o negativo está agotado.
    public bool IsOutOfStock => QuantityAvailable is <= 0;
}
