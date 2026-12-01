using Pos.Shared;

namespace Pos.Application.Auth;

// Puerto de entrada: caso de uso "iniciar sesión".
public interface ILoginInputPort
{
    Task<LoginResponse> HandleAsync(LoginRequest request, CancellationToken ct);
}
