using Pos.Domain.Catalog;

namespace Pos.Application.Ports;

// Puerto de salida: lectura del catálogo de productos del ERP.
public interface ICatalogGateway
{
    // Busca productos por nombre y/o código y devuelve la página pedida.
    Task<PagedList<CatalogProduct>> SearchProductsAsync(string? name, string? code, PageRequest page, CancellationToken ct);
    // Obtiene productos por sus ids (precios e impuestos reales de Odoo).
    Task<IReadOnlyList<CatalogProduct>> GetProductsAsync(IReadOnlyCollection<int> productIds, CancellationToken ct);
}
