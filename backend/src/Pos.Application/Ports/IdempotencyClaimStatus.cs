namespace Pos.Application.Ports;

// Resultado de reclamar una clave de idempotencia: obtenida, en curso o ya completada.
public enum IdempotencyClaimStatus { Acquired, InProgress, Completed }
