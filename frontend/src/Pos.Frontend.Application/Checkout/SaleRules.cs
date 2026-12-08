using Pos.Frontend.Domain;

namespace Pos.Frontend.Application;

// Comprueba si la venta completa está lista para enviarse.
public static class SaleRules
{
    public const string MissingCashMessage = "Ingrese el efectivo recibido o pulse «Exacto».";

    // Error del efectivo para cobrar, o null si es válido o el carrito está vacío.
    public static string? ValidateCash(SaleDraft sale)
    {
        if (sale.Cart.IsEmpty)
            return null;
        if (sale.AmountTendered is null && !sale.PaysExactAmount)
            return MissingCashMessage;

        string? error = CashTender.Validate(sale.AmountDue, sale.AmountTendered);
        if (error != null)
            return error;

        if (!CustomerRules.IsIdentified(sale) && sale.Change > 20m)
            return "Para un vuelto mayor a $20 debe identificar al cliente.";

        return null;
    }

    // Primer motivo por el que la venta todavía no se puede cobrar, o null.
    public static string? Validate(SaleDraft sale, int paymentMethodId) =>
        ValidateDetails(sale, paymentMethodId) ?? ValidateCash(sale);

    // Para verificar el total aún no hace falta el efectivo (el cliente todavía no paga),
    // pero un monto ya escrito debe ser correcto.
    public static string? ValidateForQuote(SaleDraft sale, int paymentMethodId) =>
        ValidateDetails(sale, paymentMethodId)
        ?? CashTender.Validate(sale.AmountDue, sale.AmountTendered);

    // Todo lo que debe estar correcto aparte del efectivo.
    static string? ValidateDetails(SaleDraft sale, int paymentMethodId)
    {
        if (sale.Cart.IsEmpty)
            return "Agregue al menos un producto.";
        if (paymentMethodId <= 0)
            return "Seleccione un método de pago.";

        string? error = CustomerRules.Validate(sale) ?? DiscountRules.Validate(sale);
        if (error != null)
            return error;

        if (sale.ProvisionalDiscountPercent > 0 && sale.Cart.Lines.Count < 2)
            return "El descuento requiere al menos 2 productos distintos.";

        return null;
    }
}
