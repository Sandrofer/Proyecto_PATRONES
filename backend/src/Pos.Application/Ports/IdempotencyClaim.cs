using Pos.Shared;

namespace Pos.Application.Ports;

// Respuesta del almacén de idempotencia; si ya se completó, incluye el resultado guardado.
public sealed record IdempotencyClaim(IdempotencyClaimStatus Status, SaleRegistrationDto? CompletedResult = null);
