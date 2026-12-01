using NSubstitute;
using Pos.Application;
using Pos.Application.Auth;
using Pos.Application.Catalog;
using Pos.Application.Ports;
using Pos.Domain.Discounts;
using Pos.Shared;

namespace Pos.UnitTests.Application;

// RNF-09: validación de entradas (caracteres especiales, longitudes, decimales).
public class InputRulesTests
{
    [Theory]
    [InlineData("CAF-01")]
    [InlineData("jug.2/b")]
    [InlineData("")]
    public void Valid_product_codes_are_accepted(string text) => Assert.Null(InputRules.ValidateProductCode(text));

    [Theory]
    [InlineData("CAF 01")]
    [InlineData("CAF'01")]
    [InlineData("<x>")]
    public void Product_codes_with_spaces_or_symbols_are_rejected(string text) =>
        Assert.Equal(InputRules.CodeCharactersMessage, InputRules.ValidateProductCode(text));

    [Fact]
    public void A_product_code_has_a_maximum_length() =>
        Assert.NotNull(InputRules.ValidateProductCode(new string('A', InputRules.MaxCodeLength + 1)));

    [Theory]
    [InlineData("", true)]
    [InlineData("Ana Pérez", true)]
    [InlineData("O'Brien-Díaz", true)]
    [InlineData("Ana 123", false)]
    [InlineData("<script>", false)]
    public void The_customer_filter_accepts_only_name_characters(string text, bool valid) =>
        Assert.Equal(valid, InputRules.ValidateNameFilter(text) is null);

    [Theory]
    [InlineData("Pérez Núñez")]
    [InlineData("Muñoz Ñusta")]
    [InlineData("O'Brien-Díaz")]
    public void Customer_names_with_letters_accents_and_enie_are_accepted(string text) => Assert.Null(InputRules.ValidatePersonName(text));

    [Theory]
    [InlineData("Juan123")]
    [InlineData("Ana, Luis")]
    [InlineData("Luis; DROP")]
    public void Customer_names_with_strange_characters_are_rejected(string text) => Assert.NotNull(InputRules.ValidatePersonName(text));

    [Theory]
    [InlineData("café")]
    [InlineData("CAF-01")]
    [InlineData("Sánduche de pollo")]
    [InlineData("jugo 1/2")]
    [InlineData("")]
    public void Normal_searches_are_accepted(string text) => Assert.Null(InputRules.ValidateSearch(text));

    [Theory]
    [InlineData("!\"#!\"#*")]
    [InlineData("café'; DROP")]
    [InlineData("<script>")]
    [InlineData("%")]
    public void Searches_with_special_characters_are_rejected(string text) =>
        Assert.Equal(InputRules.SearchCharactersMessage, InputRules.ValidateSearch(text));

    [Fact]
    public void Too_long_searches_are_rejected() =>
        Assert.NotNull(InputRules.ValidateSearch(new string('a', InputRules.MaxSearchLength + 1)));

    [Theory]
    [InlineData("cajero1", true)]
    [InlineData("ana.torres@uta.edu.ec", true)]
    [InlineData("caje ro", false)]
    [InlineData("!\"#*", false)]
    public void Usernames_are_checked(string text, bool valid) =>
        Assert.Equal(valid, InputRules.ValidateUsername(text) is null);

    [Fact]
    public async Task Api_search_rejects_special_characters_without_calling_Odoo()
    {
        var gateway = Substitute.For<ICatalogGateway>();

        await Assert.ThrowsAsync<ValidationException>(() =>
            new SearchProductsInteractor(gateway).HandleAsync("!\"#*", null, null, default));
        await gateway.DidNotReceiveWithAnyArgs().SearchProductsAsync(default, default, default!, default);
    }

    [Fact]
    public async Task Api_login_rejects_special_characters_without_calling_Odoo()
    {
        var directory = Substitute.For<IOperatorDirectory>();

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            new LoginInteractor(directory, Substitute.For<ITokenIssuer>()).HandleAsync(new LoginRequest("!\"#*", "x"), default));
        Assert.True(ex.Errors.ContainsKey("username"));
        await directory.DidNotReceiveWithAnyArgs().ValidateCredentialsAsync(default!, default!, default);
    }

    [Theory]
    [InlineData(5.555)]
    [InlineData(0.001)]
    public void Manual_discount_rejects_more_than_two_decimals(decimal percent)
    {
        var decision = new ManualPercentageDiscountPolicy(10m).Evaluate(new DiscountContext(50m, percent));
        Assert.False(decision.IsApproved);
        Assert.Contains("2 decimales", decision.RejectionReason);
    }

    [Fact]
    public void Manual_discount_accepts_two_decimals() =>
        Assert.True(new ManualPercentageDiscountPolicy(10m).Evaluate(new DiscountContext(50m, 7.25m)).IsApproved);
}
