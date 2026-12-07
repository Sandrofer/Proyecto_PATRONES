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
