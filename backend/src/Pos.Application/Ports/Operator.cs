namespace Pos.Application.Ports;

// Un cajero. Los cajeros son usuarios de Odoo con permisos de Punto de venta.
public sealed record Operator(int OdooUserId, string Username, string DisplayName, bool IsAdministrator = false);
