using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Pos.Api;
using Pos.Application;
using Pos.Infrastructure;
using Pos.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);

// Raíz de composición: el único lugar que conoce todas las capas.
builder.Services.AddPosApplication();
builder.Services.AddPosInfrastructure(builder.Configuration);

// Autenticación con JWT: se valida emisor, audiencia y firma de cada token.
var jwt = builder.Configuration.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o => o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = jwt.Issuer,
        ValidAudience = jwt.Audience,
        IssuerSigningKey = JwtTokenIssuer.SigningKey(jwt),
        ValidateIssuerSigningKey = true,
        ClockSkew = TimeSpan.FromMinutes(1)
    });
builder.Services.AddAuthorization();

// Límite de intentos de inicio de sesión: 10 por minuto por dirección IP.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

// El frontend corre en otra computadora, así que el navegador necesita CORS.
// Cors:AllowedOrigins lista las URL del frontend; "*" permite cualquier origen
// (aceptable aquí porque la autenticación usa tokens Bearer, no cookies).
string[] origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
{
    if (origins.Contains("*")) p.AllowAnyOrigin();
    else p.WithOrigins(origins);
    p.AllowAnyHeader().AllowAnyMethod();
}));

// Manejo uniforme de errores (ProblemDetails) y documentación OpenAPI.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ProblemDetailsExceptionHandler>();
builder.Services.AddOpenApi();

var app = builder.Build();

// Orden del pipeline HTTP: errores, CORS, límite de intentos, autenticación y autorización.
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi();
// Endpoint de salud: lo usan los scripts y el frontend para saber si la API responde.
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapPosEndpoints();

app.Run();

// Expuesto para WebApplicationFactory en las pruebas.
public partial class Program;
