using Pos.Domain.Catalog;
using Pos.Domain.Sales;
using Pos.Shared;

namespace Pos.Application.Ports;

// Puertos de salida: Application define lo que necesita e Infrastructure lo
// implementa (Inversión de Dependencias). Nada aquí conoce HTTP ni el JSON de Odoo.

// Puerta de entrada a Odoo: todo lo que el POS necesita leer o escribir en el ERP.
public interface IPosGateway
{
    // Busca productos por nombre y/o código, con un máximo de resultados.
    Task<IReadOnlyList<CatalogProduct>> SearchProductsAsync(string? name, string? code, int limit, CancellationToken ct);
    // Obtiene productos por sus ids (precios e impuestos reales de Odoo).
    Task<IReadOnlyList<CatalogProduct>> GetProductsAsync(IReadOnlyCollection<int> productIds, CancellationToken ct);
    // Sesión de caja abierta del punto de venta (null si no hay).
    Task<PosSession?> GetActiveSessionAsync(CancellationToken ct);
    // Modo de redondeo de impuestos configurado en la compañía de Odoo.
    Task<TaxRoundingMode> GetTaxRoundingModeAsync(CancellationToken ct);
    // Busca una orden ya registrada por su referencia (uuid); sirve para la idempotencia.
    Task<RegisteredOrder?> FindOrderByReferenceAsync(Guid reference, CancellationToken ct);
    // Registra en Odoo la venta ya pagada.
    Task<RegisteredOrder> SubmitPaidOrderAsync(OrderSubmission submission, CancellationToken ct);
    // Últimas ventas registradas (historial).
    Task<IReadOnlyList<SaleSummaryDto>> GetRecentOrdersAsync(int limit, CancellationToken ct);
    // Detalle completo de una venta (null si no existe).
    Task<SaleDetailDto?> GetOrderAsync(int orderId, CancellationToken ct);
    // Busca un cliente por su cédula (null si no existe).
    Task<CustomerDto?> FindCustomerAsync(string identification, CancellationToken ct);
}

// Método de pago configurado en la sesión; IsCash indica si es efectivo.
public sealed record PaymentMethod(int Id, string Name, bool IsCash);

// Sesión de caja del punto de venta en Odoo.
public sealed record PosSession(
    int Id,
    string Name,
    string State,
    int ConfigId,
    string ConfigName,
    IReadOnlyList<PaymentMethod> PaymentMethods)
{
    // La sesión está abierta cuando Odoo la reporta en estado "opened".
    public bool IsOpen => State == "opened";
}

// Todo lo necesario para registrar una venta en Odoo: la venta, sus totales,
// la sesión, el método de pago, quién cobra y el efectivo recibido.
public sealed record OrderSubmission(
    Sale Sale,
    SaleTotals Totals,
    PosSession Session,
    PaymentMethod PaymentMethod,
    string OperatorName,
    int? OperatorUserId,
    CashTender? Cash = null);

// Orden confirmada por Odoo: su id, nombre (comprobante), estado, total y vuelto.
public sealed record RegisteredOrder(int Id, string Name, string State, decimal AmountTotal, decimal AmountReturn = 0);

// Resultado de reclamar una clave de idempotencia: obtenida, en curso o ya completada.
public enum IdempotencyClaimStatus { Acquired, InProgress, Completed }

// Respuesta del almacén de idempotencia; si ya se completó, incluye el resultado guardado.
public sealed record IdempotencyClaim(IdempotencyClaimStatus Status, SaleRegistrationDto? CompletedResult = null);

// Almacén que evita registrar dos veces la misma venta (RN-08).
public interface IIdempotencyStore
{
    // Intenta reclamar la clave: indica si es nueva, si está en curso o si ya terminó.
    IdempotencyClaim Claim(Guid key);
    // Marca la operación como terminada y guarda su resultado.
    void Complete(Guid key, SaleRegistrationDto result);
    // Libera la clave para poder reintentar (por error o resultado incierto).
    void Release(Guid key);
}

// Cajero que está haciendo la solicitud actual.
public interface ICurrentOperator
{
    string Name { get; }
    // Id del usuario del cajero en Odoo; la venta se registra a su nombre.
    int? OdooUserId { get; }
}

// Un cajero. Los cajeros son usuarios de Odoo con permisos de Punto de venta.
public sealed record Operator(int OdooUserId, string Username, string DisplayName);

// Dónde se registran y validan los cajeros (Odoo en este proyecto).
public interface IOperatorDirectory
{
    // Devuelve null cuando las credenciales son incorrectas.
    // Lanza OperatorNotAuthorizedException cuando son correctas pero el usuario
    // no tiene permisos de Punto de venta.
    Task<Operator?> ValidateCredentialsAsync(string username, string password, CancellationToken ct);
}

// Emite el token de sesión (JWT) para un cajero autenticado.
public interface ITokenIssuer
{
    LoginResponse Issue(Operator op);
}
