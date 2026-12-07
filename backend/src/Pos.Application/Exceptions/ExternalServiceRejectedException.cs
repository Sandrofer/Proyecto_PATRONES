namespace Pos.Application;

// Odoo respondió y rechazó la operación (no se registró nada).
public sealed class ExternalServiceRejectedException(string message, Exception? inner = null)
    : Exception(message, inner);
