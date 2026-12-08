namespace Pos.Shared;

// Resultado de registrar una venta.
public enum SaleRegistrationOutcome
{
    // Odoo confirmó la orden y el pago.
    Registered,
    // La misma Idempotency-Key ya estaba registrada; no se creó una orden nueva.
    AlreadyRegistered,
    // Odoo no respondió a tiempo: el resultado es desconocido, reintente con la misma clave.
    Uncertain,

    Blocked
}
