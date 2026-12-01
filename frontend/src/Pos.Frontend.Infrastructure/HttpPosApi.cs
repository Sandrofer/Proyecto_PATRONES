using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Pos.Frontend.Application;
using Pos.Shared;

namespace Pos.Frontend.Infrastructure;

// Adaptador de IPosApi hacia la API REST .NET. Es la única clase del
// frontend que conoce las URL, los códigos de estado HTTP y ProblemDetails.
public sealed class HttpPosApi(HttpClient http, IAuthSession session, ConnectivityState? connectivity = null) : IPosApi
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // Inicio de sesión: es la única llamada que no lleva token.
    public Task<ApiResult<LoginResponse>> LoginAsync(LoginRequest request) =>
        SendAsync<LoginResponse>(HttpMethod.Post, ApiRoutes.Login, request, authenticated: false);

    // Búsqueda paginada de productos con los filtros de nombre y de código.
    public Task<ApiResult<PagedResultDto<ProductDto>>> SearchProductsAsync(string? name, string? code, int page = 1) =>
        SendAsync<PagedResultDto<ProductDto>>(HttpMethod.Get,
            $"{ApiRoutes.Products}?name={Escape(name)}&code={Escape(code)}&page={page}");

    // Sesión de caja abierta.
    public Task<ApiResult<PosSessionDto>> GetActiveSessionAsync() =>
        SendAsync<PosSessionDto>(HttpMethod.Get, ApiRoutes.ActiveSession);

    // Políticas de descuento (no necesita a Odoo).
    public Task<ApiResult<IReadOnlyList<DiscountPolicyDto>>> GetDiscountPoliciesAsync() =>
        SendAsync<IReadOnlyList<DiscountPolicyDto>>(HttpMethod.Get, ApiRoutes.DiscountPolicies, touchesOdoo: false);

    // La respuesta de estado la aplica SystemStatusUseCase; aquí solo se informa
    // un fallo de red (API caída).
    public Task<ApiResult<SystemStatusDto>> GetSystemStatusAsync() =>
        SendAsync<SystemStatusDto>(HttpMethod.Get, ApiRoutes.SystemStatus, touchesOdoo: false);

    // Cotización de la venta.
    public Task<ApiResult<SaleQuoteDto>> QuoteAsync(SaleRequest request) =>
        SendAsync<SaleQuoteDto>(HttpMethod.Post, ApiRoutes.SaleQuote, request);

    // Registro de la venta: se envía la clave de idempotencia en una cabecera.
    public Task<ApiResult<SaleRegistrationDto>> RegisterSaleAsync(Guid idempotencyKey, SaleRequest request) =>
        SendAsync<SaleRegistrationDto>(HttpMethod.Post, ApiRoutes.Sales, request,
            headers: r => r.Headers.Add(ApiRoutes.IdempotencyHeader, idempotencyKey.ToString()));

    // Historial de ventas paginado y filtrado.
    public Task<ApiResult<PagedResultDto<SaleSummaryDto>>> GetSalesAsync(SalesSearch search) =>
        SendAsync<PagedResultDto<SaleSummaryDto>>(HttpMethod.Get,
            $"{ApiRoutes.Sales}?page={search.Page}&receipt={Escape(search.Receipt)}" +
            $"&customer={Escape(search.Customer)}&cashier={Escape(search.Cashier)}");

    // Detalle de una venta.
    public Task<ApiResult<SaleDetailDto>> GetSaleAsync(int id) =>
        SendAsync<SaleDetailDto>(HttpMethod.Get, $"{ApiRoutes.Sales}/{id}");

    // Búsqueda de un cliente por cédula.
    public Task<ApiResult<CustomerDto>> FindCustomerAsync(string identification) =>
        SendAsync<CustomerDto>(HttpMethod.Get, $"{ApiRoutes.Customers}/{Uri.EscapeDataString(identification)}");

    // Prepara un texto para usarlo como parámetro de la URL.
    static string Escape(string? value) => Uri.EscapeDataString(value ?? "");

    // Envía la solicitud y además informa el resultado al estado de conexión, para que
    // el POS sepa de inmediato si la API u Odoo dejaron de responder.
    async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string url, object? body = null,
        bool authenticated = true, Action<HttpRequestMessage>? headers = null, bool touchesOdoo = true)
    {
        var result = await SendCoreAsync<T>(method, url, body, authenticated, headers);
        connectivity?.Observe(result.StatusCode, !result.IsSuccess, touchesOdoo);
        return result;
    }

    // Arma y envía la solicitud HTTP y traduce la respuesta a un ApiResult.
    async Task<ApiResult<T>> SendCoreAsync<T>(HttpMethod method, string url, object? body,
        bool authenticated, Action<HttpRequestMessage>? headers)
    {
        using var request = new HttpRequestMessage(method, url.TrimStart('/'));
        if (body is not null)
            request.Content = JsonContent.Create(body, options: Json);
        // El token de sesión viaja como Bearer en cada llamada autenticada.
        if (authenticated && session.AccessToken is { } token)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        headers?.Invoke(request);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // Sin conexión o tiempo agotado: la solicitud pudo no llegar a la API.
            return ApiResult<T>.Fail("No se pudo conectar con el servidor del POS. Verifique la red y que la API esté en ejecución.");
        }

        using (response)
        {
            int status = (int)response.StatusCode;
            if (response.IsSuccessStatusCode)
            {
                try
                {
                    if (await response.Content.ReadFromJsonAsync<T>(Json) is { } value)
                        return ApiResult<T>.Ok(value, status);
                }
                catch (Exception ex) when (ex is JsonException or NotSupportedException)
                {
                    // Cae en el mismo error que una respuesta vacía.
                }
                return ApiResult<T>.Fail("El servidor devolvió una respuesta que no se pudo interpretar.", statusCode: status);
            }

            // 401 con sesión iniciada: el token venció, se cierra la sesión.
            if (response.StatusCode == HttpStatusCode.Unauthorized && authenticated)
            {
                await session.SignOutAsync();
                return ApiResult<T>.Fail("Su sesión expiró. Inicie sesión nuevamente.", statusCode: status);
            }

            // Cualquier otro error: se lee el ProblemDetails de la API para mostrar su mensaje.
            var problem = await ReadProblemAsync(response);
            return ApiResult<T>.Fail(
                // Sin detalle se usa un mensaje propio: los títulos genéricos del servidor vienen en inglés.
                problem?.Detail ?? DefaultMessage(response.StatusCode),
                problem?.Errors,
                status);
        }
    }

    // Lee el cuerpo de error (ProblemDetails); si no es JSON válido, devuelve null.
    static async Task<Problem?> ReadProblemAsync(HttpResponseMessage response)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<Problem>(Json);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return null;
        }
    }

    // Mensaje por defecto cuando la API no devolvió uno.
    static string DefaultMessage(HttpStatusCode status) => status switch
    {
        HttpStatusCode.TooManyRequests => "Demasiados intentos. Espere un minuto.",
        HttpStatusCode.NotFound => "El recurso solicitado no existe.",
        >= HttpStatusCode.InternalServerError => "El servidor del POS tuvo un error. Intente de nuevo.",
        _ => $"La solicitud falló ({(int)status})."
    };

    // Forma del error que devuelve la API (ProblemDetails).
    sealed record Problem(string? Title, string? Detail, int? Status, Dictionary<string, string[]>? Errors);
}
