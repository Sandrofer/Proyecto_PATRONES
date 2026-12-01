namespace Pos.Application.Ports;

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
