using System.Collections.Concurrent;

namespace Pos.Infrastructure.Odoo;

// Cuenta en memoria las contraseñas incorrectas seguidas de cada usuario.
// Al reiniciar la API el contador vuelve a 0; el bloqueo (usuario archivado) queda en Odoo.
public sealed class LoginAttempts
{
    public const int Maximum = 3;
    public const int MaximumAdmins = 5;

    private readonly Dictionary<string, int> _failures = new();
    private readonly object _lock = new();

    public int AddFailure(string username)
    {
        lock (_lock)
        {
            _failures.TryGetValue(username, out var count);
            return _failures[username] = count + 1;
        }
    }

    public void Reset(string username)
    {
        lock (_lock)
        {
            _failures.Remove(username);
        }
    }
}
