using NSubstitute;
using Pos.Application;
using Pos.Application.Ports;
using Pos.Application.Sales;
using Pos.Shared;

namespace Pos.UnitTests.Application;

// Permisos del historial: cada cajero ve solo sus ventas y el Administrador ve todas.
public class SalesAccessTests
{
    readonly ISalesHistoryGateway _gateway = Substitute.For<ISalesHistoryGateway>();

    public SalesAccessTests() =>
        _gateway.GetOrdersAsync(default!, default!, default)
            .ReturnsForAnyArgs(new PagedList<SaleSummaryDto>([], 0));

    static ICurrentOperator Operator(int? userId, bool isAdministrator)
    {
        var op = Substitute.For<ICurrentOperator>();
        op.OdooUserId.Returns(userId);
        op.IsAdministrator.Returns(isAdministrator);
        return op;
    }

    [Fact]
    public async Task A_cashier_only_queries_own_sales_and_the_cashier_filter_is_ignored()
    {
        await new GetSalesHistoryInteractor(_gateway, Operator(8, false))
            .HandleAsync(new SalesHistoryQuery(3, " 0005 ", null, "Otro cajero"), default);

        await _gateway.Received().GetOrdersAsync(
            new SalesFilter(8, "0005"), new PageRequest(3, 10), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_administrator_queries_every_sale_and_can_filter_by_cashier()
    {
        await new GetSalesHistoryInteractor(_gateway, Operator(2, true))
            .HandleAsync(new SalesHistoryQuery(Cashier: "Ana"), default);

        await _gateway.Received().GetOrdersAsync(
            new SalesFilter(null, Cashier: "Ana"), new PageRequest(1, 10), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unidentified_cashier_gets_nothing_instead_of_everything()
    {
        await Assert.ThrowsAsync<OperatorNotAuthorizedException>(() =>
            new GetSalesHistoryInteractor(_gateway, Operator(null, false)).HandleAsync(new SalesHistoryQuery(), default));

        await _gateway.DidNotReceiveWithAnyArgs().GetOrdersAsync(default!, default!, default);
    }

    [Fact]
    public async Task A_cashier_cannot_open_another_cashiers_sale()
    {
        // La venta existe, pero la consulta limitada al cajero 8 no la encuentra.
        _gateway.GetOrderAsync(40, 8, Arg.Any<CancellationToken>()).Returns((SaleDetailDto?)null);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            new GetSaleDetailInteractor(_gateway, Operator(8, false)).HandleAsync(40, default));

        await _gateway.Received().GetOrderAsync(40, 8, Arg.Any<CancellationToken>());
    }
}
