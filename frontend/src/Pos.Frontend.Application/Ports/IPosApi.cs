using Pos.Shared;

namespace Pos.Frontend.Application;

// Puerto de salida hacia la API .NET. Se implementa sobre HTTP en Infrastructure; los
// casos de uso no saben que existe HttpClient.
public interface IPosApi
{
    Task<ApiResult<LoginResponse>> LoginAsync(LoginRequest request);
    Task<ApiResult<PagedResultDto<ProductDto>>> SearchProductsAsync(string? name, string? code, int page = 1);
    Task<ApiResult<PosSessionDto>> GetActiveSessionAsync();
    Task<ApiResult<IReadOnlyList<DiscountPolicyDto>>> GetDiscountPoliciesAsync();
    Task<ApiResult<SaleQuoteDto>> QuoteAsync(SaleRequest request);
    Task<ApiResult<SaleRegistrationDto>> RegisterSaleAsync(Guid idempotencyKey, SaleRequest request);
    Task<ApiResult<PagedResultDto<SaleSummaryDto>>> GetSalesAsync(SalesSearch search);
    Task<ApiResult<SaleDetailDto>> GetSaleAsync(int id);
    Task<ApiResult<CustomerDto>> FindCustomerAsync(string identification);
    Task<ApiResult<SystemStatusDto>> GetSystemStatusAsync();
}
