using Pos.Domain.Catalog;
using Pos.Shared;

namespace Pos.Application.Ports;

// Puertos de salida: Application define lo que necesita e Infrastructure lo
// implementa (Inversión de Dependencias). Nada aquí conoce HTTP ni el JSON de Odoo.

// Puerta de entrada a Odoo: todo lo que el POS necesita leer o escribir en el ERP.
public interface IPosGateway
{
    // Busca productos por nombre y/o código y devuelve la página pedida.
    Task<PagedList<CatalogProduct>> SearchProductsAsync(string? name, string? code, PageRequest page, CancellationToken ct);
    // Obtiene productos por sus ids (precios e impuestos reales de Odoo).
    Task<IReadOnlyList<CatalogProduct>> GetProductsAsync(IReadOnlyCollection<int> productIds, CancellationToken ct);
    // Sesión de caja abierta del punto de venta (null si no hay).
    Task<PosSession?> GetActiveSessionAsync(CancellationToken ct);
    // Modo de redondeo de impuestos configurado en la compañía de Odoo.
    Task<TaxRoundingMode> GetTaxRoundingModeAsync(CancellationToken ct);
    // Busca una orden ya registrada por su referencia (uuid); sirve para la idempotencia.
    Task<RegisteredOrder?> FindOrderByReferenceAsync(Guid reference, CancellationToken ct);
    // Registra en Odoo la venta ya pagada.
    Task<RegisteredOrder> SubmitPaidOrderAsync(OrderSubmission submission, CancellationToken ct);
    // Historial: la página pedida de las ventas que cumplen el filtro, de la más reciente a la más antigua.
    Task<PagedList<SaleSummaryDto>> GetOrdersAsync(SalesFilter filter, PageRequest page, CancellationToken ct);
    // Detalle completo de una venta. Con sellerUserId, solo si la hizo ese usuario.
    // Devuelve null si no existe o no le pertenece.
    Task<SaleDetailDto?> GetOrderAsync(int orderId, int? sellerUserId, CancellationToken ct);
    // Busca un cliente por su cédula (null si no existe).
    Task<CustomerDto?> FindCustomerAsync(string identification, CancellationToken ct);
}
