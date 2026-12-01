using Pos.Shared;

namespace Pos.Frontend.Application;

// Caso de uso: iniciar sesión. Devuelve un mensaje de error o null si todo salió bien.
public sealed class LoginUseCase(IPosApi api, IAuthSession session)
{
    public async Task<string?> ExecuteAsync(string username, string password)
    {
        // Validaciones inmediatas antes de llamar a la API.
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return "Ingrese usuario y contraseña.";
        if (InputRules.ValidateUsername(username) is string usernameError)
            return usernameError;

        var result = await api.LoginAsync(new LoginRequest(username.Trim(), password));
        if (!result.IsSuccess)
            return result.Error;

        // Con la respuesta correcta se guarda la sesión (token y nombre del cajero).
        await session.SignInAsync(result.Value!);
        return null;
    }
}
