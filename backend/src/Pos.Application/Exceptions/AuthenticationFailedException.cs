namespace Pos.Application;

// Usuario o contraseña incorrectos (401).
public sealed class AuthenticationFailedException(string message = "usuario o contraseña incorrectos") : Exception(message);
