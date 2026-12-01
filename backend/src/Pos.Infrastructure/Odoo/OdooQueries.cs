using System.Text.Json.Nodes;

namespace Pos.Infrastructure.Odoo;

// Consultas comunes a todos los adaptadores de Odoo.
static class OdooQueries
{
    // Consulta genérica a Odoo (search_read): modelo, filtro (dominio), campos, límite y orden.
    public static async Task<JsonArray> SearchReadAsync(this OdooJson2Client odoo, string model, JsonArray domain, string[] fields, CancellationToken ct,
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
    public static async Task<int> CountAsync(this OdooJson2Client odoo, string model, JsonArray domain, CancellationToken ct) =>
        OdooJson.Int(await odoo.CallAsync(model, "search_count", new JsonObject { ["domain"] = domain.DeepClone() }, ct));
}
