using Pos.Shared;

namespace Pos.Application.Customers;

// Puerto de entrada: caso de uso "buscar un cliente por cédula".
public interface IFindCustomerInputPort
{
    Task<CustomerDto> HandleAsync(string identification, CancellationToken ct);
}
