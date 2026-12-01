using Pos.Application.Ports;
using Pos.Domain;
using Pos.Domain.Sales;
using Pos.Shared;

namespace Pos.Application.Sales;

// Registra una venta con su pago en efectivo en Odoo.
// Garantías: nunca se informa éxito sin la confirmación de Odoo (RN-07)
// y una solicitud repetida nunca crea una segunda orden (RN-08).
public sealed class RegisterSaleInteractor(
    ISaleRegistry registry,
    IPosSessionGateway sessions,
    SaleBuilder saleBuilder,
    IIdempotencyStore idempotencyStore,
    ICurrentOperator currentOperator) : IRegisterSaleInputPort
{
    // Controla la idempotencia alrededor del registro: reclama la clave, registra
    // y guarda el resultado (o libera la clave si falló o quedó incierto).
    public async Task<SaleRegistrationDto> HandleAsync(Guid idempotencyKey, SaleRequest request, CancellationToken ct)
    {
        if (idempotencyKey == Guid.Empty)
            throw ValidationException.For(ApiRoutes.IdempotencyHeader,
                "Falta el identificador único de la operación (Idempotency-Key).");

        // Si la clave ya se completó se devuelve el resultado guardado; si está en curso, se rechaza.
        var claim = idempotencyStore.Claim(idempotencyKey);
        if (claim.Status == IdempotencyClaimStatus.Completed)
            return claim.CompletedResult! with { Outcome = SaleRegistrationOutcome.AlreadyRegistered };
        if (claim.Status == IdempotencyClaimStatus.InProgress)
            throw new OperationInProgressException();

        try
        {
            var result = await RegisterAsync(idempotencyKey, request, ct);
            // Un resultado incierto no se guarda como completado: se libera para poder consultar de nuevo.
            if (result.Outcome == SaleRegistrationOutcome.Uncertain)
                idempotencyStore.Release(idempotencyKey);
            else
                idempotencyStore.Complete(idempotencyKey, result);
            return result;
        }
        catch
        {
            idempotencyStore.Release(idempotencyKey);
            throw;
        }
    }

    // Flujo del registro: verifica si ya existe, comprueba sesión y pago, arma y
    // confirma la venta, valida el efectivo y la envía a Odoo.
    async Task<SaleRegistrationDto> RegisterAsync(Guid reference, SaleRequest request, CancellationToken ct)
    {
        // Un intento anterior (quizá incierto, quizá antes de un reinicio) pudo
        // haber creado ya la orden: Odoo es la fuente de la verdad.
        var existing = await registry.FindOrderByReferenceAsync(reference, ct);
        if (existing is not null)
            return Registered(existing, SaleRegistrationOutcome.AlreadyRegistered,
                "La venta ya estaba registrada en Odoo; no se creó otra.");

        // Debe haber una sesión de caja abierta.
        var session = await sessions.GetActiveSessionAsync(ct);
        if (session is null || !session.IsOpen)
            throw ValidationException.For("session",
                "No hay una sesión POS abierta en Odoo. Abra una sesión antes de vender.");

        // El método de pago debe existir en la sesión y ser efectivo.
        var paymentMethod = session.PaymentMethods.FirstOrDefault(m => m.Id == request.PaymentMethodId);
        if (paymentMethod is null)
            throw ValidationException.For("paymentMethodId",
                "El método de pago no está configurado en la sesión POS abierta.");
        if (!paymentMethod.IsCash)
            throw ValidationException.For("paymentMethodId",
                "Solo se admite el pago en efectivo en esta versión del POS.");

        // Se construye la venta con precios reales de Odoo y se confirma (RN-01, RN-05).
        var sale = await saleBuilder.BuildAsync(reference, request, ct);
        try
        {
            sale.Confirm();
        }
        catch (DomainException ex)
        {
            throw ValidationException.For("sale", ex.Message);
        }

        // Se valida el efectivo recibido contra el total real calculado por el servidor.
        var totals = sale.CalculateTotals();

        // Regla de negocio: una venta con número PAR de productos distintos (líneas) y total mayor a $ 200 queda BLOQUEADA.
        // Se guarda en Odoo como borrador sin pago; un administrador la desbloquea allí (botón "Payment").
        int products = totals.Lines.Count;
        if (products % 2 == 0 && totals.AmountTotal > 200m)
        {
            string reason = $"Venta bloqueada: el número de productos ({products}) es par y el total ($ {totals.AmountTotal:N2}) supera $ 200.";
            var blocked = await registry.SubmitBlockedOrderAsync(
                new OrderSubmission(sale, totals, session, paymentMethod, currentOperator.Name, currentOperator.OdooUserId),
                reason, ct);
            throw ValidationException.For("sale",
                $"{reason} Quedó en Odoo como borrador (orden n.º {blocked.Id}); un administrador debe desbloquearla.");
        }

        CashTender cash;
        try
        {
            cash = CashTender.Create(totals.AmountTotal, request.AmountTendered);
        }
        catch (DomainException ex)
        {
            throw ValidationException.For("amountTendered", ex.Message);
        }

        var submission = new OrderSubmission(sale, totals, session, paymentMethod,
            currentOperator.Name, currentOperator.OdooUserId, cash);

        try
        {
            var order = await registry.SubmitPaidOrderAsync(submission, ct);
            return Registered(order, SaleRegistrationOutcome.Registered, "Venta y pago registrados en Odoo.");
        }
        catch (ExternalServiceUnavailableException)
        {
            // No se sabe si la orden llegó a Odoo: se consulta antes de responder.
            return await VerifyAfterCommunicationFailureAsync(reference, ct);
        }
    }

    // La solicitud pudo o no haber llegado a Odoo. Se consulta a Odoo una vez; si
    // todavía no responde, se informa un resultado incierto en lugar de éxito (RN-07).
    async Task<SaleRegistrationDto> VerifyAfterCommunicationFailureAsync(Guid reference, CancellationToken ct)
    {
        try
        {
            var order = await registry.FindOrderByReferenceAsync(reference, ct);
            if (order is not null)
                return Registered(order, SaleRegistrationOutcome.Registered,
                    "Venta y pago registrados en Odoo (confirmado después de un fallo de comunicación).");
        }
        catch (ExternalServiceUnavailableException)
        {
            // Odoo sigue sin responder: se continúa hacia el resultado incierto.
        }

        return new SaleRegistrationDto(
            SaleRegistrationOutcome.Uncertain,
            "No se pudo confirmar el registro en Odoo. NO cobre de nuevo: reintente la consulta con la misma operación.",
            null, null, null, null);
    }

    // Convierte la orden confirmada por Odoo en la respuesta que ve el cajero.
    static SaleRegistrationDto Registered(RegisteredOrder order, SaleRegistrationOutcome outcome, string message) =>
        new(outcome, message, order.Id, order.Name, order.State, order.AmountTotal, order.AmountReturn);
}
