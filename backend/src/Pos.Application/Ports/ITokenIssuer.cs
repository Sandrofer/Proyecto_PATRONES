using Pos.Shared;

namespace Pos.Application.Ports;

// Emite el token de sesión (JWT) para un cajero autenticado.
public interface ITokenIssuer
{
    LoginResponse Issue(Operator op);
}
