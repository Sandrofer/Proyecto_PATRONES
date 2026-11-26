using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Pos.Frontend.Application;
using Pos.Frontend.Infrastructure;
using Pos.Frontend.Web;

// Punto de entrada de la aplicación Blazor WebAssembly.
var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// La API corre en otra computadora: su dirección se lee de
// wwwroot/appsettings.json ("ApiBaseUrl"), editable sin recompilar.
string apiBaseUrl = builder.Configuration["ApiBaseUrl"] ?? "http://localhost:5100";
builder.Services.AddPosFrontend(new Uri(apiBaseUrl.TrimEnd('/') + "/"));

// Antes de mostrar la aplicación se recupera la sesión guardada del navegador.
var host = builder.Build();
await host.Services.GetRequiredService<IAuthSession>().InitializeAsync();
await host.RunAsync();
