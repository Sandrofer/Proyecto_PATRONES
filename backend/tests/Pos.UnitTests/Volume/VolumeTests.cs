using System.Diagnostics;
using NSubstitute;
using Pos.Application.Catalog;
using Pos.Application.Ports;
using Pos.Domain;
using Pos.Domain.Catalog;
using Pos.Domain.Customers;
using Pos.Domain.Discounts;
using Pos.Domain.Sales;
using Pos.Shared;
using Xunit.Abstractions;

namespace Pos.UnitTests.Volume;

// Pruebas de volumen: ejecutan las reglas del sistema sobre un millón de datos
// generados en memoria con una semilla fija (reproducibles). No usan Odoo, ni la
// API, ni el frontend: solo dominio, aplicación y reglas de validación.
//
// No corren en el `dotnet test` normal para no alargarlo. Para ejecutarlas:
//   $env:POS_RUN_VOLUME = "1"; dotnet test tests\Pos.UnitTests --filter Category=Volume
// Cantidad de datos (por defecto 1.000.000):
//   $env:POS_VOLUME_COUNT = "250000"
public sealed class VolumeFactAttribute : FactAttribute
{
    public VolumeFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("POS_RUN_VOLUME") != "1")
            Skip = "Prueba de volumen: ejecute con POS_RUN_VOLUME=1 (ver VolumeTests.cs).";
    }
}

[Trait("Category", "Volume")]
public class VolumeTests(ITestOutputHelper output)
{
    static readonly int Count =
        int.TryParse(Environment.GetEnvironmentVariable("POS_VOLUME_COUNT"), out int n) && n > 0 ? n : 1_000_000;

    const int Seed = 2026;

    static void Measure(ITestOutputHelper output, string name, Action run)
    {
        var watch = Stopwatch.StartNew();
        run();
        watch.Stop();
        output.WriteLine($"{name}: {Count:N0} datos en {watch.Elapsed.TotalSeconds:0.00} s");
    }

    // ---------- Cédulas ----------

    // Construye una cédula válida con el algoritmo oficial módulo 10.
    static string MakeCedula(Random rnd)
    {
        int province = rnd.Next(1, 25);
        var digits = new int[10];
        digits[0] = province / 10;
        digits[1] = province % 10;
        digits[2] = rnd.Next(0, 6);
        for (int i = 3; i < 9; i++)
            digits[i] = rnd.Next(0, 10);

        int total = 0;
        for (int i = 0; i < 9; i++)
        {
            int d = digits[i] * (i % 2 == 0 ? 2 : 1);
            total += d > 9 ? d - 9 : d;
        }
        digits[9] = (10 - total % 10) % 10;
        return string.Concat(digits);
    }

    [VolumeFact]
    public void Valid_cedulas_are_all_accepted_and_a_wrong_check_digit_is_always_rejected()
    {
        var rnd = new Random(Seed);
        Measure(output, "Cédulas", () =>
        {
            for (int i = 0; i < Count; i++)
            {
                string cedula = MakeCedula(rnd);
                Assert.True(Cedula.IsValid(cedula), $"Debía ser válida: {cedula}");

                // Cambiar solo el dígito verificador debe invalidarla siempre.
                int wrong = (cedula[9] - '0' + rnd.Next(1, 10)) % 10;
                Assert.False(Cedula.IsValid(cedula[..9] + wrong), $"Debía ser inválida: {cedula[..9]}{wrong}");
            }
        });
    }

    // ---------- Validación de textos ----------

    const string SearchAlphabet = "abcdefXYZ áéíóúñÑ0123456789.-_/";
    const string CodeAlphabet = "ABCXYZabc0123456789.-_/";
    const string Letters = "abcdefghijklmnopqrstuvwxyzáéíóúñÁÉÍÓÚÑ";
    const string Forbidden = "!\"#$%&()*+,:;<=>?@[\\]^`{|}~'";

    static string RandomText(Random rnd, string alphabet, int min, int max)
    {
        int length = rnd.Next(min, max + 1);
        return string.Create(length, (rnd, alphabet), (span, state) =>
        {
            for (int i = 0; i < span.Length; i++)
                span[i] = state.alphabet[state.rnd.Next(state.alphabet.Length)];
        });
    }

    static string Inject(Random rnd, string text, string forbidden)
    {
        char bad = forbidden[rnd.Next(forbidden.Length)];
        return text.Insert(rnd.Next(text.Length + 1), bad.ToString());
    }

    [VolumeFact]
    public void Search_and_code_filters_accept_allowed_text_and_reject_any_forbidden_character()
    {
        var rnd = new Random(Seed);
        Measure(output, "Filtros de búsqueda y código", () =>
        {
            for (int i = 0; i < Count; i++)
            {
                // La búsqueda se recorta primero, así que el texto no debe empezar ni terminar con espacio.
                string search = "a" + RandomText(rnd, SearchAlphabet, 0, 40) + "b";
                Assert.Null(InputRules.ValidateSearch(search));
                Assert.NotNull(InputRules.ValidateSearch(Inject(rnd, search, Forbidden)));

                string code = RandomText(rnd, CodeAlphabet, 2, 25);
                Assert.Null(InputRules.ValidateProductCode(code));
                Assert.NotNull(InputRules.ValidateProductCode(Inject(rnd, code, Forbidden)));
                // Un espacio dentro de un código se rechaza (en los extremos simplemente se recortaría).
                Assert.NotNull(InputRules.ValidateProductCode(code.Insert(rnd.Next(1, code.Length), " ")));
            }
        });
    }

    [VolumeFact]
    public void Customer_names_accept_letters_and_reject_digits_and_symbols()
    {
        var rnd = new Random(Seed);
        Measure(output, "Nombres de cliente", () =>
        {
            for (int i = 0; i < Count; i++)
            {
                string name = RandomText(rnd, Letters, 2, 15) + " " + RandomText(rnd, Letters, 2, 15);
                Assert.Null(InputRules.ValidatePersonName(name));
                Assert.Null(InputRules.ValidateNameFilter(name));
                Assert.NotNull(InputRules.ValidatePersonName(Inject(rnd, name, "0123456789<>;,@#$%")));
            }
        });
    }

    // ---------- Efectivo y vuelto ----------

    [VolumeFact]
    public void Cash_tender_change_is_exact_and_the_limits_always_hold()
    {
        var rnd = new Random(Seed);
        Measure(output, "Efectivo y vuelto", () =>
        {
            for (int i = 0; i < Count; i++)
            {
                decimal due = rnd.Next(0, 20_001) / 100m;           // 0.00 – 200.00
                decimal extra = rnd.Next(0, 15_001) / 100m;         // 0.00 – 150.00
                decimal tendered = due + extra;

                if (extra > CashTender.MaxChange || tendered <= 0)
                {
                    Assert.Throws<DomainException>(() => CashTender.Create(due, tendered));
                    continue;
                }
                var cash = CashTender.Create(due, tendered);
                Assert.Equal(extra, cash.Change);
                Assert.True(cash.Change >= 0 && cash.Change <= CashTender.MaxChange);

                // Pagar menos que el total se rechaza siempre.
                if (due > 0.01m)
                    Assert.Throws<DomainException>(() => CashTender.Create(due, due - 0.01m));
            }
        });
    }

    // ---------- Descuentos ----------

    [VolumeFact]
    public void Discount_policies_approve_exactly_what_their_rules_allow()
    {
        var rnd = new Random(Seed);
        var manual = new ManualPercentageDiscountPolicy(10m);
        var volume = new VolumeDiscountPolicy(100m, 5m);
        var student = new StudentDiscountPolicy(10m);

        Measure(output, "Políticas de descuento", () =>
        {
            for (int i = 0; i < Count; i++)
            {
                // -5.000 .. 15.000 (up to 3 decimals).
                decimal percent = rnd.Next(-5_000, 15_001) / 1000m;
                bool expected = percent > 0 && percent <= 10m && decimal.Round(percent, 2) == percent;
                Assert.Equal(expected, manual.Evaluate(new DiscountContext(50m, percent)).IsApproved);

                decimal amount = rnd.Next(0, 20_001) / 100m;
                Assert.Equal(amount >= 100m, volume.Evaluate(new DiscountContext(amount, null)).IsApproved);

                bool identified = rnd.Next(2) == 0;
                Assert.Equal(identified, student.Evaluate(new DiscountContext(amount, null, identified)).IsApproved);
            }
        });
    }

    // ---------- Ventas ----------

    [VolumeFact]
    public void Sale_totals_are_consistent_for_every_generated_sale()
    {
        var rnd = new Random(Seed);
        var iva = new TaxSet([new TaxRule(1, 15m, PriceIncluded: false)]);
        var catalog = Enumerable.Range(1, 1000)
            .Select(id => new CatalogProduct(id, $"Producto {id}", $"P{id:D4}", rnd.Next(1, 5_001) / 100m, iva, true, null))
            .ToArray();

        Measure(output, "Ventas", () =>
        {
            for (int i = 0; i < Count; i++)
            {
                var sale = new Sale(Guid.NewGuid());
                decimal expectedUntaxed = 0, expectedTax = 0;

                var used = new HashSet<int>();
                int lines = rnd.Next(1, 6);
                while (used.Count < lines)
                {
                    var product = catalog[rnd.Next(catalog.Length)];
                    if (!used.Add(product.Id)) continue;
                    int qty = rnd.Next(1, 21);
                    sale.AddProduct(product, qty);

                    decimal subtotal = product.UnitPrice * qty;
                    expectedUntaxed += subtotal;
                    expectedTax += Money.Round(subtotal * 0.15m);      // rounded per line
                }

                sale.Confirm();
                var totals = sale.CalculateTotals();

                Assert.Equal(SaleStatus.Confirmed, sale.Status);
                Assert.Equal(expectedUntaxed, totals.AmountUntaxed);
                Assert.Equal(expectedTax, totals.AmountTax);
                Assert.Equal(totals.AmountUntaxed + totals.AmountTax, totals.AmountTotal);
                Assert.Equal(lines, totals.Lines.Count);
            }
        });
    }

    // ---------- Catálogo con un millón de productos ----------

    [VolumeFact]
    public async Task Product_search_over_a_huge_catalog_is_paged_by_20_and_respects_both_filters()
    {
        var iva = new TaxSet([new TaxRule(1, 15m, PriceIncluded: false)]);
        var all = new List<CatalogProduct>(Count);
        for (int i = 1; i <= Count; i++)
            all.Add(new CatalogProduct(i, $"Producto {i}", $"P{i:D7}", 1m, iva, true, null));

        var gateway = Substitute.For<ICatalogGateway>();
        gateway.SearchProductsAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<PageRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string? name = call.ArgAt<string?>(0), code = call.ArgAt<string?>(1);
                var page = call.ArgAt<PageRequest>(2);
                var found = all
                    .Where(p => name is null || p.Name.Contains(name, StringComparison.OrdinalIgnoreCase))
                    .Where(p => code is null || (p.Code?.Contains(code, StringComparison.OrdinalIgnoreCase) ?? false))
                    .ToList();
                return Task.FromResult(new PagedList<CatalogProduct>(
                    found.Skip(page.Offset).Take(page.Size).ToList(), found.Count));
            });
        var search = new SearchProductsInteractor(gateway);

        var watch = Stopwatch.StartNew();

        // Sin filtro: existe todo el catálogo, pero cada página trae solo 20.
        var first = await search.HandleAsync(null, null, 1, default);
        Assert.Equal(20, first.Items.Count);
        Assert.Equal(Count, first.TotalCount);
        Assert.Equal(21, (await search.HandleAsync(null, null, 2, default)).Items[0].Id);

        // Filtro por nombre: "Producto 1" coincide con muchísimos productos, pero igual se pagina.
        var byName = await search.HandleAsync("Producto 1", null, null, default);
        Assert.Equal(20, byName.Items.Count);
        Assert.All(byName.Items, p => Assert.Contains("Producto 1", p.Name));

        // Filtro por código: un código único devuelve exactamente un producto.
        var byCode = await search.HandleAsync(null, $"P{Count:D7}", null, default);
        Assert.Equal(Count, Assert.Single(byCode.Items).Id);

        // Ambos filtros se combinan con AND.
        var both = await search.HandleAsync("Producto 5", "P0000005", null, default);
        Assert.Equal(5, Assert.Single(both.Items).Id);
        Assert.Empty((await search.HandleAsync("Producto 6", "P0000005", null, default)).Items);

        // Un filtro que nadie cumple devuelve una lista vacía.
        Assert.Empty((await search.HandleAsync("no-existe", null, null, default)).Items);

        watch.Stop();
        output.WriteLine($"Catálogo de {Count:N0} productos, 6 búsquedas en {watch.Elapsed.TotalSeconds:0.00} s");
    }
}
