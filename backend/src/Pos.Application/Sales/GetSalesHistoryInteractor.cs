using Pos.Application.Ports;
using Pos.Shared;

namespace Pos.Application.Sales;

// Devuelve una página de las ventas que el cajero tiene permitido ver, aplicando los filtros.
public sealed class GetSalesHistoryInteractor(ISalesHistoryGateway history, ICurrentOperator currentOperator) : IGetSalesHistoryInputPort
{
    // Ventas por página del historial.
    public const int PageSize = 10;

    public async Task<PagedResultDto<SaleSummaryDto>> HandleAsync(SalesHistoryQuery query, CancellationToken ct)
    {
        int? sellerId = currentOperator.VisibleSellerId();
        var filter = new SalesFilter(
            sellerId,
            Clean("receipt", query.Receipt, InputRules.ValidateSearch),
            Clean("customer", query.Customer, InputRules.ValidateNameFilter),
            // El filtro por cajero es exclusivo del Administrador; a un cajero se le ignora.
            sellerId is null ? Clean("cashier", query.Cashier, InputRules.ValidateSearch) : null);

        var page = PageRequest.Of(query.Page, PageSize);
        var orders = await history.GetOrdersAsync(filter, page, ct);
        return new PagedResultDto<SaleSummaryDto>(orders.Items, page.Number, page.Size, orders.TotalCount);
    }

    // Valida un filtro y trata el texto vacío como "sin filtro".
    static string? Clean(string field, string? value, Func<string?, string?> validate)
    {
        string? term = value?.Trim();
        if (validate(term) is string error)
            throw ValidationException.For(field, error);
        return string.IsNullOrEmpty(term) ? null : term;
    }
}
