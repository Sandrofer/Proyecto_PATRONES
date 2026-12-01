using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using Pos.Application.Ports;
using Pos.Domain.Catalog;
using static Pos.Infrastructure.Odoo.OdooJson;

namespace Pos.Infrastructure.Odoo;

// Adaptador de la sesión de caja y la configuración (pos.session, pos.config y res.company).
public sealed class OdooPosSessionGateway(OdooJson2Client odoo, IOptions<OdooOptions> options) : IPosSessionGateway
{
    // Id de la configuración del punto de venta en Odoo.
    readonly int _configId = options.Value.PosConfigId;

    // Obtiene la sesión de caja no cerrada del punto de venta y sus métodos de pago.
    public async Task<PosSession?> GetActiveSessionAsync(CancellationToken ct)
    {
        var rows = await odoo.SearchReadAsync("pos.session",
            new JsonArray(Cond("config_id", "=", _configId), Cond("state", "!=", "closed")),
            ["id", "name", "state", "config_id", "payment_method_ids"], ct, 1, "id desc");
        if (rows.Count == 0)
            return null;

        var s = rows[0]!;
        var methodIds = IdList(s["payment_method_ids"]);
        var methods = methodIds.Count == 0 ? [] : await odoo.SearchReadAsync("pos.payment.method",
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
        var rows = await odoo.SearchReadAsync("pos.config", new JsonArray(Cond("id", "=", _configId)), ["company_id"], ct, 1);
        int companyId = rows.Count > 0 ? Many2OneId(rows[0]!["company_id"]) : 0;
        var companies = await odoo.SearchReadAsync("res.company", new JsonArray(Cond("id", "=", companyId)),
            ["tax_calculation_rounding_method"], ct, 1);

        return companies.Count > 0 && Str(companies[0]!["tax_calculation_rounding_method"]) == "round_globally"
            ? TaxRoundingMode.Global
            : TaxRoundingMode.PerLine;
    }
}
