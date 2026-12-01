using Pos.Shared;

namespace Pos.Application.Sales;

// Puerto de entrada: caso de uso "consultar el historial de ventas".
public interface IGetSalesHistoryInputPort
{
    Task<PagedResultDto<SaleSummaryDto>> HandleAsync(SalesHistoryQuery query, CancellationToken ct);
}
