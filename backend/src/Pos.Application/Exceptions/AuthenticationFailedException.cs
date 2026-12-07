namespace Pos.Application;

// Usuario o contraseña incorrectos (401).
public sealed class AuthenticationFailedException() : Exception("Usuario o contraseña incorrectos.");
