using Pos.Application.Ports;
using Pos.Shared;

namespace Pos.Application.Sales;

// Devuelve el detalle de una venta permitida. Una venta ajena responde igual que una
// inexistente (404), para no revelar que existe.
public sealed class GetSaleDetailInteractor(ISalesHistoryGateway history, ICurrentOperator currentOperator) : IGetSaleDetailInputPort
{
    public async Task<SaleDetailDto> HandleAsync(int orderId, CancellationToken ct) =>
        await history.GetOrderAsync(orderId, currentOperator.VisibleSellerId(), ct)
        ?? throw new NotFoundException($"No existe la venta {orderId} o no tiene permiso para verla.");
}
