using System.Text.Json.Nodes;
using Pos.Application.Ports;
using Pos.Shared;
using static Pos.Infrastructure.Odoo.OdooJson;

namespace Pos.Infrastructure.Odoo;

// Adaptador de clientes (res.partner).
public sealed class OdooCustomerGateway(OdooJson2Client odoo) : ICustomerGateway
{
    // Busca un cliente (res.partner) por su cédula, guardada en el campo vat.
    public async Task<CustomerDto?> FindCustomerAsync(string identification, CancellationToken ct)
    {
        var rows = await odoo.SearchReadAsync("res.partner", new JsonArray(Cond("vat", "=", identification)),
            ["id", "name", "vat"], ct, 1, "id asc");
        return rows.Count == 0 ? null
            : new CustomerDto(Int(rows[0]!["id"]), Str(rows[0]!["vat"]) ?? identification, Str(rows[0]!["name"]) ?? "");
    }

    // Devuelve el id del cliente en Odoo; si no existe, lo crea.
    public async Task<int> FindOrCreateAsync(string identification, string name, CancellationToken ct)
    {
        var existing = await FindCustomerAsync(identification, ct);
        if (existing is not null)
            return existing.Id;

        var created = await odoo.CallAsync("res.partner", "create",
            new { vals_list = new[] { new { name, vat = identification, customer_rank = 1 } } }, ct);
        return created is JsonArray a && a.Count > 0 ? Int(a[0]) : Int(created);
    }
}
