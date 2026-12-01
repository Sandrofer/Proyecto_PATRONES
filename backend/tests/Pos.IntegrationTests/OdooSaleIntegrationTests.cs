using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Pos.Application.Discounts;
using Pos.Application.Ports;
using Pos.Application.Sales;
using Pos.Domain.Discounts;
using Pos.Infrastructure.Idempotency;
using Pos.Infrastructure.Odoo;
using Pos.Shared;

namespace Pos.IntegrationTests;

// Se ejecuta solo cuando POS_RUN_INTEGRATION=1, porque crea una venta real en Odoo.
public sealed class OdooFactAttribute : FactAttribute
{
    public OdooFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("POS_RUN_INTEGRATION") != "1")
            Skip = "Prueba con Odoo real: ejecute con POS_RUN_INTEGRATION=1 y Odoo en marcha.";
    }
}

// P09: registrar y verificar en Odoo una venta de dos productos pagada en efectivo,
// pasando por el caso de uso real y el adaptador real de Odoo (sin dobles de prueba).
public class OdooSaleIntegrationTests
{
    // Cajero falso para la prueba.
    sealed class TestOperator : ICurrentOperator
    {
        public string Name => "prueba-integracion";
        public int? OdooUserId => null;
        public bool IsAdministrator => false;
    }

    // Los adaptadores que usa la prueba.
    sealed record Odoo(OdooCatalogGateway Catalog, OdooPosSessionGateway Sessions, OdooSaleRegistry Registry,
        OdooSalesHistoryGateway History);

    // Crea los adaptadores reales de Odoo usando la configuración y los secretos de la API.
    static Odoo CreateOdoo()
    {
        var config = new ConfigurationBuilder()
            .AddUserSecrets("pos-odoo-api-2026")   // los mismos secretos que Pos.Api
            .AddEnvironmentVariables()
            .Build();
        var odoo = new OdooOptions();
        config.GetSection(OdooOptions.Section).Bind(odoo);
        var options = Options.Create(odoo);

        var http = new HttpClient
        {
            BaseAddress = new Uri(odoo.BaseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(odoo.TimeoutSeconds)
        };
        var client = new OdooJson2Client(http, options, NullLogger<OdooJson2Client>.Instance);
        return new Odoo(new OdooCatalogGateway(client), new OdooPosSessionGateway(client, options),
            new OdooSaleRegistry(client, new OdooCustomerGateway(client)),
            new OdooSalesHistoryGateway(client, new OdooCompanyReader(client), options));
    }

    [OdooFact]
    public async Task P09_Registers_a_two_product_cash_sale_in_Odoo_and_does_not_duplicate_it()
    {
        var odooApi = CreateOdoo();
        var builder = new SaleBuilder(odooApi.Catalog, odooApi.Sessions, new DiscountPolicyCatalog([new NoDiscountPolicy()]));
        var session = await odooApi.Sessions.GetActiveSessionAsync(default);
        Assert.NotNull(session);
        Assert.True(session.IsOpen, "La sesión POS debe estar abierta.");
        var cash = session.PaymentMethods.First(m => m.IsCash);

        var products = (await odooApi.Catalog.SearchProductsAsync(null, null, new PageRequest(1, 10), default)).Items.Take(2).ToList();
        Assert.Equal(2, products.Count);

        var useCase = new RegisterSaleInteractor(
            odooApi.Registry,
            odooApi.Sessions,
            builder,
            new InMemoryIdempotencyStore(),
            new TestOperator());
        var key = Guid.NewGuid();
        var request = new SaleRequest(products.Select(p => new SaleLineRequest(p.Id, 1)).ToList(), null, null, cash.Id);

        var quote = await new QuoteSaleInteractor(builder)
            .HandleAsync(request, default);
        var result = await useCase.HandleAsync(key, request, default);

        Assert.Equal(SaleRegistrationOutcome.Registered, result.Outcome);
        Assert.NotNull(result.OrderId);

        // Se verifica en Odoo lo que realmente se guardó.
        var detail = await odooApi.History.GetOrderAsync(result.OrderId!.Value, null, default);
        Assert.NotNull(detail);
        Assert.Equal("paid", detail.State);
        Assert.Equal(2, detail.Lines.Count);
        Assert.Equal(quote.AmountTotal, detail.AmountTotal);
        Assert.Equal(detail.AmountTotal, detail.AmountPaid);
        Assert.Contains(detail.Payments, p => p.Amount == detail.AmountTotal);

        // La misma operación otra vez: Odoo ya tiene el uuid, no se crea una segunda orden.
        var again = await new RegisterSaleInteractor(
            odooApi.Registry,
            odooApi.Sessions,
            builder,
            new InMemoryIdempotencyStore(),
            new TestOperator()).HandleAsync(key, request, default);
        Assert.Equal(SaleRegistrationOutcome.AlreadyRegistered, again.Outcome);
        Assert.Equal(result.OrderId, again.OrderId);
    }
}
