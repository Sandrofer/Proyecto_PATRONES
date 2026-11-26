using Microsoft.Extensions.DependencyInjection;
using Pos.Application.Auth;
using Pos.Application.Catalog;
using Pos.Application.Discounts;
using Pos.Application.Sales;

namespace Pos.Application;

public static class DependencyContainer
{
    // Registra en el contenedor de dependencias los casos de uso de la capa Application.
    public static IServiceCollection AddPosApplication(this IServiceCollection services)
    {
        // Constructor de ventas y catálogo de políticas de descuento.
        services.AddScoped<SaleBuilder>();
        services.AddSingleton<IDiscountPolicyCatalog, DiscountPolicyCatalog>();

        // Un caso de uso por cada puerto de entrada.
        services.AddScoped<ILoginInputPort, LoginInteractor>();
        services.AddScoped<ISearchProductsInputPort, SearchProductsInteractor>();
        services.AddScoped<IGetActiveSessionInputPort, GetActiveSessionInteractor>();
        services.AddScoped<IGetDiscountPoliciesInputPort, GetDiscountPoliciesInteractor>();
        services.AddScoped<IQuoteSaleInputPort, QuoteSaleInteractor>();
        services.AddScoped<IRegisterSaleInputPort, RegisterSaleInteractor>();
        services.AddScoped<IGetSalesHistoryInputPort, GetSalesHistoryInteractor>();
        services.AddScoped<IGetSaleDetailInputPort, GetSaleDetailInteractor>();
        services.AddScoped<Status.IGetSystemStatusInputPort, Status.GetSystemStatusInteractor>();
        services.AddScoped<Customers.IFindCustomerInputPort, Customers.FindCustomerInteractor>();
        return services;
    }
}
