
namespace Pos.Application.Ports;

// Puerto de salida: registro de ventas y comprobación de lo que el ERP guardó.
public interface ISaleRegistry
{
    // Busca una orden ya registrada por su referencia (uuid); sirve para la idempotencia.
    Task<RegisteredOrder?> FindOrderByReferenceAsync(Guid reference, CancellationToken ct);
    // Registra en Odoo la venta ya pagada.
    Task<RegisteredOrder> SubmitPaidOrderAsync(OrderSubmission submission, CancellationToken ct);
}
