using Pos.Shared;

namespace Pos.Frontend.Application;

// Las mismas condiciones de descuento que aplica la API (RN-04, RF-08), comprobadas antes de
// llamarla para que el cajero vea el motivo de inmediato. La API las comprueba de nuevo.
public static class DiscountRules
{
    // Devuelve el motivo por el que no se puede aplicar el descuento elegido, o null.
    public static string? Validate(SaleDraft sale)
    {
        if (string.Equals(sale.DiscountPolicyCode, SaleDraft.NoDiscount, StringComparison.OrdinalIgnoreCase))
            return null;
        var policy = sale.SelectedPolicy;
        if (policy is null)
            return "La política de descuento seleccionada no está disponible.";

        // Si la política pide un porcentaje: debe existir, ser mayor que cero,
        // tener máximo 2 decimales y no superar el máximo autorizado.
        if (policy.RequiresPercent)
        {
            if (sale.DiscountPercent is not decimal percent)
                return "Indique el porcentaje del descuento.";
            if (percent <= 0)
                return "El porcentaje de descuento debe ser mayor que cero.";
            if (!InputRules.HasValidDecimals(percent))
                return "El porcentaje de descuento admite como máximo 2 decimales.";
            if (policy.MaxPercent is decimal max && percent > max)
                return $"El descuento máximo autorizado es {max:0.##} %.";
        }

        // Si la política exige una compra mínima.
        decimal amount = sale.Cart.CalculateTotals().Total;
        if (policy.MinimumAmount is decimal minimum && amount < minimum)
            return $"Este descuento requiere una compra mínima de $ {minimum:N2} (total actual $ {amount:N2}).";

        // Si la política exige identificar al cliente con su cédula.
        if (policy.RequiresIdentifiedCustomer && !CustomerRules.IsIdentified(sale))
            return "Este descuento requiere identificar al cliente con su cédula (elija «Con cédula»).";

        return null;
    }

    // Porcentaje que realmente se aplica: 0 si el carrito está vacío o el descuento no es válido.
    public static decimal AppliedPercent(SaleDraft sale) =>
        sale.Cart.IsEmpty || Validate(sale) is not null || sale.SelectedPolicy is not { } p ? 0m
        : p.RequiresPercent ? sale.DiscountPercent ?? 0m
        : p.MaxPercent ?? 0m;
}
