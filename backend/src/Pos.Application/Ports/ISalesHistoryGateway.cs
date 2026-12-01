using Pos.Shared;

namespace Pos.Application.Ports;

// Puerto de salida: consulta de las ventas ya registradas.
public interface ISalesHistoryGateway
{
    // Historial: la página pedida de las ventas que cumplen el filtro, de la más reciente a la más antigua.
    Task<PagedList<SaleSummaryDto>> GetOrdersAsync(SalesFilter filter, PageRequest page, CancellationToken ct);
    // Detalle completo de una venta. Con sellerUserId, solo si la hizo ese usuario.
    // Devuelve null si no existe o no le pertenece.
    Task<SaleDetailDto?> GetOrderAsync(int orderId, int? sellerUserId, CancellationToken ct);
}
