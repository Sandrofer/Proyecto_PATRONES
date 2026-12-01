using NSubstitute;
using Pos.Frontend.Application;
using Pos.Frontend.Domain;
using Pos.Shared;

namespace Pos.Frontend.UnitTests;

// Cobro sin confirmación y búsqueda de clientes mientras se escribe la cédula.
public class PendingSaleAndLookupTests
{
    const string FirstId = "1710034065";
    const string SecondId = "0102030400";

    static (CheckoutUseCase Checkout, SaleDraft Sale) CheckoutWithOneProduct(IPosApi api)
    {
        var sale = new SaleDraft();
        sale.Cart.Add(new CartProduct(1, "Café", null, 2.5m, 15m, false));
        sale.ChooseExactAmount();
        return (TestCheckout.For(sale, api), sale);
    }

    static IPosApi ApiAnswering(ApiResult<SaleRegistrationDto> answer)
    {
        var api = Substitute.For<IPosApi>();
        api.RegisterSaleAsync(Arg.Any<Guid>(), Arg.Any<SaleRequest>()).Returns(answer);
        return api;
    }

    [Theory]
    [InlineData(null)]
    [InlineData(200)] // respuesta correcta pero ilegible
    [InlineData(401)]
    [InlineData(408)]
    [InlineData(409)]
    [InlineData(429)]
    [InlineData(502)]
    [InlineData(503)]
    public async Task The_key_is_kept_when_the_answer_does_not_confirm_anything(int? status)
    {
        var (checkout, sale) = CheckoutWithOneProduct(ApiAnswering(
            ApiResult<SaleRegistrationDto>.Fail("error", statusCode: status)));

        var result = await checkout.ConfirmAsync(1);

        Assert.True(result.Uncertain);
        Assert.NotNull(checkout.PendingOperation);
        Assert.False(sale.Cart.IsEmpty);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(422)]
    public async Task A_definitive_rejection_releases_the_key(int status)
    {
        var (checkout, sale) = CheckoutWithOneProduct(ApiAnswering(
            ApiResult<SaleRegistrationDto>.Fail("rechazada", statusCode: status)));

        var result = await checkout.ConfirmAsync(1);

        Assert.False(result.Success);
        Assert.False(result.Uncertain);
        Assert.Null(checkout.PendingOperation);
    }

    [Fact]
    public async Task A_sale_without_an_Odoo_order_is_never_shown_as_successful()
    {
        var (checkout, sale) = CheckoutWithOneProduct(ApiAnswering(ApiResult<SaleRegistrationDto>.Ok(
            new SaleRegistrationDto(SaleRegistrationOutcome.Registered, "ok", null, null, null, null))));

        var result = await checkout.ConfirmAsync(1);

        Assert.False(result.Success);
        Assert.NotNull(checkout.PendingOperation);
    }

    [Fact]
    public async Task A_late_answer_for_a_previous_cedula_is_ignored()
    {
        var api = Substitute.For<IPosApi>();
        var slow = new TaskCompletionSource<ApiResult<CustomerDto>>();
        api.FindCustomerAsync(FirstId).Returns(slow.Task);
        api.FindCustomerAsync(SecondId).Returns(ApiResult<CustomerDto>.Ok(new CustomerDto(2, SecondId, "Luis Mora")));
        var sale = new SaleDraft();
        var lookup = new CustomerLookupUseCase(api, sale);

        var first = lookup.ChangeIdentificationAsync(FirstId);
        var second = await lookup.ChangeIdentificationAsync(SecondId);
        slow.SetResult(ApiResult<CustomerDto>.Ok(new CustomerDto(1, FirstId, "Ana Pérez")));

        Assert.Equal(CustomerLookupStatus.Found, second);
        Assert.Equal(CustomerLookupStatus.Outdated, await first);
        Assert.Equal("Luis Mora", sale.CustomerName);
    }

    [Fact]
    public async Task Editing_the_cedula_removes_the_name_filled_from_Odoo()
    {
        var api = Substitute.For<IPosApi>();
        api.FindCustomerAsync(FirstId).Returns(ApiResult<CustomerDto>.Ok(new CustomerDto(1, FirstId, "Ana Pérez")));
        var sale = new SaleDraft();
        var lookup = new CustomerLookupUseCase(api, sale);
        await lookup.ChangeIdentificationAsync(FirstId);

        var status = await lookup.ChangeIdentificationAsync(FirstId[..9]);

        Assert.Equal(CustomerLookupStatus.NotSearched, status);
        Assert.Equal("", sale.CustomerName);
    }

    [Theory]
    [InlineData("", true, null)]
    [InlineData("10,50", true, "10.50")]
    [InlineData("5.", true, "5")]
    [InlineData("abc", false, null)]
    [InlineData("-3", false, null)]
    public void Typed_amounts_are_read_with_dot_or_comma(string text, bool valid, string? expected)
    {
        Assert.Equal(valid, DecimalInput.TryParse(text, out var value));
        Assert.Equal(expected is null ? null : decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), value);
    }
}
