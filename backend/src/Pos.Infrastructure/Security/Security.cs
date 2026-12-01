using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Pos.Application.Ports;
using Pos.Shared;

namespace Pos.Infrastructure.Security;

// Opciones del token JWT (sección "Jwt" de la configuración).
public sealed class JwtOptions
{
    public const string Section = "Jwt";
    // Quién emite el token.
    public string Issuer { get; set; } = "pos-odoo-api";
    // Para quién se emite el token.
    public string Audience { get; set; } = "pos-odoo-frontend";
    // Secreto (>= 32 caracteres): user-secrets o variables de entorno.
    public string SigningKey { get; set; } = "";
    // Minutos de vigencia del token (480 = 8 horas, un turno).
    public int ExpirationMinutes { get; set; } = 480;
}

// Emite el token que el navegador usa durante todo el turno. Lleva el id de
// usuario de Odoo del cajero para que cada venta se registre a su nombre.
public sealed class JwtTokenIssuer(IOptions<JwtOptions> options, TimeProvider clock) : ITokenIssuer
{
    // Nombres de los datos (claims) propios que se guardan dentro del token.
    public const string OdooUserIdClaim = "odoo_uid";
    public const string DisplayNameClaim = "display_name";
    public const string PosAdministratorClaim = "pos_admin";

    // Crea y firma un token con el usuario, el nombre visible y el id de Odoo del cajero.
    public LoginResponse Issue(Operator op)
    {
        var jwt = options.Value;
        DateTime expires = clock.GetUtcNow().UtcDateTime.AddMinutes(jwt.ExpirationMinutes);

        var token = new JwtSecurityToken(
            jwt.Issuer,
            jwt.Audience,
            [
                new Claim(ClaimTypes.Name, op.Username),
                new Claim(DisplayNameClaim, op.DisplayName),
                new Claim(OdooUserIdClaim, op.OdooUserId.ToString()),
                new Claim(PosAdministratorClaim, op.IsAdministrator ? "true" : "false")
            ],
            expires: expires,
            signingCredentials: new SigningCredentials(SigningKey(jwt), SecurityAlgorithms.HmacSha256));

        return new LoginResponse(new JwtSecurityTokenHandler().WriteToken(token), expires, op.DisplayName,
            op.IsAdministrator);
    }

    // Clave simétrica con la que se firma y se valida el token.
    public static SymmetricSecurityKey SigningKey(JwtOptions jwt) => new(Encoding.UTF8.GetBytes(jwt.SigningKey));
}

// Obtiene el cajero de la solicitud actual leyendo los datos del token ya validado.
public sealed class HttpContextCurrentOperator(IHttpContextAccessor accessor) : ICurrentOperator
{
    ClaimsPrincipal? User => accessor.HttpContext?.User;

    // Nombre visible del cajero.
    public string Name => User?.FindFirstValue(JwtTokenIssuer.DisplayNameClaim)
        ?? User?.Identity?.Name
        ?? "desconocido";

    // Id del cajero en Odoo (null si el token no lo trae).
    public int? OdooUserId =>
        int.TryParse(User?.FindFirstValue(JwtTokenIssuer.OdooUserIdClaim), out int id) ? id : null;

    // Sin el dato en el token, el cajero se trata como no administrador.
    public bool IsAdministrator => User?.FindFirstValue(JwtTokenIssuer.PosAdministratorClaim) == "true";
}
