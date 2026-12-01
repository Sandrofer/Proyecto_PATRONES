using Pos.Frontend.Domain;
using Pos.Shared;

namespace Pos.Frontend.Application;

// Reglas de los datos del cliente.
public static class CustomerRules
{
    // Devuelve un mensaje de error o null cuando los datos del cliente son aceptables.
    public static string? Validate(SaleDraft sale)
    {
        if (!sale.CustomerRequired && !sale.HasCustomer)
            return null;
        if (string.IsNullOrWhiteSpace(sale.CustomerIdentification))
            return "Ingrese la cédula del cliente o elija «Consumidor final».";
        if (!Cedula.IsValid(sale.CustomerIdentification.Trim()))
            return "La cédula no es válida (10 dígitos, provincia y dígito verificador).";
        return InputRules.ValidatePersonName(sale.CustomerName);
    }

    // La venta tiene un cliente escrito y sus datos son válidos.
    public static bool IsIdentified(SaleDraft sale) => (sale.CustomerRequired || sale.HasCustomer) && Validate(sale) is null;
}
