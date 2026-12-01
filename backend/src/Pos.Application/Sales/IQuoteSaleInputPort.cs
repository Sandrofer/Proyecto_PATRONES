using Pos.Shared;

namespace Pos.Application.Sales;

// Puerto de entrada: caso de uso "cotizar una venta".
public interface IQuoteSaleInputPort
{
    Task<SaleQuoteDto> HandleAsync(SaleRequest request, CancellationToken ct);
}
