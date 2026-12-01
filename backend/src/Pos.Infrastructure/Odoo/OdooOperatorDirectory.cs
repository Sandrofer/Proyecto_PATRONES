using System.Text.Json.Nodes;
using Pos.Application;
using Pos.Application.Ports;

namespace Pos.Infrastructure.Odoo;

// Adaptador: los cajeros son usuarios de Odoo. Se crean, desactivan y reciben
// permisos en Odoo (Ajustes > Usuarios); esta API no guarda ninguna lista de usuarios.
//  1. Odoo comprueba usuario + contraseña.
//  2. Con la API key de integración se comprueba el grupo "Punto de venta / Usuario".
public sealed class OdooOperatorDirectory(OdooJson2Client odoo) : IOperatorDirectory
{
    // Grupo de Odoo que da permiso de usar el punto de venta.
    public const string PosUserGroup = "point_of_sale.group_pos_user";
    // Quien pertenezca a uno de estos grupos ve las ventas de todos los cajeros:
    // "Punto de venta / Administrador" o el rol "Administrador" del usuario en Odoo.
    public const string PosManagerGroup = "point_of_sale.group_pos_manager";
    public const string SystemAdministratorGroup = "base.group_system";

    public async Task<Operator?> ValidateCredentialsAsync(string username, string password, CancellationToken ct)
    {
        // Paso 1: Odoo valida usuario y contraseña (null = credenciales incorrectas).
        int? uid = await odoo.AuthenticateAsync(username, password, ct);

        // Odoo (módulo pos_login_lock) cuenta el intento y dice si el usuario está bloqueado.
        // Un usuario bloqueado no entra ni siquiera con la contraseña correcta.
        var blocked = await odoo.CallAsync("res.users", "pos_login_attempt",
            new { login = username, success = uid is not null }, ct);
        if (blocked?.GetValue<bool>() == true)
            throw new OperatorBlockedException();
        if (uid is null)
            return null;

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

    // Pregunta a Odoo si el usuario pertenece a un grupo.
    async Task<bool> HasGroupAsync(int userId, string group, CancellationToken ct) =>
        await odoo.CallAsync("res.users", "has_group", new { ids = new[] { userId }, group_ext_id = group }, ct)
            is JsonValue v && v.TryGetValue<bool>(out bool member) && member;
}
