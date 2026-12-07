namespace Pos.Shared;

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
