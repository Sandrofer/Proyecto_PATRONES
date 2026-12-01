using Pos.Shared;

namespace Pos.Application.Sales;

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
