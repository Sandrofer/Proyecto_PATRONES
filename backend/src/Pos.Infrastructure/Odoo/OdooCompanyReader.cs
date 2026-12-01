using System.Text.Json.Nodes;
using Pos.Application;
using Pos.Shared;
using static Pos.Infrastructure.Odoo.OdooJson;

namespace Pos.Infrastructure.Odoo;

// Lee los datos de la compañía emisora (res.company).
public sealed class OdooCompanyReader(OdooJson2Client odoo)
{
    // Datos del emisor para el comprobante impreso. Es opcional: un fallo aquí no
    // debe ocultar el detalle de la venta.
    public async Task<CompanyDto?> ReadAsync(int companyId, CancellationToken ct)
    {
        if (companyId == 0)
            return null;
        try
        {
            var rows = await odoo.SearchReadAsync("res.company", new JsonArray(Cond("id", "=", companyId)),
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
}
