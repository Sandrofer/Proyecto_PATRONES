using Pos.Shared;

namespace Pos.Application.Ports;

// Puerto de salida: consulta de clientes.
public interface ICustomerGateway
{
    // Busca un cliente por su cédula (null si no existe).
    Task<CustomerDto?> FindCustomerAsync(string identification, CancellationToken ct);
}
