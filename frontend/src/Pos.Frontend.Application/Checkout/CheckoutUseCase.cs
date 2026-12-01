using Pos.Shared;

namespace Pos.Frontend.Application;

// Caso de uso: cobrar la venta en preparación. Solo coordina: comprueba las reglas,
// envía la venta y, si Odoo la confirma, deja todo listo para la siguiente.
public sealed class CheckoutUseCase(IPosApi api, SaleDraft sale, SaleSubmitter submitter)
{
    // Operación de cobro que quedó sin confirmar, o null.
    public Guid? PendingOperation => submitter.PendingOperation;

    // Pide a la API los totales oficiales sin registrar la venta.
    public async Task<ApiResult<SaleQuoteDto>> QuoteAsync(int paymentMethodId)
    {
        if (SaleRules.ValidateForQuote(sale, paymentMethodId) is string error)
            return ApiResult<SaleQuoteDto>.Fail(error);
        return await api.QuoteAsync(sale.ToRequest(paymentMethodId));
    }

    // Confirma el cobro.
    public async Task<CheckoutResult> ConfirmAsync(int paymentMethodId)
    {
        // Una operación pendiente se reintenta tal como se envió, sin volver a validarla.
        if (PendingOperation is null && SaleRules.Validate(sale, paymentMethodId) is string error)
            return new CheckoutResult(false, false, error, null);

        var result = await submitter.SubmitAsync(sale.ToRequest(paymentMethodId));
        if (result.Success)
            sale.Clear();
        return result;
    }

    // Descarta la venta actual y cualquier operación pendiente.
    public void Reset()
    {
        submitter.Forget();
        sale.Clear();
    }
}
