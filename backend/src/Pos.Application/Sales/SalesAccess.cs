using Pos.Application.Ports;

namespace Pos.Application.Sales;

// Regla de acceso al historial: un cajero solo ve sus ventas; un Administrador ve las de todos.
public static class SalesAccess
{
    // Id del vendedor al que se limita la consulta; null = sin límite (Administrador).
    // Si no se sabe quién es el cajero, se niega el acceso en lugar de mostrarlo todo.
    public static int? VisibleSellerId(this ICurrentOperator op) =>
        op.IsAdministrator ? null : op.OdooUserId ?? throw new OperatorNotAuthorizedException();
}
