using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Pos.Application.Ports;
using Pos.Shared;

namespace Pos.Infrastructure.Security;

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
