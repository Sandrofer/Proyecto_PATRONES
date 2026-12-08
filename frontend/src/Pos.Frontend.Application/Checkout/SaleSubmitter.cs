using Pos.Shared;

namespace Pos.Frontend.Application;

// Envía una venta sin riesgo de duplicarla (RN-08): conserva la misma Idempotency-Key
// hasta que la API da una respuesta definitiva, e interpreta esa respuesta.
public sealed class SaleSubmitter(IPosApi api)
{
    // Identificador de la operación de cobro en curso (se conserva para poder reintentar).
    public Guid? PendingOperation { get; private set; }

    public async Task<CheckoutResult> SubmitAsync(SaleRequest request)
    {
        PendingOperation ??= Guid.NewGuid();
        var result = await api.RegisterSaleAsync(PendingOperation.Value, request);

        if (!result.IsSuccess)
        {
            // Si la respuesta no asegura que se rechazó, no se puede saber si Odoo la registró:
            // se conserva la clave y un reintento no puede duplicar la venta.
            if (!IsDefinitiveRejection(result.StatusCode))
                return new CheckoutResult(false, true,
                    $"{result.Error} No se sabe con certeza si la venta se registró. Pulse «Reintentar»: no se duplicará.", null);

            // Rechazo definitivo: el siguiente intento es una operación nueva.
            Forget();
            return new CheckoutResult(false, false, result.FullError, null);
        }

        var registration = result.Value!;
        if (registration.Outcome == SaleRegistrationOutcome.Uncertain || registration.Outcome == SaleRegistrationOutcome.Blocked)
            return new CheckoutResult(false, true, registration.Message, registration);
        // Sin la orden de Odoo no hay confirmación, aunque la respuesta parezca correcta.
        if (!IsConfirmed(registration))
            return new CheckoutResult(false, true,
                "No se recibió la confirmación de Odoo. Pulse «Reintentar»: no se duplicará.", null);

        Forget();
        return new CheckoutResult(true, false, registration.Message, registration);
    }

    // Abandona la operación pendiente.
    public void Forget() => PendingOperation = null;

    // Únicos códigos con los que la API asegura que la venta no se registró. Cualquier otro
    // (sin respuesta, 401, 408, 409, 429, 5xx o una respuesta ilegible) deja la duda abierta.
    static bool IsDefinitiveRejection(int? statusCode) => statusCode is 400 or 403 or 404 or 422;

    static bool IsConfirmed(SaleRegistrationDto registration) =>
        registration.Outcome is SaleRegistrationOutcome.Registered or SaleRegistrationOutcome.AlreadyRegistered
        && registration.OrderId is > 0;
}
