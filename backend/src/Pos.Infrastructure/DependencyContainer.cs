using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Pos.Application.Ports;
using Pos.Domain.Discounts;
using Pos.Infrastructure.Idempotency;
using Pos.Infrastructure.Odoo;
using Pos.Infrastructure.Security;

namespace Pos.Infrastructure;

// Opciones de las políticas de descuento (sección "Discounts" de la configuración).
public sealed class DiscountOptions
{
    public const string Section = "Discounts";
    // Máximo del descuento manual, en %.
    public decimal ManualMaxPercent { get; set; } = 10m;
    // Compra mínima para el descuento por volumen.
    public decimal VolumeMinimumAmount { get; set; } = 100m;
    // Porcentaje del descuento por volumen.
    public decimal VolumePercent { get; set; } = 5m;
    // Porcentaje del descuento de estudiante.
    public decimal StudentPercent { get; set; } = 10m;
}

public static class DependencyContainer
{
    // Registra en el contenedor de dependencias los adaptadores de la capa Infrastructure.
    public static IServiceCollection AddPosInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // Opciones obligatorias: si faltan (API key, id del POS, clave del JWT), la API no arranca.
        services.AddOptions<OdooOptions>().Bind(configuration.GetSection(OdooOptions.Section))
            .Validate(o => !string.IsNullOrWhiteSpace(o.ApiKey), "Odoo:ApiKey no está configurada (use user-secrets o variables de entorno).")
            .Validate(o => o.PosConfigId > 0, "Odoo:PosConfigId no está configurado.")
            .ValidateOnStart();
        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.Section))
            .Validate(o => o.SigningKey.Length >= 32, "Jwt:SigningKey debe tener al menos 32 caracteres.")
            .ValidateOnStart();
        services.Configure<DiscountOptions>(configuration.GetSection(DiscountOptions.Section));

        // Cliente HTTP hacia Odoo con su dirección base y su tiempo máximo de espera.
        services.AddHttpClient<OdooJson2Client>((sp, http) =>
        {
            var odoo = sp.GetRequiredService<IOptions<OdooOptions>>().Value;
            http.BaseAddress = new Uri(odoo.BaseUrl.TrimEnd('/') + "/");
            http.Timeout = TimeSpan.FromSeconds(odoo.TimeoutSeconds);
        })
        // Sin cookies: el inicio de sesión de un cajero no debe dejar una sesión de Odoo
        // que se mezcle con las llamadas hechas con la API key.
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseCookies = false });
        // Un adaptador de Odoo por responsabilidad, cada uno tras su propio puerto.
        services.AddScoped<ICatalogGateway, OdooCatalogGateway>();
        services.AddScoped<IPosSessionGateway, OdooPosSessionGateway>();
        services.AddScoped<ISaleRegistry, OdooSaleRegistry>();
        services.AddScoped<ISalesHistoryGateway, OdooSalesHistoryGateway>();
        services.AddScoped<OdooCustomerGateway>();
        services.AddScoped<ICustomerGateway>(sp => sp.GetRequiredService<OdooCustomerGateway>());
        services.AddScoped<OdooCompanyReader>();
        services.AddSingleton<IIdempotencyStore, InMemoryIdempotencyStore>();

        // Estrategias de descuento. Registrar una nueva IDiscountPolicy es el único
        // cambio necesario para ofrecer un descuento nuevo (P10).
        services.AddSingleton<IDiscountPolicy, NoDiscountPolicy>();
        services.AddSingleton<IDiscountPolicy>(sp =>
            new ManualPercentageDiscountPolicy(sp.GetRequiredService<IOptions<DiscountOptions>>().Value.ManualMaxPercent));
        services.AddSingleton<IDiscountPolicy>(sp =>
            new StudentDiscountPolicy(sp.GetRequiredService<IOptions<DiscountOptions>>().Value.StudentPercent));
        services.AddSingleton<IDiscountPolicy>(sp =>
        {
            var d = sp.GetRequiredService<IOptions<DiscountOptions>>().Value;
            return new VolumeDiscountPolicy(d.VolumeMinimumAmount, d.VolumePercent);
        });

        // Seguridad: acceso al contexto HTTP, directorio de cajeros (Odoo), emisor de tokens y cajero actual.
        services.AddHttpContextAccessor();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<LoginAttempts>();
        services.AddScoped<IOperatorDirectory, OdooOperatorDirectory>();
        services.AddSingleton<ITokenIssuer, JwtTokenIssuer>();
        services.AddScoped<ICurrentOperator, HttpContextCurrentOperator>();
        return services;
    }
}
