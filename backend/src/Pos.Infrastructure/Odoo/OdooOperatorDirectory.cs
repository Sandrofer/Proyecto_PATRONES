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

    public async Task<Operator?> ValidateCredentialsAsync(string username, string password, CancellationToken ct)
    {
        // Paso 1: Odoo valida usuario y contraseña (null = credenciales incorrectas).
        int? uid = await odoo.AuthenticateAsync(username, password, ct);
        if (uid is null)
            return null;

        // Paso 2: el usuario debe pertenecer al grupo de Punto de venta.
        var hasPos = await odoo.CallAsync("res.users", "has_group",
            new { ids = new[] { uid.Value }, group_ext_id = PosUserGroup }, ct);
        if (hasPos is not JsonValue v || !v.TryGetValue<bool>(out bool allowed) || !allowed)
            throw new OperatorNotAuthorizedException();

        // Se leen el nombre y el usuario para mostrarlos y firmar el token.
        var rows = await odoo.CallAsync("res.users", "search_read",
            new { domain = new object[] { new object[] { "id", "=", uid.Value } }, fields = new[] { "name", "login" } }, ct)
            as JsonArray;
        var user = rows?.FirstOrDefault();
        string login = user?["login"]?.GetValue<string>() ?? username;
        string name = user?["name"]?.GetValue<string>() ?? login;

        return new Operator(uid.Value, login, name);
    }
}
