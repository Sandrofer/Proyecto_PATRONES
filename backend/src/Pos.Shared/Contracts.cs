namespace Pos.Shared;

// Contratos compartidos por la API .NET y el frontend Blazor.
// Solo describen los datos que viajan por HTTP; no contienen comportamiento.

// Rutas de la API y nombre de la cabecera de idempotencia.
public static class ApiRoutes
{
    public const string Customers = "/api/customers";
    public const string Login = "/api/auth/login";
    public const string Products = "/api/products";
    public const string ActiveSession = "/api/pos/sessions/active";
    public const string DiscountPolicies = "/api/discount-policies";
    public const string SaleQuote = "/api/sales/quote";
    public const string Sales = "/api/sales";
    public const string SystemStatus = "/api/status";
    public const string IdempotencyHeader = "Idempotency-Key";
}

// Una página de resultados: los elementos visibles y cuántos hay en total.
public sealed record PagedResultDto<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    // Siempre hay al menos una página, aunque esté vacía.
    public int TotalPages => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
}

// Salud de la integración vista desde la API (Odoo alcanzable, sesión de caja abierta).
public sealed record SystemStatusDto(bool OdooAvailable, bool SessionOpen, string? SessionName, string Message, DateTime CheckedAtUtc);

// Datos del emisor que se imprimen en el comprobante de venta (leídos de la compañía de Odoo).
public sealed record CompanyDto(string Name, string? Vat, string? Street, string? City, string? Phone, string? Email);

// Credenciales que envía el cajero para iniciar sesión.
public sealed record LoginRequest(string Username, string Password);

// Respuesta del inicio de sesión: token, cuándo vence, nombre del cajero y si es Administrador.
public sealed record LoginResponse(string AccessToken, DateTime ExpiresAtUtc, string OperatorName,
    bool IsAdministrator = false);

// Producto que ve el navegador: precio, IVA, stock disponible e imagen.
public sealed record ProductDto(
    int Id,
    string Name,
    string? Code,
    decimal UnitPrice,
    decimal TaxPercent,
    bool TaxIncludedInPrice,
    decimal? QuantityAvailable,
    string? ImageDataUrl);

// Método de pago de la sesión; IsCash indica si es efectivo.
public sealed record PaymentMethodDto(int Id, string Name, bool IsCash);

// Sesión de caja abierta con sus métodos de pago.
public sealed record PosSessionDto(
    int Id,
    string Name,
    string State,
    int ConfigId,
    string ConfigName,
    IReadOnlyList<PaymentMethodDto> PaymentMethods);

// MinimumAmount / RequiresIdentifiedCustomer permiten que el navegador avise antes de llamar a la API.
public sealed record DiscountPolicyDto(string Code, string Description, bool RequiresPercent, decimal? MaxPercent,
    decimal? MinimumAmount = null, bool RequiresIdentifiedCustomer = false);

// Una línea de la solicitud de venta: solo producto y cantidad (el precio nunca viene del navegador).
public sealed record SaleLineRequest(int ProductId, decimal Quantity);

// Solicitud de venta o de cotización.
public sealed record SaleRequest(
    IReadOnlyList<SaleLineRequest> Lines,
    string? DiscountPolicyCode,
    decimal? DiscountPercent,
    int PaymentMethodId,
    // null = consumidor final.
    SaleCustomerRequest? Customer = null,
    // Efectivo entregado por el cliente; null = monto exacto (sin vuelto).
    decimal? AmountTendered = null);

// Cliente identificado con una cédula ecuatoriana.
public sealed record SaleCustomerRequest(string Identification, string Name);

// Cliente encontrado en Odoo.
public sealed record CustomerDto(int Id, string Identification, string Name);

// Línea de una cotización con sus importes calculados por el servidor.
public sealed record SaleLineQuoteDto(
    int ProductId,
    string ProductName,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountPercent,
    decimal SubtotalWithoutTax,
    decimal SubtotalWithTax);

// Cotización: totales oficiales calculados por el servidor.
public sealed record SaleQuoteDto(
    IReadOnlyList<SaleLineQuoteDto> Lines,
    decimal DiscountPercent,
    decimal AmountUntaxed,
    decimal AmountTax,
    decimal AmountTotal);

// Resultado de registrar una venta.
public enum SaleRegistrationOutcome
{
    // Odoo confirmó la orden y el pago.
    Registered,
    // La misma Idempotency-Key ya estaba registrada; no se creó una orden nueva.
    AlreadyRegistered,
    // Odoo no respondió a tiempo: el resultado es desconocido, reintente con la misma clave.
    Uncertain
}

// Respuesta de registrar una venta: resultado, mensaje y datos de la orden de Odoo.
public sealed record SaleRegistrationDto(
    SaleRegistrationOutcome Outcome,
    string Message,
    int? OrderId,
    string? OrderName,
    string? State,
    decimal? AmountTotal,
    // Vuelto entregado al cliente, tal como lo guarda Odoo.
    decimal? Change = null);

// Resumen de una venta para el historial.
public sealed record SaleSummaryDto(
    int Id,
    string Name,
    DateTime DateOrderUtc,
    string State,
    decimal AmountTotal,
    string? SessionName,
    string? CashierName,
    string? CustomerName = null);

// Línea del detalle de una venta.
public sealed record SaleDetailLineDto(
    string ProductName,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountPercent,
    decimal SubtotalWithoutTax,
    decimal SubtotalWithTax);

// IsChange = la línea negativa que Odoo guarda por el vuelto devuelto en efectivo.
public sealed record SalePaymentDto(string PaymentMethodName, decimal Amount, bool IsChange = false);

// Detalle completo de una venta: cabecera, cliente, importes, líneas, pagos y datos de la compañía.
public sealed record SaleDetailDto(
    int Id,
    string Name,
    DateTime DateOrderUtc,
    string State,
    string? SessionName,
    string? CashierName,
    string? CustomerName,
    string? CustomerIdentification,
    decimal AmountTax,
    decimal AmountTotal,
    decimal AmountPaid,
    IReadOnlyList<SaleDetailLineDto> Lines,
    IReadOnlyList<SalePaymentDto> Payments,
    decimal AmountReturn = 0,
    CompanyDto? Company = null);
