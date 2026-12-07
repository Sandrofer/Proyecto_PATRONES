namespace Pos.Application;

// Otra solicitud con la misma Idempotency-Key sigue ejecutándose (409).
public sealed class OperationInProgressException()
    : Exception("Esta venta ya se está procesando. Espere unos segundos y consulte el resultado.");
