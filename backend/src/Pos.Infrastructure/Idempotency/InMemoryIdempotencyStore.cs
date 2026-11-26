using System.Collections.Concurrent;
using Pos.Application.Ports;
using Pos.Shared;

namespace Pos.Infrastructure.Idempotency;

// Protege contra duplicados concurrentes mientras la API está en ejecución.
// La durabilidad ante reinicios la da el propio Odoo: cada orden se envía con
// la Idempotency-Key como su uuid y el caso de uso la busca antes de crear.
public sealed class InMemoryIdempotencyStore : IIdempotencyStore
{
    // Clave -> resultado. Un valor null significa "en curso"; con valor, "completada".
    readonly ConcurrentDictionary<Guid, SaleRegistrationDto?> _entries = new();

    // Intenta reclamar la clave: si es nueva queda "en curso"; si ya existe, informa si terminó o sigue en curso.
    public IdempotencyClaim Claim(Guid key)
    {
        if (_entries.TryAdd(key, null))
            return new IdempotencyClaim(IdempotencyClaimStatus.Acquired);

        return _entries.TryGetValue(key, out var result) && result is not null
            ? new IdempotencyClaim(IdempotencyClaimStatus.Completed, result)
            : new IdempotencyClaim(IdempotencyClaimStatus.InProgress);
    }

    // Guarda el resultado final de la operación.
    public void Complete(Guid key, SaleRegistrationDto result) => _entries[key] = result;

    // Elimina la clave para permitir reintentar.
    public void Release(Guid key) => _entries.TryRemove(key, out _);
}
