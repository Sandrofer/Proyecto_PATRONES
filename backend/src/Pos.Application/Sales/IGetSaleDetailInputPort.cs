using Pos.Shared;

namespace Pos.Application.Sales;

// Puerto de entrada: caso de uso "ver el detalle de una venta".
public interface IGetSaleDetailInputPort
{
    Task<SaleDetailDto> HandleAsync(int orderId, CancellationToken ct);
}
