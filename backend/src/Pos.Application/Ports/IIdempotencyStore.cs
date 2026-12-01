using Pos.Shared;

namespace Pos.Application.Ports;

// Almacén que evita registrar dos veces la misma venta (RN-08).
public interface IIdempotencyStore
{
    // Intenta reclamar la clave: indica si es nueva, si está en curso o si ya terminó.
    IdempotencyClaim Claim(Guid key);
    // Marca la operación como terminada y guarda su resultado.
    void Complete(Guid key, SaleRegistrationDto result);
    // Libera la clave para poder reintentar (por error o resultado incierto).
    void Release(Guid key);
}
