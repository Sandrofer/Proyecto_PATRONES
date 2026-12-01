namespace Pos.Application;

// Datos de entrada no válidos (400). Los errores se agrupan por campo.
public sealed class ValidationException(IReadOnlyDictionary<string, string[]> errors)
    : Exception("Los datos enviados no son válidos.")
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;

    // Atajo para crear un error de un solo campo con un solo mensaje.
    public static ValidationException For(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });
}

// El recurso pedido no existe (404).
public sealed class NotFoundException(string message) : Exception(message);

// Usuario o contraseña incorrectos (401).
public sealed class AuthenticationFailedException() : Exception("Usuario o contraseña incorrectos.");

// Usuario de Odoo válido, pero sin el permiso de Punto de venta (403).
public sealed class OperatorNotAuthorizedException()
    : Exception("Su usuario de Odoo no tiene permiso de Punto de venta. Pida al administrador que se lo asigne.");

// Usuario bloqueado por intentos fallidos; solo un administrador lo desbloquea en Odoo (403).
public sealed class OperatorBlockedException()
    : Exception("Usuario bloqueado por intentos fallidos. Contacte al administrador.");

// Otra solicitud con la misma Idempotency-Key sigue ejecutándose (409).
public sealed class OperationInProgressException()
    : Exception("Esta venta ya se está procesando. Espere unos segundos y consulte el resultado.");

// No se pudo contactar a Odoo o no respondió a tiempo. En las escrituras el
// resultado es desconocido: quien lo reciba no debe asumir éxito ni fallo.
public sealed class ExternalServiceUnavailableException(string message, Exception? inner = null)
    : Exception(message, inner);

// Odoo respondió y rechazó la operación (no se registró nada).
public sealed class ExternalServiceRejectedException(string message, Exception? inner = null)
    : Exception(message, inner);
