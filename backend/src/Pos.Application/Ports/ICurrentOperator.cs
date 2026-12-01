namespace Pos.Application.Ports;

// Cajero que está haciendo la solicitud actual.
public interface ICurrentOperator
{
    string Name { get; }
    // Id del usuario del cajero en Odoo; la venta se registra a su nombre.
    int? OdooUserId { get; }
    // Los administradores del punto de venta pueden ver las ventas de todos los cajeros.
    bool IsAdministrator { get; }
}
