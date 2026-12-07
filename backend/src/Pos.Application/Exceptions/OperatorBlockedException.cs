namespace Pos.Application;

// Usuario archivado por intentos fallidos; un administrador lo desarchiva en Odoo (403).
public sealed class OperatorBlockedException()
    : Exception("Usuario bloqueado por 3 intentos fallidos.");
