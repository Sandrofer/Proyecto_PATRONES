namespace Pos.Shared;

// Salud de la integración vista desde la API (Odoo alcanzable, sesión de caja abierta).
public sealed record SystemStatusDto(bool OdooAvailable, bool SessionOpen, string? SessionName, string Message, DateTime CheckedAtUtc);
