using System.Globalization;
using System.Text.Json.Nodes;
using Pos.Application.Ports;
using Pos.Domain.Sales;
using static Pos.Infrastructure.Odoo.OdooJson;

namespace Pos.Infrastructure.Odoo;

// Traduce una venta al formato de orden que espera pos.order.sync_from_ui.
static class OdooOrderPayload
{
    // partnerId null = consumidor final.
    public static JsonObject Build(OrderSubmission submission, int? partnerId)
    {
        var sale = submission.Sale;
        var totals = submission.Totals;
        var cash = submission.Cash ?? CashTender.Create(totals.AmountTotal, null);
        string now = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        // Líneas de la orden: producto, cantidad, precio, descuento, subtotales e impuestos.
        var lines = new JsonArray();
        lines.Add(new JsonArray(5, 0, 0));
        foreach (var amounts in totals.Lines)
        {
            var product = sale.Lines.First(l => l.Product.Id == amounts.ProductId).Product;
            lines.Add(Create(new JsonObject
            {
                ["product_id"] = product.Id,
                ["full_product_name"] = product.Name,
                ["qty"] = amounts.Quantity,
                ["price_unit"] = amounts.UnitPrice,
                ["discount"] = amounts.DiscountPercent,
                ["price_subtotal"] = amounts.SubtotalWithoutTax,
                ["price_subtotal_incl"] = amounts.SubtotalWithTax,
                ["tax_ids"] = new JsonArray(new JsonArray(6, 0,
                    new JsonArray(product.Taxes.Rules.Select(t => (JsonNode)t.Id).ToArray())))
            }));
        }

        return new JsonObject
        {
            ["partner_id"] = partnerId,
            ["uuid"] = sale.Reference.ToString(),
            ["session_id"] = submission.Session.Id,
            ["state"] = "paid",
            ["date_order"] = now,
            ["amount_tax"] = totals.AmountTax,
            ["amount_total"] = totals.AmountTotal,
            // Convención de Odoo: el pago lleva el efectivo recibido y
            // amount_return (negativo) hace que Odoo agregue por sí mismo la línea del vuelto.
            ["amount_paid"] = cash.AmountTendered,
            ["amount_return"] = -cash.Change,
            // El cajero (usuario de Odoo) que hizo la venta.
            ["user_id"] = submission.OperatorUserId is int uid ? uid : null,
            ["lines"] = lines,
            ["payment_ids"] = new JsonArray(Create(new JsonObject
            {
                ["amount"] = cash.AmountTendered,
                ["payment_method_id"] = submission.PaymentMethod.Id,
                ["payment_date"] = now,
                ["name"] = $"Operador: {submission.OperatorName}"
            }))
        };
    }
}
