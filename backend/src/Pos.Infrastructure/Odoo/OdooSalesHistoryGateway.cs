using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using Pos.Application.Ports;
using Pos.Shared;
using static Pos.Infrastructure.Odoo.OdooJson;

namespace Pos.Infrastructure.Odoo;

// Adaptador del historial: consulta las órdenes de este punto de venta y su detalle.
public sealed class OdooSalesHistoryGateway(OdooJson2Client odoo, OdooCompanyReader companies,
    IOptions<OdooOptions> options) : ISalesHistoryGateway
{
    // Nombre con el que el historial muestra las ventas sin cliente.
    const string AnonymousCustomer = "Consumidor final";

    // Id de la configuración del punto de venta en Odoo.
    readonly int _configId = options.Value.PosConfigId;

    // Historial: una página de las órdenes del punto de venta, de la más reciente a la más antigua.
    public async Task<PagedList<SaleSummaryDto>> GetOrdersAsync(SalesFilter filter, PageRequest page, CancellationToken ct)
    {
        var domain = SalesDomain(filter);
        int total = await odoo.CountAsync("pos.order", domain, ct);
        var rows = await odoo.SearchReadAsync("pos.order", domain,
            ["id", "name", "date_order", "state", "amount_total", "session_id", "user_id", "partner_id"], ct,
            page.Size, "date_order desc, id desc", page.Offset);

        return new PagedList<SaleSummaryDto>(rows.Select(r => new SaleSummaryDto(
            Int(r!["id"]), Str(r["name"]) ?? "", Date(r["date_order"]), Str(r["state"]) ?? "",
            Dec(r["amount_total"]), Many2OneName(r["session_id"]), Many2OneName(r["user_id"]), Many2OneName(r["partner_id"]))).ToList(), total);
    }

    // Traduce el filtro del historial a un dominio de Odoo. Las condiciones se unen con AND
    // y "|" une con OR las dos condiciones que le siguen.
    JsonArray SalesDomain(SalesFilter filter)
    {
        var domain = new JsonArray(Cond("config_id", "=", _configId));
        if (filter.SellerUserId is int seller)
            domain.Add(Cond("user_id", "=", seller));
        if (filter.Receipt is string receipt)
        {
            // Un texto numérico también puede ser el id de la venta.
            if (int.TryParse(receipt, NumberStyles.None, CultureInfo.InvariantCulture, out int id))
            {
                domain.Add("|");
                domain.Add(Cond("id", "=", id));
            }
            domain.Add(Cond("name", "ilike", receipt));
        }
        if (filter.Customer is string customer)
        {
            // Las ventas sin cliente se muestran como "Consumidor final" y también se pueden buscar así.
            if (AnonymousCustomer.Contains(customer, StringComparison.OrdinalIgnoreCase))
            {
                domain.Add("|");
                domain.Add(Cond("partner_id", "=", false));
            }
            domain.Add(Cond("partner_id.name", "ilike", customer));
        }
        if (filter.Cashier is string cashier)
            domain.Add(Cond("user_id.name", "ilike", cashier));
        return domain;
    }

    // Detalle de una orden: cabecera, cédula del cliente, líneas, pagos y datos de la compañía.
    public async Task<SaleDetailDto?> GetOrderAsync(int orderId, int? sellerUserId, CancellationToken ct)
    {
        // El vendedor forma parte de la consulta: una venta ajena no llega a leerse.
        var domain = SalesDomain(new SalesFilter(sellerUserId));
        domain.Add(Cond("id", "=", orderId));
        var rows = await odoo.SearchReadAsync("pos.order", domain,
            ["id", "name", "date_order", "state", "amount_total", "amount_tax", "amount_paid", "amount_return", "session_id", "user_id", "partner_id", "company_id"], ct, 1);
        if (rows.Count == 0)
            return null;

        var o = rows[0]!;
        int partnerId = Many2OneId(o["partner_id"]);
        string? customerId = partnerId == 0 ? null : Str((await odoo.SearchReadAsync("res.partner",
            new JsonArray(Cond("id", "=", partnerId)), ["vat"], ct, 1)).FirstOrDefault()?["vat"]);
        var lines = await odoo.SearchReadAsync("pos.order.line", new JsonArray(Cond("order_id", "=", orderId)),
            ["full_product_name", "product_id", "qty", "price_unit", "discount", "price_subtotal", "price_subtotal_incl"], ct);
        var payments = await odoo.SearchReadAsync("pos.payment", new JsonArray(Cond("pos_order_id", "=", orderId)),
            ["payment_method_id", "amount", "is_change"], ct);

        return new SaleDetailDto(
            Int(o["id"]), Str(o["name"]) ?? "", Date(o["date_order"]), Str(o["state"]) ?? "",
            Many2OneName(o["session_id"]), Many2OneName(o["user_id"]),
            Many2OneName(o["partner_id"]), customerId, Dec(o["amount_tax"]), Dec(o["amount_total"]), Dec(o["amount_paid"]),
            lines.Select(l => new SaleDetailLineDto(
                Str(l!["full_product_name"]) ?? Many2OneName(l["product_id"]) ?? "",
                Dec(l["qty"]), Dec(l["price_unit"]), Dec(l["discount"]),
                Dec(l["price_subtotal"]), Dec(l["price_subtotal_incl"]))).ToList(),
            payments.Select(p => new SalePaymentDto(Many2OneName(p!["payment_method_id"]) ?? "", Dec(p["amount"]), Bool(p["is_change"]))).ToList(),
            Dec(o["amount_return"]),
            await companies.ReadAsync(Many2OneId(o["company_id"]), ct));
    }
}
