namespace Pos.Shared;

// Credenciales que envía el cajero para iniciar sesión.
public sealed record LoginRequest(string Username, string Password);
