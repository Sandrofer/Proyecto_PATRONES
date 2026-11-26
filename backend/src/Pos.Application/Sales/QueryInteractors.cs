using Pos.Application.Ports;
using Pos.Shared;

namespace Pos.Application.Sales;

// Puerto de entrada: caso de uso "cotizar una venta".
public interface IQuoteSaleInputPort
{
    Task<SaleQuoteDto> HandleAsync(SaleRequest request, CancellationToken ct);
}

// Calcula los totales oficiales (precios de Odoo, impuestos y descuento
// autorizado) sin registrar nada.
public sealed class QuoteSaleInteractor(SaleBuilder saleBuilder) : IQuoteSaleInputPort
{
    public async Task<SaleQuoteDto> HandleAsync(SaleRequest request, CancellationToken ct)
    {
        // Se usa una referencia nueva porque la cotización no se registra.
        var sale = await saleBuilder.BuildAsync(Guid.NewGuid(), request, ct);
        var totals = sale.CalculateTotals();

        return new SaleQuoteDto(
            totals.Lines.Select(l => new SaleLineQuoteDto(
                l.ProductId, l.ProductName, l.Quantity, l.UnitPrice,
                l.DiscountPercent, l.SubtotalWithoutTax, l.SubtotalWithTax)).ToList(),
            sale.DiscountPercent,
            totals.AmountUntaxed,
            totals.AmountTax,
            totals.AmountTotal);
    }
}

// Puerto de entrada: caso de uso "consultar el historial de ventas".
public interface IGetSalesHistoryInputPort
{
    Task<IReadOnlyList<SaleSummaryDto>> HandleAsync(CancellationToken ct);
}

// Devuelve las últimas ventas registradas en Odoo.
public sealed class GetSalesHistoryInteractor(IPosGateway gateway) : IGetSalesHistoryInputPort
{
    // Cantidad de ventas que muestra el historial.
    const int HistorySize = 50;

    public Task<IReadOnlyList<SaleSummaryDto>> HandleAsync(CancellationToken ct) =>
        gateway.GetRecentOrdersAsync(HistorySize, ct);
}

// Puerto de entrada: caso de uso "ver el detalle de una venta".
public interface IGetSaleDetailInputPort
{
    Task<SaleDetailDto> HandleAsync(int orderId, CancellationToken ct);
}

// Devuelve el detalle de una venta, o 404 si no existe en Odoo.
public sealed class GetSaleDetailInteractor(IPosGateway gateway) : IGetSaleDetailInputPort
{
    public async Task<SaleDetailDto> HandleAsync(int orderId, CancellationToken ct) =>
        await gateway.GetOrderAsync(orderId, ct)
        ?? throw new NotFoundException($"No existe la venta {orderId} en Odoo.");
}
