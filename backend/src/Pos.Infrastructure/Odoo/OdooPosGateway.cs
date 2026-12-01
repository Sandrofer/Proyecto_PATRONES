using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using Pos.Application;
using Pos.Application.Ports;
using Pos.Domain.Catalog;
using Pos.Domain.Sales;
using Pos.Shared;

namespace Pos.Infrastructure.Odoo;

// Adaptador: implementa el puerto IPosGateway de Application sobre los modelos
// de Odoo 20 (product.product, account.tax, pos.session, pos.order...).
// Todo el conocimiento sobre nombres de campos y formas de payload de Odoo vive aquí.
public sealed class OdooPosGateway(OdooJson2Client odoo, IOptions<OdooOptions> options) : IPosGateway
{
    // Estados de Odoo que significan "venta registrada y pagada".
    static readonly string[] RegisteredStates = ["paid", "done", "invoiced"];
    // Id de la configuración del punto de venta en Odoo.
    readonly int _configId = options.Value.PosConfigId;

    // Campos del producto que se piden a Odoo.
    static readonly string[] ProductFields =
        ["id", "name", "default_code", "lst_price", "taxes_id", "available_in_pos", "sale_ok", "is_storable", "qty_available"];

    // Nombre con el que el historial muestra las ventas sin cliente.
    const string AnonymousCustomer = "Consumidor final";

    // Busca productos habilitados para el POS, filtrando por nombre y/o código (referencia o código de barras).
    public async Task<PagedList<CatalogProduct>> SearchProductsAsync(string? name, string? code, PageRequest page, CancellationToken ct)
    {
        var domain = new JsonArray(Cond("available_in_pos", "=", true), Cond("sale_ok", "=", true));
        // Ambos filtros son opcionales y se combinan con AND (los dominios de Odoo se unen con AND por defecto).
        if (name is not null)
            domain.Add(Cond("name", "ilike", name));
        if (code is not null)
        {
            domain.Add("|");
            domain.Add(Cond("default_code", "ilike", code));
            domain.Add(Cond("barcode", "=", code));
        }

        int total = await CountAsync("product.product", domain, ct);
        // El id desempata nombres repetidos para que las páginas no se solapen.
        var rows = await SearchReadAsync("product.product", domain, [.. ProductFields, "image_128"], ct,
            page.Size, "name asc, id asc", page.Offset);
        return new PagedList<CatalogProduct>(await ToProductsAsync(rows, ct), total);
    }

    // Lee productos por id (para obtener sus precios e impuestos reales).
    public async Task<IReadOnlyList<CatalogProduct>> GetProductsAsync(IReadOnlyCollection<int> productIds, CancellationToken ct)
    {
        var rows = await SearchReadAsync("product.product",
            new JsonArray(Cond("id", "in", new JsonArray(productIds.Select(id => (JsonNode)id).ToArray()))),
            ProductFields, ct);
        return await ToProductsAsync(rows, ct);
    }

    // Obtiene la sesión de caja no cerrada del punto de venta y sus métodos de pago.
    public async Task<PosSession?> GetActiveSessionAsync(CancellationToken ct)
    {
        var rows = await SearchReadAsync("pos.session",
            new JsonArray(Cond("config_id", "=", _configId), Cond("state", "!=", "closed")),
            ["id", "name", "state", "config_id", "payment_method_ids"], ct, 1, "id desc");
        if (rows.Count == 0)
            return null;

        var s = rows[0]!;
        var methodIds = IdList(s["payment_method_ids"]);
        var methods = methodIds.Count == 0 ? [] : await SearchReadAsync("pos.payment.method",
            new JsonArray(Cond("id", "in", new JsonArray(methodIds.Select(i => (JsonNode)i).ToArray()))),
            ["id", "name", "type"], ct);

        return new PosSession(
            Int(s["id"]), Str(s["name"]) ?? "", Str(s["state"]) ?? "",
            Many2OneId(s["config_id"]), Many2OneName(s["config_id"]) ?? "",
            methods.Select(m => new PaymentMethod(Int(m!["id"]), Str(m["name"]) ?? "", Str(m["type"]) == "cash")).ToList());
    }

    // Lee de la compañía de Odoo cómo redondea los impuestos (global o por línea).
    public async Task<TaxRoundingMode> GetTaxRoundingModeAsync(CancellationToken ct)
    {
        var rows = await SearchReadAsync("pos.config", new JsonArray(Cond("id", "=", _configId)), ["company_id"], ct, 1);
        int companyId = rows.Count > 0 ? Many2OneId(rows[0]!["company_id"]) : 0;
        var companies = await SearchReadAsync("res.company", new JsonArray(Cond("id", "=", companyId)),
            ["tax_calculation_rounding_method"], ct, 1);

        return companies.Count > 0 && Str(companies[0]!["tax_calculation_rounding_method"]) == "round_globally"
            ? TaxRoundingMode.Global
            : TaxRoundingMode.PerLine;
    }

    // Busca una orden ya registrada (pagada) por su uuid; las órdenes en borrador no cuentan.
    public async Task<RegisteredOrder?> FindOrderByReferenceAsync(Guid reference, CancellationToken ct)
    {
        var rows = await SearchReadAsync("pos.order",
            new JsonArray(Cond("uuid", "=", reference.ToString())),
            ["id", "name", "state", "amount_total", "amount_return"], ct, 1);
        if (rows.Count == 0)
            return null;

        var order = ToRegisteredOrder(rows[0]!);
        // Una orden en borrador no es una venta registrada: sync_from_ui la actualizará.
        return RegisteredStates.Contains(order.State) ? order : null;
    }

    // Registra en Odoo la venta con su pago en efectivo usando pos.order.sync_from_ui,
    // y luego vuelve a leer la orden para confirmar lo que Odoo realmente guardó.
    public async Task<RegisteredOrder> SubmitPaidOrderAsync(OrderSubmission submission, CancellationToken ct)
    {
        var sale = submission.Sale;
        var totals = submission.Totals;
        var cash = submission.Cash ?? CashTender.Create(totals.AmountTotal, null);
        string now = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        // Líneas de la orden: producto, cantidad, precio, descuento, subtotales e impuestos.
        var lines = new JsonArray();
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

        // Cliente: se busca en Odoo por cédula (vat) o se crea. null = consumidor final.
        int? partnerId = sale.Customer is null ? null
            : await FindOrCreatePartnerAsync(sale.Customer.Identification.Value, sale.Customer.Name, ct);

        var order = new JsonObject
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

        await odoo.CallAsync("pos.order", "sync_from_ui", new { orders = new JsonArray(order) }, ct);

        // Se vuelve a leer la orden: lo que informamos es lo que Odoo realmente guardó (RF-13).
        var stored = await FindAnyOrderAsync(sale.Reference, ct)
            ?? throw new ExternalServiceRejectedException("Odoo respondió, pero la orden no aparece registrada.");
        if (!RegisteredStates.Contains(stored.State))
            throw new ExternalServiceRejectedException($"Odoo guardó la orden {stored.Name} en estado '{stored.State}', no como pagada.");
        return stored;
    }

    // Historial: una página de las órdenes del punto de venta, de la más reciente a la más antigua.
    public async Task<PagedList<SaleSummaryDto>> GetOrdersAsync(SalesFilter filter, PageRequest page, CancellationToken ct)
    {
        var domain = SalesDomain(filter);
        int total = await CountAsync("pos.order", domain, ct);
        var rows = await SearchReadAsync("pos.order", domain,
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
        var rows = await SearchReadAsync("pos.order", domain,
            ["id", "name", "date_order", "state", "amount_total", "amount_tax", "amount_paid", "amount_return", "session_id", "user_id", "partner_id", "company_id"], ct, 1);
        if (rows.Count == 0)
            return null;

        var o = rows[0]!;
        int partnerId = Many2OneId(o["partner_id"]);
        string? customerId = partnerId == 0 ? null : Str((await SearchReadAsync("res.partner",
            new JsonArray(Cond("id", "=", partnerId)), ["vat"], ct, 1)).FirstOrDefault()?["vat"]);
        var lines = await SearchReadAsync("pos.order.line", new JsonArray(Cond("order_id", "=", orderId)),
            ["full_product_name", "product_id", "qty", "price_unit", "discount", "price_subtotal", "price_subtotal_incl"], ct);
        var payments = await SearchReadAsync("pos.payment", new JsonArray(Cond("pos_order_id", "=", orderId)),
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
            await GetCompanyAsync(Many2OneId(o["company_id"]), ct));
    }

    // Datos del emisor para el comprobante impreso. Es opcional: un fallo aquí no
    // debe ocultar el detalle de la venta.
    async Task<CompanyDto?> GetCompanyAsync(int companyId, CancellationToken ct)
    {
        if (companyId == 0)
            return null;
        try
        {
            var rows = await SearchReadAsync("res.company", new JsonArray(Cond("id", "=", companyId)),
                ["name", "vat", "street", "city", "phone", "email"], ct, 1);
            if (rows.Count == 0)
                return null;
            var c = rows[0]!;
            return new CompanyDto(Str(c["name"]) ?? "", Str(c["vat"]), Str(c["street"]), Str(c["city"]), Str(c["phone"]), Str(c["email"]));
        }
        catch (ExternalServiceRejectedException)
        {
            return null;
        }
    }

    // Busca un cliente (res.partner) por su cédula, guardada en el campo vat.
    public async Task<CustomerDto?> FindCustomerAsync(string identification, CancellationToken ct)
    {
        var rows = await SearchReadAsync("res.partner", new JsonArray(Cond("vat", "=", identification)),
            ["id", "name", "vat"], ct, 1, "id asc");
        return rows.Count == 0 ? null
            : new CustomerDto(Int(rows[0]!["id"]), Str(rows[0]!["vat"]) ?? identification, Str(rows[0]!["name"]) ?? "");
    }

    // Devuelve el id del cliente en Odoo; si no existe, lo crea.
    async Task<int> FindOrCreatePartnerAsync(string identification, string name, CancellationToken ct)
    {
        var existing = await FindCustomerAsync(identification, ct);
        if (existing is not null)
            return existing.Id;

        var created = await odoo.CallAsync("res.partner", "create",
            new { vals_list = new[] { new { name, vat = identification, customer_rank = 1 } } }, ct);
        return created is JsonArray a && a.Count > 0 ? Int(a[0]) : Int(created);
    }

    // Busca una orden por uuid sin importar su estado (se usa para verificar lo que Odoo guardó).
    async Task<RegisteredOrder?> FindAnyOrderAsync(Guid reference, CancellationToken ct)
    {
        var rows = await SearchReadAsync("pos.order", new JsonArray(Cond("uuid", "=", reference.ToString())),
            ["id", "name", "state", "amount_total", "amount_return"], ct, 1);
        return rows.Count == 0 ? null : ToRegisteredOrder(rows[0]!);
    }

    // Convierte filas de producto de Odoo en productos del dominio, leyendo también sus impuestos.
    async Task<IReadOnlyList<CatalogProduct>> ToProductsAsync(JsonArray rows, CancellationToken ct)
    {
        var taxIds = rows.SelectMany(r => IdList(r!["taxes_id"])).Distinct().ToList();
        var taxes = new Dictionary<int, TaxRule>();
        if (taxIds.Count > 0)
        {
            var taxRows = await SearchReadAsync("account.tax",
                new JsonArray(Cond("id", "in", new JsonArray(taxIds.Select(i => (JsonNode)i).ToArray()))),
                ["id", "name", "amount", "amount_type", "price_include"], ct);
            foreach (var t in taxRows)
            {
                // Este POS solo admite impuestos porcentuales.
                if (Str(t!["amount_type"]) != "percent")
                    throw new ExternalServiceRejectedException(
                        $"El impuesto '{Str(t["name"])}' no es porcentual; este POS solo admite impuestos porcentuales.");
                taxes[Int(t["id"])] = new TaxRule(Int(t["id"]), Dec(t["amount"]), Bool(t["price_include"]));
            }
        }

        return rows.Select(r => new CatalogProduct(
            Int(r!["id"]),
            Str(r["name"]) ?? "",
            Str(r["default_code"]),
            Dec(r["lst_price"]),
            new TaxSet(IdList(r["taxes_id"]).Where(taxes.ContainsKey).Select(id => taxes[id])),
            Bool(r["available_in_pos"]) && Bool(r["sale_ok"]),
            // El stock solo es confiable en productos con inventario (RF-02).
            Bool(r["is_storable"]) ? Dec(r["qty_available"]) : null,
            Image(r["image_128"]))).ToList();
    }

    // Consulta genérica a Odoo (search_read): modelo, filtro (dominio), campos, límite y orden.
    async Task<JsonArray> SearchReadAsync(string model, JsonArray domain, string[] fields, CancellationToken ct,
        int? limit = null, string? order = null, int offset = 0)
    {
        var args = new JsonObject
        {
            // Se copia porque un mismo dominio puede usarse primero para contar y luego para leer.
            ["domain"] = domain.DeepClone(),
            ["fields"] = new JsonArray(fields.Select(f => (JsonNode)f).ToArray())
        };
        if (limit is not null) args["limit"] = limit;
        if (order is not null) args["order"] = order;
        if (offset > 0) args["offset"] = offset;

        return await odoo.CallAsync(model, "search_read", args, ct) as JsonArray ?? [];
    }

    // Cuenta los registros que cumplen el dominio (para saber cuántas páginas hay).
    async Task<int> CountAsync(string model, JsonArray domain, CancellationToken ct) =>
        Int(await odoo.CallAsync(model, "search_count", new JsonObject { ["domain"] = domain.DeepClone() }, ct));

    // Convierte una fila de orden de Odoo en la orden registrada del dominio.
    static RegisteredOrder ToRegisteredOrder(JsonNode row) =>
        new(Int(row["id"]), Str(row["name"]) ?? "", Str(row["state"]) ?? "", Dec(row["amount_total"]), Dec(row["amount_return"]));

    // Comando del ORM de Odoo (0, 0, valores) = crear un registro relacionado.
    static JsonArray Create(JsonObject values) => new(0, 0, values);

    // Condición de un dominio de Odoo: [campo, operador, valor].
    static JsonArray Cond(string field, string op, JsonNode? value) => new(field, op, value);

    // Odoo devuelve `false` para los valores vacíos, así que todos los lectores lo toleran.
    static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
    static int Int(JsonNode? n) => n is JsonValue v && v.TryGetValue<int>(out var i) ? i : 0;
    static bool Bool(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) && b;
    static decimal Dec(JsonNode? n) => n is JsonValue v && v.TryGetValue<decimal>(out var d) ? d : 0m;
    static List<int> IdList(JsonNode? n) => n is JsonArray a ? a.Select(Int).ToList() : [];
    // Un campo "many2one" de Odoo llega como [id, nombre]; estos métodos leen cada parte.
    static int Many2OneId(JsonNode? n) => n is JsonArray a && a.Count > 0 ? Int(a[0]) : 0;
    static string? Many2OneName(JsonNode? n) => n is JsonArray a && a.Count > 1 ? Str(a[1]) : null;

    // Odoo 20 devuelve los campos binarios como {"content": base64, ...}; las versiones anteriores como texto.
    static string? Image(JsonNode? n) => n is JsonObject o ? Str(o["content"]) : Str(n);

    // Convierte una fecha de Odoo (UTC) a DateTime; si no se puede, devuelve la fecha mínima.
    static DateTime Date(JsonNode? n) =>
        DateTime.TryParse(Str(n), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var d)
            ? d : DateTime.MinValue;
}
