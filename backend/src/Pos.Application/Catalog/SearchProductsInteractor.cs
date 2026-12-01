using Pos.Application.Ports;
using Pos.Domain.Catalog;
using Pos.Shared;

namespace Pos.Application.Catalog;

// Busca productos en Odoo por nombre y/o código, validando antes los textos.
public sealed class SearchProductsInteractor(ICatalogGateway catalog) : ISearchProductsInputPort
{
    // Productos por página del catálogo.
    public const int PageSize = 20;

    public async Task<PagedResultDto<ProductDto>> HandleAsync(string? name, string? code, int? page, CancellationToken ct)
    {
        string? nameTerm = name?.Trim();
        string? codeTerm = code?.Trim();
        // Se validan los caracteres y la longitud de cada filtro.
        if (InputRules.ValidateSearch(nameTerm) is string nameError)
            throw ValidationException.For("name", nameError);
        if (InputRules.ValidateProductCode(codeTerm) is string codeError)
            throw ValidationException.For("code", codeError);

        // Un filtro vacío se trata como "sin filtro" (null).
        var request = PageRequest.Of(page, PageSize);
        var products = await catalog.SearchProductsAsync(
            string.IsNullOrEmpty(nameTerm) ? null : nameTerm,
            string.IsNullOrEmpty(codeTerm) ? null : codeTerm, request, ct);
        return new PagedResultDto<ProductDto>(
            products.Items.Where(p => p.AvailableInPos).Select(ToDto).ToList(),
            request.Number, request.Size, products.TotalCount);
    }

    // Convierte el producto del dominio en el DTO que ve el navegador (imagen como data URL).
    static ProductDto ToDto(CatalogProduct p) =>
        new(p.Id, p.Name, p.Code, p.UnitPrice, p.Taxes.TotalPercent, p.Taxes.PriceIncluded, p.QuantityAvailable,
            p.ImageBase64 is null ? null : $"data:image/png;base64,{p.ImageBase64}");
}
