using Pos.Application.Ports;
using Pos.Domain.Customers;
using Pos.Shared;

namespace Pos.Application.Customers;

// Busca un cliente en Odoo por su cédula para que el cajero no tenga que volver a escribir el nombre.
public sealed class FindCustomerInteractor(ICustomerGateway customers) : IFindCustomerInputPort
{
    public async Task<CustomerDto> HandleAsync(string identification, CancellationToken ct)
    {
        // Antes de consultar a Odoo se comprueba que la cédula sea válida.
        string id = (identification ?? "").Trim();
        if (!Cedula.IsValid(id))
            throw ValidationException.For("identification", $"La cédula '{id}' no es válida.");

        return await customers.FindCustomerAsync(id, ct)
            ?? throw new NotFoundException($"No hay un cliente con la cédula {id} en Odoo.");
    }
}
