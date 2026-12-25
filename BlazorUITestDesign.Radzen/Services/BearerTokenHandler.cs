using System.Net;
using System.Net.Http.Headers;

namespace BlazorUITestDesign.Radzen.Services;

/// <summary>
/// Sits inside the inventory HttpClient: adds "Authorization: Bearer &lt;token&gt;" to every request, and signs out
/// when the API answers 401 (token expired, or the API restarted with a new key). Signing out makes the
/// router show the login page.
/// </summary>
public sealed class BearerTokenHandler(JwtAuthStateProvider auth) : DelegatingHandler(new HttpClientHandler())
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (await auth.GetTokenAsync() is { } token)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await base.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            await auth.SignOutAsync();
        return response;
    }
}
