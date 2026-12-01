using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Pos.Application;
using Pos.Application.Ports;
using Pos.Infrastructure.Odoo;

namespace Pos.UnitTests.Infrastructure;

// Pruebas de contrato de los adaptadores de Odoo: comprueban las solicitudes JSON-2 que envía
// y cómo lee las respuestas de Odoo, sin necesidad de un Odoo en ejecución.
public class OdooGatewayContractTests
{
    sealed class FakeOdoo(Func<string, JsonNode?, string> respond) : HttpMessageHandler
    {
        public List<(string Path, JsonNode? Body)> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(ct));
            string path = request.RequestUri!.AbsolutePath;
            Calls.Add((path, body));
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(respond(path, body), Encoding.UTF8, "application/json")
            };
        }
    }

    static readonly IOptions<OdooOptions> Settings =
        Options.Create(new OdooOptions { ApiKey = "k", Database = "pos", PosConfigId = 1 });

    static OdooJson2Client Client(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://odoo.test/") }, Settings,
            NullLogger<OdooJson2Client>.Instance);

    static OdooCatalogGateway Catalog(HttpMessageHandler handler) => new(Client(handler));

    static OdooSaleRegistry Registry(HttpMessageHandler handler)
    {
        var odoo = Client(handler);
        return new OdooSaleRegistry(odoo, new OdooCustomerGateway(odoo));
    }

    static OdooSalesHistoryGateway History(HttpMessageHandler handler)
    {
        var odoo = Client(handler);
        return new OdooSalesHistoryGateway(odoo, new OdooCompanyReader(odoo), Settings);
    }

    const string ProductRow = """
        [{"id":3,"name":"Café americano","display_name":"[CAF-01] Café americano","default_code":"CAF-01",
          "lst_price":1.5,"taxes_id":[1],"available_in_pos":true,"sale_ok":true,"is_storable":true,
          "qty_available":100.0,"image_128":{"content":"iVBORw0K","mimetype":"image/png"}}]
        """;
    const string TaxRow = """[{"id":1,"name":"IVA 15%","amount":15.0,"amount_type":"percent","price_include":false}]""";

    [Fact]
    public async Task Search_sends_the_term_in_the_domain_and_reads_products()
    {
        var odoo = new FakeOdoo((path, _) =>
            path.Contains("search_count") ? "21" : path.Contains("account.tax") ? TaxRow : ProductRow);

        var page = await Catalog(odoo).SearchProductsAsync("caf", null, new PageRequest(2, 20), default);

        string domain = odoo.Calls[0].Body!["domain"]!.ToJsonString();
        Assert.Contains("\"ilike\",\"caf\"", domain);
        // La segunda página salta las 20 primeras y el total viene de search_count.
        Assert.Equal(20, odoo.Calls[1].Body!["offset"]!.GetValue<int>());
        Assert.Equal(20, odoo.Calls[1].Body!["limit"]!.GetValue<int>());
        Assert.Equal(21, page.TotalCount);
        var p = Assert.Single(page.Items);
        Assert.Equal("Café americano", p.Name);
        Assert.Equal(15m, p.Taxes.TotalPercent);
        Assert.Equal(100m, p.QuantityAvailable);
        Assert.Equal("iVBORw0K", p.ImageBase64);
    }

    [Fact]
    public async Task Odoo_false_values_are_read_as_empty()
    {
        var odoo = new FakeOdoo((path, _) => path.Contains("search_count") ? "1" : path.Contains("account.tax") ? "[]" :
            """[{"id":9,"name":"Agua","default_code":false,"lst_price":1,"taxes_id":[],"available_in_pos":true,"sale_ok":true,"is_storable":false,"qty_available":0,"image_128":false}]""");

        var p = Assert.Single((await Catalog(odoo).SearchProductsAsync(null, null, new PageRequest(1, 20), default)).Items);

        Assert.Null(p.Code);
        Assert.Null(p.ImageBase64);
        Assert.Null(p.QuantityAvailable);
    }

    [Fact]
    public async Task History_limits_the_query_to_the_seller_and_applies_the_filters_in_Odoo()
    {
        var odoo = new FakeOdoo((path, _) => path.Contains("search_count") ? "0" : "[]");

        await History(odoo).GetOrdersAsync(new SalesFilter(8, "12", "consumidor"), new PageRequest(1, 10), default);

        // El conteo y la lectura usan exactamente el mismo dominio.
        string domain = odoo.Calls[0].Body!["domain"]!.ToJsonString();
        Assert.Equal(domain, odoo.Calls[1].Body!["domain"]!.ToJsonString());
        Assert.Equal("""[["config_id","=",1],["user_id","=",8],"|",["id","=",12],["name","ilike","12"],"|",["partner_id","=",false],["partner_id.name","ilike","consumidor"]]""",
            domain.Replace("\u0022", "\""));
    }

    [Fact]
    public async Task The_detail_of_a_sale_is_queried_only_among_the_sellers_sales()
    {
        var odoo = new FakeOdoo((_, _) => "[]");

        Assert.Null(await History(odoo).GetOrderAsync(40, 8, default));

        Assert.Contains("[\"user_id\",\"=\",8]", odoo.Calls.Single().Body!["domain"]!.ToJsonString());
    }

    [Fact]
    public async Task A_draft_order_is_not_reported_as_registered()
    {
        var odoo = new FakeOdoo((_, _) => """[{"id":4,"name":"Shop/0004","state":"draft","amount_total":5}]""");

        Assert.Null(await Registry(odoo).FindOrderByReferenceAsync(Guid.NewGuid(), default));
    }

    [Fact]
    public async Task Non_percentage_taxes_are_rejected()
    {
        var odoo = new FakeOdoo((path, _) => path.Contains("account.tax")
            ? """[{"id":1,"name":"Fijo","amount":1,"amount_type":"fixed","price_include":false}]"""
            : ProductRow);

        await Assert.ThrowsAsync<ExternalServiceRejectedException>(() => Catalog(odoo).GetProductsAsync([3], default));
    }
}
