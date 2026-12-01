using System.Text.Json.Nodes;
using Pos.Application;
using Pos.Application.Ports;
using Pos.Domain.Catalog;
using static Pos.Infrastructure.Odoo.OdooJson;

namespace Pos.Infrastructure.Odoo;

// Adaptador del catálogo: productos e impuestos (product.product y account.tax).
public sealed class OdooCatalogGateway(OdooJson2Client odoo) : ICatalogGateway
{
    // Campos del producto que se piden a Odoo.
    static readonly string[] ProductFields =
        ["id", "name", "default_code", "lst_price", "taxes_id", "available_in_pos", "sale_ok", "is_storable", "qty_available"];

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

        int total = await odoo.CountAsync("product.product", domain, ct);
        // El id desempata nombres repetidos para que las páginas no se solapen.
        var rows = await odoo.SearchReadAsync("product.product", domain, [.. ProductFields, "image_128"], ct,
            page.Size, "name asc, id asc", page.Offset);
        return new PagedList<CatalogProduct>(await ToProductsAsync(rows, ct), total);
    }

    // Lee productos por id (para obtener sus precios e impuestos reales).
    public async Task<IReadOnlyList<CatalogProduct>> GetProductsAsync(IReadOnlyCollection<int> productIds, CancellationToken ct)
    {
        var rows = await odoo.SearchReadAsync("product.product",
            new JsonArray(Cond("id", "in", new JsonArray(productIds.Select(id => (JsonNode)id).ToArray()))),
            ProductFields, ct);
        return await ToProductsAsync(rows, ct);
    }

    // Convierte filas de producto de Odoo en productos del dominio, leyendo también sus impuestos.
    async Task<IReadOnlyList<CatalogProduct>> ToProductsAsync(JsonArray rows, CancellationToken ct)
    {
        var taxIds = rows.SelectMany(r => IdList(r!["taxes_id"])).Distinct().ToList();
        var taxes = new Dictionary<int, TaxRule>();
        if (taxIds.Count > 0)
        {
            var taxRows = await odoo.SearchReadAsync("account.tax",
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
}
