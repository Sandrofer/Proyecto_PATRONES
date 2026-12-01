using Pos.Shared;

namespace Pos.Frontend.Application;

// Sesión del cajero en el navegador (token y nombre).
public interface IAuthSession
{
    string? AccessToken { get; }
    string? OperatorName { get; }
    bool IsAuthenticated { get; }
    // Solo define qué se muestra; los permisos reales los aplica la API.
    bool IsAdministrator { get; }
    // Recupera la sesión guardada al abrir la aplicación.
    Task InitializeAsync();
    Task SignInAsync(LoginResponse response);
    Task SignOutAsync();
}
