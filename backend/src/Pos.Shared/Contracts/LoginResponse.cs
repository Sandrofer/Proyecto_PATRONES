namespace Pos.Shared;

// Respuesta del inicio de sesión: token, cuándo vence, nombre del cajero y si es Administrador.
public sealed record LoginResponse(string AccessToken, DateTime ExpiresAtUtc, string OperatorName,
    bool IsAdministrator = false);
