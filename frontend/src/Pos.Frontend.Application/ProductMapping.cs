using Pos.Frontend.Domain;
using Pos.Shared;

namespace Pos.Frontend.Application;

// Convierte el producto que llega de la API en el producto que usa el carrito.
public static class ProductMapping
{
    public static CartProduct ToCartProduct(this ProductDto p) =>
        new(p.Id, p.Name, p.Code, p.UnitPrice, p.TaxPercent, p.TaxIncludedInPrice, p.QuantityAvailable);
}
