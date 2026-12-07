namespace Pos.Shared;

// Sesión de caja abierta con sus métodos de pago.
public sealed record PosSessionDto(
    int Id,
    string Name,
    string State,
    int ConfigId,
    string ConfigName,
    IReadOnlyList<PaymentMethodDto> PaymentMethods);
