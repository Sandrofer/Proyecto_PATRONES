
namespace Pos.Application.Ports;

// Puerto de salida: registro de ventas y comprobación de lo que el ERP guardó.
public interface ISaleRegistry
{
    // Busca una orden ya registrada por su referencia (uuid); sirve para la idempotencia.
    Task<RegisteredOrder?> FindOrderByReferenceAsync(Guid reference, CancellationToken ct);
    // Registra en Odoo la venta ya pagada.
    Task<RegisteredOrder> SubmitPaidOrderAsync(OrderSubmission submission, CancellationToken ct);
    // Deja la venta en Odoo como borrador SIN pago (bloqueada). Un administrador la desbloquea en Odoo con el botón "Payment".
    Task<RegisteredOrder> SubmitBlockedOrderAsync(OrderSubmission submission, string reason, CancellationToken ct);
}
