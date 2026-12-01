using Microsoft.Extensions.DependencyInjection;
using Pos.Frontend.Application;

namespace Pos.Frontend.Infrastructure;

public static class DependencyContainer
{
    // Registra en el contenedor de dependencias todo lo que necesita el frontend.
    public static IServiceCollection AddPosFrontend(this IServiceCollection services, Uri apiBaseUrl)
    {
        // Sesión del cajero (se registra también bajo su interfaz).
        services.AddSingleton<BrowserAuthSession>();
        services.AddSingleton<IAuthSession>(sp => sp.GetRequiredService<BrowserAuthSession>());
        // Estado de la conexión y cliente HTTP hacia la API (30 s de tiempo máximo).
        services.AddSingleton<ConnectivityState>();
        services.AddSingleton<IPosApi>(sp => new HttpPosApi(
            new HttpClient { BaseAddress = apiBaseUrl, Timeout = TimeSpan.FromSeconds(30) },
            sp.GetRequiredService<IAuthSession>(),
            sp.GetRequiredService<ConnectivityState>()));
        services.AddSingleton<SystemStatusUseCase>();

        // Casos de uso de la interfaz.
        services.AddSingleton<LoginUseCase>();
        // La venta en preparación es única y sobrevive al cambiar de pantalla.
        services.AddSingleton<SaleDraft>();
        services.AddSingleton<SaleSubmitter>();
        services.AddSingleton<CheckoutUseCase>();
        services.AddSingleton<CustomerLookupUseCase>();
        return services;
    }
}
