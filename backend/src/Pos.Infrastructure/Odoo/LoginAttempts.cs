using System.Collections.Concurrent;

namespace Pos.Infrastructure.Odoo;

// Cuenta en memoria las contraseñas incorrectas seguidas de cada usuario.
// Al reiniciar la API el contador vuelve a 0; el bloqueo (usuario archivado) queda en Odoo.
public sealed class LoginAttempts
{
    public const int Maximum = 3;

    readonly ConcurrentDictionary<string, int> _failures = new();

    // Suma un fallo y devuelve cuántos van.
    public int AddFailure(string username) => _failures.AddOrUpdate(username, 1, (_, count) => count + 1);

    public void Reset(string username) => _failures.TryRemove(username, out _);
}
