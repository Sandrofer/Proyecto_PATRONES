using Pos.Application.Ports;
using Pos.Shared;

namespace Pos.Application.Auth;

// Puerto de entrada: caso de uso "iniciar sesión".
public interface ILoginInputPort
{
    Task<LoginResponse> HandleAsync(LoginRequest request, CancellationToken ct);
}

// Los cajeros inician sesión con su usuario de Odoo. El caso de uso no sabe que el
// directorio es Odoo: solo depende de IOperatorDirectory (Inversión de Dependencias).
public sealed class LoginInteractor(IOperatorDirectory operators, ITokenIssuer tokens) : ILoginInputPort
{
    public async Task<LoginResponse> HandleAsync(LoginRequest request, CancellationToken ct)
    {
        // Validaciones de entrada: obligatorios, caracteres permitidos y longitud máxima.
        if (string.IsNullOrWhiteSpace(request?.Username) || string.IsNullOrWhiteSpace(request.Password))
            throw ValidationException.For("credentials", "Ingrese usuario y contraseña.");
        if (InputRules.ValidateUsername(request.Username) is string error)
            throw ValidationException.For("username", error);
        if (request.Password.Length > 100)
            throw ValidationException.For("password", "La contraseña es demasiado larga.");

        // Se validan las credenciales contra Odoo; si son incorrectas, acceso denegado.
        var op = await operators.ValidateCredentialsAsync(request.Username.Trim(), request.Password, ct)
            ?? throw new AuthenticationFailedException();

        // Con credenciales válidas se emite el token de sesión.
        return tokens.Issue(op);
    }
}
