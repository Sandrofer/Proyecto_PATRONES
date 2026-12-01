using Pos.Shared;

namespace Pos.Application.Sales;

// Puerto de entrada: caso de uso "registrar una venta".
public interface IRegisterSaleInputPort
{
    Task<SaleRegistrationDto> HandleAsync(Guid idempotencyKey, SaleRequest request, CancellationToken ct);
}
