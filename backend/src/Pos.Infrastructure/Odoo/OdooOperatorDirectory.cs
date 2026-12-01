using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Pos.Application;
using Pos.Application.Ports;

namespace Pos.Infrastructure.Odoo;

// Adaptador: los cajeros son usuarios de Odoo. Se crean, desactivan y reciben
// permisos en Odoo (Ajustes > Usuarios); esta API no guarda ninguna lista de usuarios.
//  1. Odoo comprueba usuario + contraseña.
//  2. Con la API key de integración se comprueba el grupo "Punto de venta / Usuario".
// Bloqueo: tras 3 contraseñas incorrectas seguidas la API archiva al usuario en Odoo. Un archivado no
// puede iniciar sesión; el administrador lo desbloquea desarchivándolo (Ajustes > Usuarios > filtro Archivados).
public sealed class OdooOperatorDirectory(OdooJson2Client odoo) : IOperatorDirectory
{
    // Grupo de Odoo que da permiso de usar el punto de venta.
    public const string PosUserGroup = "point_of_sale.group_pos_user";
    // Quien pertenezca a uno de estos grupos ve las ventas de todos los cajeros:
    // "Punto de venta / Administrador" o el rol "Administrador" del usuario en Odoo.
    public const string PosManagerGroup = "point_of_sale.group_pos_manager";
    public const string SystemAdministratorGroup = "base.group_system";
    // Contraseñas incorrectas seguidas que bloquean a un usuario.
    public const int MaxFailedAttempts = 3;

    // Fallos seguidos por usuario (en memoria: se reinician al reiniciar la API o al iniciar sesión bien).
    static readonly ConcurrentDictionary<string, int> FailedAttempts = new(StringComparer.OrdinalIgnoreCase);

    public async Task<Operator?> ValidateCredentialsAsync(string username, string password, CancellationToken ct)
    {
        // Paso 1: Odoo valida usuario y contraseña (null = credenciales incorrectas).
        int? uid = await odoo.AuthenticateAsync(username, password, ct);

        if (uid is null)
        {
            await RegisterFailureAsync(username, ct);
            return null;
        }
        FailedAttempts.TryRemove(username, out _);

        // Paso 2: el usuario debe pertenecer al grupo de Punto de venta.
        if (!await HasGroupAsync(uid.Value, PosUserGroup, ct))
            throw new OperatorNotAuthorizedException();
        bool isAdministrator = await HasGroupAsync(uid.Value, PosManagerGroup, ct)
            || await HasGroupAsync(uid.Value, SystemAdministratorGroup, ct);

        // Se leen el nombre y el usuario para mostrarlos y firmar el token.
        var rows = await odoo.CallAsync("res.users", "search_read",
            new { domain = new object[] { new object[] { "id", "=", uid.Value } }, fields = new[] { "name", "login" } }, ct)
            as JsonArray;
        var user = rows?.FirstOrDefault();
        string login = user?["login"]?.GetValue<string>() ?? username;
        string name = user?["name"]?.GetValue<string>() ?? login;

        return new Operator(uid.Value, login, name, isAdministrator);
    }

    // Cuenta una contraseña incorrecta. Un usuario ya archivado está bloqueado; con el tercer fallo se archiva.
    async Task RegisterFailureAsync(string username, CancellationToken ct)
    {
        // Se busca incluyendo archivados (Odoo oculta por defecto a los archivados).
        var rows = await odoo.CallAsync("res.users", "search_read", new
        {
            domain = new object[] { new object[] { "login", "=", username }, new object[] { "active", "in", new[] { true, false } } },
            fields = new[] { "id", "active" },
            limit = 1
        }, ct) as JsonArray;
        var user = rows?.FirstOrDefault();
        if (user is null)
            return; // el usuario no existe: no hay nada que bloquear

        if (user["active"]?.GetValue<bool>() == false)
            throw new OperatorBlockedException();

        int attempts = FailedAttempts.AddOrUpdate(username, 1, (_, n) => n + 1);
        if (attempts < MaxFailedAttempts)
            return;

        int id = user["id"]!.GetValue<int>();
        // Los administradores nunca se bloquean.
        if (await HasGroupAsync(id, SystemAdministratorGroup, ct))
            return;
        await odoo.CallAsync("res.users", "write", new { ids = new[] { id }, vals = new { active = false } }, ct);
        FailedAttempts.TryRemove(username, out _);
        throw new OperatorBlockedException();
    }

    // Pregunta a Odoo si el usuario pertenece a un grupo.
    async Task<bool> HasGroupAsync(int userId, string group, CancellationToken ct) =>
        await odoo.CallAsync("res.users", "has_group", new { ids = new[] { userId }, group_ext_id = group }, ct)
            is JsonValue v && v.TryGetValue<bool>(out bool member) && member;
}
