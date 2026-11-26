using Pos.Shared;

namespace Pos.Frontend.Application;

// Resultado de una llamada a la API: o un valor, o un error que la interfaz puede mostrar.
public sealed record ApiResult<T>(T? Value, string? Error, IReadOnlyDictionary<string, string[]>? FieldErrors = null, int? StatusCode = null)
{
    public bool IsSuccess => Error is null;

    // Verdadero cuando la solicitud pudo no llegar al servidor o se perdió su respuesta.
    public bool IsCommunicationFailure => StatusCode is null && Error is not null;

    // Crea un resultado exitoso.
    public static ApiResult<T> Ok(T value, int? statusCode = 200) => new(value, null, null, statusCode);
    // Crea un resultado con error (y, opcionalmente, los errores por campo).
    public static ApiResult<T> Fail(string error, IReadOnlyDictionary<string, string[]>? fields = null, int? statusCode = null) =>
        new(default, error, fields, statusCode);

    // Mensaje de error junto con el detalle de cada campo.
    public string FullError => FieldErrors is { Count: > 0 }
        ? $"{Error} {string.Join(" ", FieldErrors.Values.SelectMany(v => v))}"
        : Error ?? "";
}

// Puerto de salida hacia la API .NET. Se implementa sobre HTTP en Infrastructure; los
// casos de uso no saben que existe HttpClient.
public interface IPosApi
{
    Task<ApiResult<LoginResponse>> LoginAsync(LoginRequest request);
    Task<ApiResult<IReadOnlyList<ProductDto>>> SearchProductsAsync(string? name, string? code);
    Task<ApiResult<PosSessionDto>> GetActiveSessionAsync();
    Task<ApiResult<IReadOnlyList<DiscountPolicyDto>>> GetDiscountPoliciesAsync();
    Task<ApiResult<SaleQuoteDto>> QuoteAsync(SaleRequest request);
    Task<ApiResult<SaleRegistrationDto>> RegisterSaleAsync(Guid idempotencyKey, SaleRequest request);
    Task<ApiResult<IReadOnlyList<SaleSummaryDto>>> GetSalesAsync();
    Task<ApiResult<SaleDetailDto>> GetSaleAsync(int id);
    Task<ApiResult<CustomerDto>> FindCustomerAsync(string identification);
    Task<ApiResult<SystemStatusDto>> GetSystemStatusAsync();
}

// Sesión del cajero en el navegador (token y nombre).
public interface IAuthSession
{
    string? AccessToken { get; }
    string? OperatorName { get; }
    bool IsAuthenticated { get; }
    // Recupera la sesión guardada al abrir la aplicación.
    Task InitializeAsync();
    Task SignInAsync(LoginResponse response);
    Task SignOutAsync();
}
