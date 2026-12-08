using Pos.Frontend.Domain;

namespace Pos.Frontend.Application;

// Comprueba si la venta completa está lista para enviarse.
public static class SaleRules
{
    public const string MissingCashMessage = "Ingrese el efectivo recibido o pulse «Exacto».";
    public const decimal MaxAmountWithoutCustomer = 20m;

    public static string? ValidateCustomerLimit(SaleDraft sale)
    {
        if (sale.AmountDue > MaxAmountWithoutCustomer && !CustomerRules.IsIdentified(sale))
        {
            return $"La venta con un monto superior a {MaxAmountWithoutCustomer} requieren un cliente";

        }
        else
        {
            return null;
        }
    }

    // Error del efectivo para cobrar, o null si es válido o el carrito está vacío.
    public static string? ValidateCash(SaleDraft sale) =>
        sale.Cart.IsEmpty ? null
        : sale.AmountTendered is null && !sale.PaysExactAmount ? MissingCashMessage
        : CashTender.Validate(sale.AmountDue, sale.AmountTendered);

    // Primer motivo por el que la venta todavía no se puede cobrar, o null.
    public static string? Validate(SaleDraft sale, int paymentMethodId)
    {
        string? detailsError = ValidateDetails(sale, paymentMethodId);
        if (detailsError != null)
        {
            return detailsError;
        }

        string? customerError = ValidateCustomerLimit(sale);
        if (customerError != null)
        {
            return customerError;
        }

        return ValidateCash(sale);
    }

    // Para verificar el total aún no hace falta el efectivo (el cliente todavía no paga),
    // pero un monto ya escrito debe ser correcto.
    public static string? ValidateForQuote(SaleDraft sale, int paymentMethodId) =>
        ValidateDetails(sale, paymentMethodId)
        ?? CashTender.Validate(sale.AmountDue, sale.AmountTendered);

    // Todo lo que debe estar correcto aparte del efectivo.
    static string? ValidateDetails(SaleDraft sale, int paymentMethodId) =>
        sale.Cart.IsEmpty ? "Agregue al menos un producto."
        : paymentMethodId <= 0 ? "Seleccione un método de pago."
        : CustomerRules.Validate(sale) ?? DiscountRules.Validate(sale);
}
