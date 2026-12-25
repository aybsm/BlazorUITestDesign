using System.Security.Claims;
using System.Text.Json;
using BlazorUITestDesign.Models;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;

namespace BlazorUITestDesign.Radzen.Services;

/// <summary>
/// Holds the API's access token and tells Blazor who is signed in ([Authorize], AuthorizeView).
/// The token is kept in sessionStorage: it survives a page reload, and is gone when the tab is closed.
/// Expiry comes from the login answer, so the token itself is never decoded here (the API checks it).
/// </summary>
public sealed class JwtAuthStateProvider(IJSRuntime js) : AuthenticationStateProvider
{
    private const string StorageKey = "inventory-api-login";
    private static readonly AuthenticationState Anonymous = new(new ClaimsPrincipal(new ClaimsIdentity()));

    private LoginResponse? login;
    private bool loaded;

    public override async Task<AuthenticationState> GetAuthenticationStateAsync() =>
        await GetTokenAsync() is null ? Anonymous : SignedIn(login!);

    /// <summary>The token to send, or null when signed out or expired.</summary>
    public async ValueTask<string?> GetTokenAsync()
    {
        if (!loaded)
        {
            loaded = true;
            var json = await js.InvokeAsync<string?>("sessionStorage.getItem", StorageKey);
            if (!string.IsNullOrEmpty(json))
            {
                try { login = JsonSerializer.Deserialize<LoginResponse>(json); }
                catch (JsonException) { login = null; }
            }
        }

        if (login is not null && DateTime.UtcNow >= login.ExpiresAtUtc)
            await SignOutAsync();

        return login?.AccessToken;
    }

    public async Task SignInAsync(LoginResponse answer)
    {
        login = answer;
        loaded = true;
        await js.InvokeVoidAsync("sessionStorage.setItem", StorageKey, JsonSerializer.Serialize(answer));
        NotifyAuthenticationStateChanged(Task.FromResult(SignedIn(answer)));
    }

    public async Task SignOutAsync()
    {
        var wasSignedIn = login is not null;
        login = null;
        loaded = true;
        await js.InvokeVoidAsync("sessionStorage.removeItem", StorageKey);
        if (wasSignedIn) NotifyAuthenticationStateChanged(Task.FromResult(Anonymous));
    }

    private static AuthenticationState SignedIn(LoginResponse answer) =>
        new(new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, answer.Email), new Claim(ClaimTypes.Email, answer.Email)],
            authenticationType: "jwt")));
}
