namespace Pos.Application;

// Usuario archivado por intentos fallidos; un administrador lo desarchiva en Odoo (403).
public sealed class OperatorBlockedException(int maximum)
    : Exception($"Usuario bloqueado por {maximum} intentos fallidos.");
