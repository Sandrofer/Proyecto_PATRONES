namespace Pos.Application.Ports;

// Dónde se registran y validan los cajeros (Odoo en este proyecto).
public interface IOperatorDirectory
{
    // Devuelve null cuando las credenciales son incorrectas.
    // Lanza OperatorNotAuthorizedException cuando son correctas pero el usuario
    // no tiene permisos de Punto de venta.
    Task<Operator?> ValidateCredentialsAsync(string username, string password, CancellationToken ct);
}
