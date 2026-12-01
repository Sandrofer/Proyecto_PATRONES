using Pos.Application;
using Pos.Application.Auth;
using Pos.Application.Catalog;
using Pos.Application.Discounts;
using Pos.Application.Sales;
using Pos.Shared;

namespace Pos.Api;

// Capa de presentación: los endpoints solo traducen HTTP <-> puertos de entrada.
// Aquí no vive ninguna regla de negocio (CA-02).
public static class Endpoints
{
    public static WebApplication MapPosEndpoints(this WebApplication app)
    {
        // Inicio de sesión: es el único endpoint público y tiene límite de intentos.
        app.MapPost(ApiRoutes.Login, async (LoginRequest request, ILoginInputPort login, CancellationToken ct) =>
            Results.Ok(await login.HandleAsync(request, ct)))
            .RequireRateLimiting("login");

        // Todo lo demás exige un token válido.
        var api = app.MapGroup("").RequireAuthorization();

        // Búsqueda paginada de productos por nombre y/o código.
        api.MapGet(ApiRoutes.Products, async (string? name, string? code, int? page, ISearchProductsInputPort useCase, CancellationToken ct) =>
            Results.Ok(await useCase.HandleAsync(name, code, page, ct)));

        // Búsqueda de un cliente por cédula.
        api.MapGet(ApiRoutes.Customers + "/{identification}", async (string identification,
                Pos.Application.Customers.IFindCustomerInputPort useCase, CancellationToken ct) =>
            Results.Ok(await useCase.HandleAsync(identification, ct)));

        // Estado de Odoo y de la sesión de caja.
        api.MapGet(ApiRoutes.SystemStatus, async (Pos.Application.Status.IGetSystemStatusInputPort useCase, CancellationToken ct) =>
            Results.Ok(await useCase.HandleAsync(ct)));

        // Sesión de caja abierta y sus métodos de pago.
        api.MapGet(ApiRoutes.ActiveSession, async (IGetActiveSessionInputPort useCase, CancellationToken ct) =>
            Results.Ok(await useCase.HandleAsync(ct)));

        // Políticas de descuento habilitadas.
        api.MapGet(ApiRoutes.DiscountPolicies, (IGetDiscountPoliciesInputPort useCase) =>
            Results.Ok(useCase.Handle()));

        // Cotización: calcula los totales oficiales sin registrar la venta.
        api.MapPost(ApiRoutes.SaleQuote, async (SaleRequest request, IQuoteSaleInputPort useCase, CancellationToken ct) =>
            Results.Ok(await useCase.HandleAsync(request, ct)));

        // Registro de la venta: exige la cabecera Idempotency-Key (un GUID único por venta).
        api.MapPost(ApiRoutes.Sales, async (HttpRequest http, SaleRequest request, IRegisterSaleInputPort useCase) =>
        {
            if (!Guid.TryParse(http.Headers[ApiRoutes.IdempotencyHeader], out Guid key))
                throw ValidationException.For(ApiRoutes.IdempotencyHeader,
                    "Envíe la cabecera Idempotency-Key con un GUID único por venta.");

            // El registro no debe abandonarse a medias si el navegador se desconecta,
            // por eso no usa el token de cancelación de la solicitud.
            var result = await useCase.HandleAsync(key, request, CancellationToken.None);
            // 201 si se registró, 200 si ya estaba registrada, 202 si el resultado es incierto.
            return result.Outcome switch
            {
                SaleRegistrationOutcome.Registered => Results.Created($"{ApiRoutes.Sales}/{result.OrderId}", result),
                SaleRegistrationOutcome.AlreadyRegistered => Results.Ok(result),
                _ => Results.Accepted(value: result)
            };
        });

        // Historial de ventas paginado y filtrado (los permisos se aplican en el caso de uso).
        api.MapGet(ApiRoutes.Sales, async (int? page, string? receipt, string? customer, string? cashier,
                IGetSalesHistoryInputPort useCase, CancellationToken ct) =>
            Results.Ok(await useCase.HandleAsync(new SalesHistoryQuery(page, receipt, customer, cashier), ct)));

        // Detalle de una venta.
        api.MapGet(ApiRoutes.Sales + "/{id:int}", async (int id, IGetSaleDetailInputPort useCase, CancellationToken ct) =>
            Results.Ok(await useCase.HandleAsync(id, ct)));

        return app;
    }
}
