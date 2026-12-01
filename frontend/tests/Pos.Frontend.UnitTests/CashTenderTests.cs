using NSubstitute;
using Pos.Frontend.Application;
using Pos.Frontend.Domain;
using Pos.Shared;

namespace Pos.Frontend.UnitTests;

// El cajero ve el vuelto de inmediato y no puede cobrar con efectivo insuficiente.
public class CashTenderTests
{
    static SaleDraft Sale()
    {
        var c = new SaleDraft
        {
            Policies = [new DiscountPolicyDto("NONE", "Sin descuento", false, null)]
        };
        c.Cart.Add(new CartProduct(1, "Café", null, 2.50m, 15m, false));   // 2.88 (precio con IVA)
        return c;
    }

    [Fact]
    public void Shows_the_change()
    {
        var c = Sale();
        c.AmountTendered = 5m;
        Assert.Null(SaleRules.ValidateCash(c));
        Assert.Equal(5m - c.AmountDue, c.Change);
    }

    [Fact]
    public async Task A_sale_without_cash_received_cannot_be_charged_but_can_be_quoted()
    {
        var api = Substitute.For<IPosApi>();
        var c = Sale();

        var result = await TestCheckout.For(c, api).ConfirmAsync(1);

        Assert.False(result.Success);
        Assert.Equal(SaleRules.MissingCashMessage, result.Message);
        await api.DidNotReceiveWithAnyArgs().RegisterSaleAsync(default, default!);
        Assert.Null(SaleRules.ValidateForQuote(c, 1));
    }

    [Fact]
    public void Exact_amount_allows_the_charge_and_typing_or_clearing_cancels_it()
    {
        var c = Sale();

        c.ChooseExactAmount();
        Assert.Null(SaleRules.Validate(c, 1));
        Assert.Null(c.ToRequest(1).AmountTendered);

        c.AmountTendered = null;   // el cajero escribió y borró el campo
        Assert.Equal(SaleRules.MissingCashMessage, SaleRules.Validate(c, 1));
    }

    [Fact]
    public void A_new_sale_asks_for_the_cash_again()
    {
        var c = Sale();
        c.ChooseExactAmount();

        c.Clear();

        Assert.False(c.PaysExactAmount);
    }

    [Fact]
    public async Task Too_little_cash_is_blocked_before_calling_the_API()
    {
        var api = Substitute.For<IPosApi>();
        var c = Sale();
        c.AmountTendered = 1m;

        Assert.Contains("no cubre", SaleRules.Validate(c, 1));
        Assert.False((await TestCheckout.For(c, api).ConfirmAsync(1)).Success);
        await api.DidNotReceiveWithAnyArgs().RegisterSaleAsync(default, default!);
    }

    [Theory]
    [InlineData(500.0, "vuelto no puede superar")]
    [InlineData(5.555, "2 decimales")]
    [InlineData(0.0, "mayor que cero")]
    public void Invalid_amounts_are_explained(double tendered, string expected)
    {
        var c = Sale();
        c.AmountTendered = (decimal)tendered;
        Assert.Contains(expected, SaleRules.ValidateCash(c));
    }

    [Fact]
    public void The_amount_is_sent_to_the_API()
    {
        var c = Sale();
        c.AmountTendered = 10m;
        Assert.Equal(10m, c.ToRequest(1).AmountTendered);
    }

    [Fact]
    public void Suggests_bills_that_cover_the_total() =>
        Assert.Equal([5m, 10m, 20m], CashTender.SuggestedBills(2.88m));
}
