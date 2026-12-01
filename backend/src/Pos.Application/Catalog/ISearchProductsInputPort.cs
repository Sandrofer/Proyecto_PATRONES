using Pos.Shared;

namespace Pos.Application.Catalog;

// Puerto de entrada: caso de uso "buscar productos".
public interface ISearchProductsInputPort
{
    Task<PagedResultDto<ProductDto>> HandleAsync(string? name, string? code, int? page, CancellationToken ct);
}
