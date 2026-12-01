using Pos.Frontend.Domain;
using Pos.Shared;

namespace Pos.Frontend.Application;

// Caso de uso: iniciar sesión. Devuelve un mensaje de error o null si todo salió bien.
public sealed class LoginUseCase(IPosApi api, IAuthSession session)
{
    public async Task<string?> ExecuteAsync(string username, string password)
    {
        // Validaciones inmediatas antes de llamar a la API.
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return "Ingrese usuario y contraseña.";
        if (InputRules.ValidateUsername(username) is string usernameError)
            return usernameError;

        var result = await api.LoginAsync(new LoginRequest(username.Trim(), password));
        if (!result.IsSuccess)
            return result.Error;

        // Con la respuesta correcta se guarda la sesión (token y nombre del cajero).
        await session.SignInAsync(result.Value!);
        return null;
    }
}

// Convierte el producto que llega de la API en el producto que usa el carrito.
public static class ProductMapping
{
    public static CartProduct ToCartProduct(this ProductDto p) =>
        new(p.Id, p.Name, p.Code, p.UnitPrice, p.TaxPercent, p.TaxIncludedInPrice, p.QuantityAvailable);
}

// Resultado de intentar cobrar: si salió bien, si quedó incierto, el mensaje y el registro de Odoo.
public sealed record CheckoutResult(bool Success, bool Uncertain, string Message, SaleRegistrationDto? Registration);

// Coordina la venta en preparación: el carrito, el descuento y la
// confirmación. Mantiene la misma Idempotency-Key hasta que Odoo da una
// respuesta definitiva, así que reintentar nunca registra una segunda venta.
public sealed class CheckoutUseCase(IPosApi api)
{
    public Cart Cart { get; } = new();
    // Código de la política de descuento elegida ("NONE" = sin descuento).
    public string DiscountPolicyCode { get; set; } = "NONE";
    public decimal? DiscountPercent { get; set; }
    // Efectivo entregado por el cliente; null = monto exacto.
    public decimal? AmountTendered { get; set; }

    // Total a cobrar con el descuento que eligió el cajero (si es válido).
    public decimal AmountDue => Cart.CalculateTotals(ProvisionalDiscountPercent).Total;
    // Vuelto que se debe devolver al cliente.
    public decimal Change => CashTender.Change(AmountDue, AmountTendered);
    // Error del efectivo recibido, o null si es válido o el carrito está vacío.
    public string? ValidateCash() => Cart.IsEmpty ? null : CashTender.Validate(AmountDue, AmountTendered);
    // Identificador de la operación de cobro en curso (se conserva para poder reintentar).
    public Guid? PendingOperation { get; private set; }

    // Políticas publicadas por la API, con sus condiciones (monto mínimo,
    // cliente identificado, porcentaje máximo).
    public IReadOnlyList<DiscountPolicyDto> Policies { get; set; } = [];
    public DiscountPolicyDto? SelectedPolicy =>
        Policies.FirstOrDefault(p => string.Equals(p.Code, DiscountPolicyCode, StringComparison.OrdinalIgnoreCase));

    // Cliente: CustomerRequired = "Con cédula" seleccionado; si no, consumidor final.
    public bool CustomerRequired { get; set; }
    public string CustomerIdentification { get; set; } = "";
    public string CustomerName { get; set; } = "";
    // Hay datos de cliente escritos (cédula o nombre).
    public bool HasCustomer => !string.IsNullOrWhiteSpace(CustomerIdentification) || !string.IsNullOrWhiteSpace(CustomerName);
    bool HasValidCustomer => (CustomerRequired || HasCustomer) && ValidateCustomer() is null;

    // Devuelve un mensaje de error o null cuando los datos del cliente son aceptables.
    public string? ValidateCustomer()
    {
        if (!CustomerRequired && !HasCustomer)
            return null;
        if (string.IsNullOrWhiteSpace(CustomerIdentification))
            return "Ingrese la cédula del cliente o elija «Consumidor final».";
        if (!Cedula.IsValid(CustomerIdentification.Trim()))
            return "La cédula no es válida (10 dígitos, provincia y dígito verificador).";
        return InputRules.ValidatePersonName(CustomerName);
    }

    // Las mismas condiciones que aplica la API (RN-04, RF-08), comprobadas antes de llamarla
    // para que el cajero vea el motivo de inmediato. La API las comprueba de nuevo.
    public string? ValidateDiscount()
    {
        if (string.Equals(DiscountPolicyCode, "NONE", StringComparison.OrdinalIgnoreCase))
            return null;
        var policy = SelectedPolicy;
        if (policy is null)
            return "La política de descuento seleccionada no está disponible.";

        // Si la política pide un porcentaje: debe existir, ser mayor que cero,
        // tener máximo 2 decimales y no superar el máximo autorizado.
        if (policy.RequiresPercent)
        {
            if (DiscountPercent is not decimal percent)
                return "Indique el porcentaje del descuento.";
            if (percent <= 0)
                return "El porcentaje de descuento debe ser mayor que cero.";
            if (!InputRules.HasValidDecimals(percent))
                return "El porcentaje de descuento admite como máximo 2 decimales.";
            if (policy.MaxPercent is decimal max && percent > max)
                return $"El descuento máximo autorizado es {max:0.##} %.";
        }

        // Si la política exige una compra mínima.
        decimal amount = Cart.CalculateTotals().Total;
        if (policy.MinimumAmount is decimal minimum && amount < minimum)
            return $"Este descuento requiere una compra mínima de $ {minimum:N2} (total actual $ {amount:N2}).";

        // Si la política exige identificar al cliente con su cédula.
        if (policy.RequiresIdentifiedCustomer && !HasValidCustomer)
            return "Este descuento requiere identificar al cliente con su cédula (elija «Con cédula»).";

        return null;
    }

    // Porcentaje usado para el total provisional: solo cuando el descuento es válido.
    public decimal ProvisionalDiscountPercent =>
        Cart.IsEmpty || ValidateDiscount() is not null || SelectedPolicy is not { } p ? 0m
        : p.RequiresPercent ? DiscountPercent ?? 0m
        : p.MaxPercent ?? 0m;

    // Primer motivo por el que la venta todavía no se puede enviar, o null.
    public string? ValidateBeforeSending(int paymentMethodId) =>
        Cart.IsEmpty ? "Agregue al menos un producto."
        : paymentMethodId <= 0 ? "Seleccione un método de pago."
        : ValidateCustomer() ?? ValidateDiscount() ?? ValidateCash();

    // Arma la solicitud que se envía a la API: solo ids y cantidades, nunca precios.
    public SaleRequest BuildRequest(int paymentMethodId) => new(
        Cart.Lines.Select(l => new SaleLineRequest(l.Product.Id, l.Quantity)).ToList(),
        DiscountPolicyCode,
        DiscountPercent,
        paymentMethodId,
        HasCustomer ? new SaleCustomerRequest(CustomerIdentification.Trim(), CustomerName.Trim()) : null,
        AmountTendered);

    // Pide a la API los totales oficiales sin registrar la venta.
    public async Task<ApiResult<SaleQuoteDto>> QuoteAsync(int paymentMethodId)
    {
        if (ValidateBeforeSending(paymentMethodId) is string error)
            return ApiResult<SaleQuoteDto>.Fail(error);
        return await api.QuoteAsync(BuildRequest(paymentMethodId));
    }

    // Confirma el cobro: envía la venta a la API con una clave de idempotencia.
    public async Task<CheckoutResult> ConfirmAsync(int paymentMethodId)
    {
        // Una operación pendiente se reintenta exactamente como se envió.
        if (PendingOperation is null && ValidateBeforeSending(paymentMethodId) is string error)
            return new CheckoutResult(false, false, error, null);

        PendingOperation ??= Guid.NewGuid();
        var result = await api.RegisterSaleAsync(PendingOperation.Value, BuildRequest(paymentMethodId));

        if (!result.IsSuccess)
        {
            // Si la respuesta no asegura que se rechazó, no se puede saber si Odoo la registró:
            // se conserva la clave y un reintento no puede duplicar la venta.
            if (!IsDefinitiveRejection(result.StatusCode))
                return new CheckoutResult(false, true,
                    $"{result.Error} No se sabe con certeza si la venta se registró. Pulse «Reintentar»: no se duplicará.", null);

            // Rechazo definitivo: el siguiente intento es una operación nueva.
            PendingOperation = null;
            return new CheckoutResult(false, false, result.FullError, null);
        }

        var registration = result.Value!;
        if (registration.Outcome == SaleRegistrationOutcome.Uncertain)
            return new CheckoutResult(false, true, registration.Message, registration);
        // Sin la orden de Odoo no hay confirmación, aunque la respuesta parezca correcta.
        if (!IsConfirmed(registration))
            return new CheckoutResult(false, true,
                "No se recibió la confirmación de Odoo. Pulse «Reintentar»: no se duplicará.", null);

        // Venta registrada: se limpia todo para empezar una venta nueva.
        PendingOperation = null;
        Cart.Clear();
        DiscountPolicyCode = "NONE";
        DiscountPercent = null;
        AmountTendered = null;
        CustomerIdentification = "";
        CustomerName = "";
        CustomerRequired = false;
        return new CheckoutResult(true, false, registration.Message, registration);
    }

    // Únicos códigos con los que la API asegura que la venta no se registró. Cualquier otro
    // (sin respuesta, 401, 408, 409, 429, 5xx o una respuesta ilegible) deja la duda abierta.
    static bool IsDefinitiveRejection(int? statusCode) => statusCode is 400 or 403 or 404 or 422;

    static bool IsConfirmed(SaleRegistrationDto registration) =>
        registration.Outcome is SaleRegistrationOutcome.Registered or SaleRegistrationOutcome.AlreadyRegistered
        && registration.OrderId is > 0;

    // Descarta la venta actual y cualquier operación pendiente.
    public void Reset()
    {
        PendingOperation = null;
        Cart.Clear();
        DiscountPolicyCode = "NONE";
        DiscountPercent = null;
        AmountTendered = null;
        CustomerIdentification = "";
        CustomerName = "";
        CustomerRequired = false;
    }
}
