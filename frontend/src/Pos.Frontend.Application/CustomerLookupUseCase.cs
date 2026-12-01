namespace Pos.Frontend.Application;

// Resultado de buscar un cliente mientras el cajero escribe la cédula.
public enum CustomerLookupStatus
{
    // La cédula cambió mientras se consultaba: este resultado ya no sirve.
    Outdated,
    // La cédula está incompleta o no es válida: no se consulta.
    NotSearched,
    // El cliente existe en Odoo y se completó su nombre.
    Found,
    // Cliente nuevo.
    NotFound,
    // No se pudo consultar.
    Failed
}

// Caso de uso: al cambiar la cédula, completar el nombre si el cliente ya existe en Odoo.
// Una respuesta que llega tarde nunca pisa los datos de otra cédula.
public sealed class CustomerLookupUseCase(IPosApi api, CheckoutUseCase checkout)
{
    // Número de la consulta más reciente; las anteriores quedan descartadas.
    int _latest;
    // Nombre completado desde Odoo (null si el nombre actual lo escribió el cajero).
    string? _autoFilledName;

    public async Task<CustomerLookupStatus> ChangeIdentificationAsync(string? text)
    {
        string identification = text?.Trim() ?? "";
        int request = ++_latest;
        checkout.CustomerIdentification = identification;

        // El nombre del cliente anterior no debe quedar unido a la cédula nueva.
        if (_autoFilledName is not null && checkout.CustomerName == _autoFilledName)
            checkout.CustomerName = "";
        _autoFilledName = null;

        if (!Domain.Cedula.IsValid(identification))
            return CustomerLookupStatus.NotSearched;

        var result = await api.FindCustomerAsync(identification);

        // Se descarta si hubo otra consulta o si la venta cambió (por ejemplo, a consumidor final).
        if (request != _latest || checkout.CustomerIdentification != identification)
            return CustomerLookupStatus.Outdated;

        if (result.Value is { } customer)
        {
            checkout.CustomerName = _autoFilledName = customer.Name;
            return CustomerLookupStatus.Found;
        }
        return result.StatusCode == 404 ? CustomerLookupStatus.NotFound : CustomerLookupStatus.Failed;
    }
}
