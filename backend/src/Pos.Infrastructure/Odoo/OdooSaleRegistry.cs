using System.Text.Json.Nodes;
using Pos.Application;
using Pos.Application.Ports;
using static Pos.Infrastructure.Odoo.OdooJson;

namespace Pos.Infrastructure.Odoo;

// Adaptador del registro de ventas (pos.order): envía la orden y confirma lo que Odoo guardó.
public sealed class OdooSaleRegistry(OdooJson2Client odoo, OdooCustomerGateway customers) : ISaleRegistry
{
    // Estados de Odoo que significan "venta registrada y pagada".
    static readonly string[] RegisteredStates = ["paid", "done", "invoiced"];

    // Busca una orden ya registrada (pagada) por su uuid; las órdenes en borrador no cuentan.
    public async Task<RegisteredOrder?> FindOrderByReferenceAsync(Guid reference, CancellationToken ct)
    {
        var rows = await odoo.SearchReadAsync("pos.order",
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

        // Cliente: se busca en Odoo por cédula (vat) o se crea. null = consumidor final.
        int? partnerId = sale.Customer is null ? null
            : await customers.FindOrCreateAsync(sale.Customer.Identification.Value, sale.Customer.Name, ct);
        var order = OdooOrderPayload.Build(submission, partnerId);

        await odoo.CallAsync("pos.order", "sync_from_ui", new { orders = new JsonArray(order) }, ct);

        // Se vuelve a leer la orden: lo que informamos es lo que Odoo realmente guardó (RF-13).
        var stored = await FindAnyOrderAsync(sale.Reference, ct)
            ?? throw new ExternalServiceRejectedException("Odoo respondió, pero la orden no aparece registrada.");
        if (!RegisteredStates.Contains(stored.State))
            throw new ExternalServiceRejectedException($"Odoo guardó la orden {stored.Name} en estado '{stored.State}', no como pagada.");
        return stored;
    }

    // Crea la orden en Odoo como borrador sin pago (bloqueada) y devuelve lo que Odoo guardó.
    public async Task<RegisteredOrder> SubmitBlockedOrderAsync(OrderSubmission submission, string reason, CancellationToken ct)
    {
        var sale = submission.Sale;
        int? partnerId = sale.Customer is null ? null
            : await customers.FindOrCreateAsync(sale.Customer.Identification.Value, sale.Customer.Name, ct);
        var order = OdooOrderPayload.Build(submission, partnerId, reason);

        await odoo.CallAsync("pos.order", "sync_from_ui", new { orders = new JsonArray(order) }, ct);
        return await FindAnyOrderAsync(sale.Reference, ct)
            ?? throw new ExternalServiceRejectedException("Odoo respondió, pero la orden bloqueada no aparece registrada.");
    }

    // Busca una orden por uuid sin importar su estado (se usa para verificar lo que Odoo guardó).
    async Task<RegisteredOrder?> FindAnyOrderAsync(Guid reference, CancellationToken ct)
    {
        var rows = await odoo.SearchReadAsync("pos.order", new JsonArray(Cond("uuid", "=", reference.ToString())),
            ["id", "name", "state", "amount_total", "amount_return"], ct, 1);
        return rows.Count == 0 ? null : ToRegisteredOrder(rows[0]!);
    }

    // Convierte una fila de orden de Odoo en la orden registrada del dominio.
    static RegisteredOrder ToRegisteredOrder(JsonNode row) =>
        new(Int(row["id"]), Str(row["name"]) ?? "", Str(row["state"]) ?? "", Dec(row["amount_total"]), Dec(row["amount_return"]));
}
