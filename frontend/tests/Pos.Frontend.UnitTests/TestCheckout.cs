using Pos.Frontend.Application;

namespace Pos.Frontend.UnitTests;

// Arma el caso de uso de cobro para las pruebas, igual que lo hace la aplicación.
static class TestCheckout
{
    public static CheckoutUseCase For(SaleDraft sale, IPosApi api) => new(api, sale, new SaleSubmitter(api));
}
