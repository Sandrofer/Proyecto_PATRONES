namespace Pos.Application;

// Usuario de Odoo válido, pero sin el permiso de Punto de venta (403).
public sealed class OperatorNotAuthorizedException()
    : Exception("Su usuario de Odoo no tiene permiso de Punto de venta. Pida al administrador que se lo asigne.");
