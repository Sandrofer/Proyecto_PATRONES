using System.Text.Json;
using Microsoft.JSInterop;
using Pos.Frontend.Application;
using Pos.Shared;

namespace Pos.Frontend.Infrastructure;

// Guarda el JWT del cajero en el localStorage del navegador: la sesión se mantiene al
// cerrar la pestaña, hasta que el cajero sale o el token vence. La API key de Odoo nunca
// llega al navegador.
public sealed class BrowserAuthSession(IJSRuntime js) : IAuthSession
{
    // Nombre con el que se guarda la sesión en el navegador.
    const string StorageKey = "pos.auth";
    // Sesión actual (null = no hay sesión iniciada).
    LoginResponse? _current;

    public event Action? Changed;

    // El token solo se entrega mientras no haya vencido.
    public string? AccessToken => IsAuthenticated ? _current!.AccessToken : null;
    public string? OperatorName => _current?.OperatorName;
    public bool IsAuthenticated => _current is not null && _current.ExpiresAtUtc > DateTime.UtcNow;
    public bool IsAdministrator => IsAuthenticated && _current!.IsAdministrator;

    // Recupera la sesión guardada (por ejemplo, tras recargar la página).
    public async Task InitializeAsync()
    {
        try
        {
            string? json = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
            _current = string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<LoginResponse>(json);
            // Una sesión vencida no se conserva en el equipo.
            if (_current is not null && !IsAuthenticated)
                await SignOutAsync();
        }
        catch (Exception ex) when (ex is JSException or JsonException)
        {
            _current = null;
        }
    }

    // Inicia sesión: guarda la respuesta del login en memoria y en el navegador.
    public async Task SignInAsync(LoginResponse response)
    {
        _current = response;
        await js.InvokeVoidAsync("localStorage.setItem", StorageKey, JsonSerializer.Serialize(response));
        Changed?.Invoke();
    }

    // Cierra la sesión: borra los datos en memoria y en el navegador.
    public async Task SignOutAsync()
    {
        _current = null;
        await js.InvokeVoidAsync("localStorage.removeItem", StorageKey);
        Changed?.Invoke();
    }
}
