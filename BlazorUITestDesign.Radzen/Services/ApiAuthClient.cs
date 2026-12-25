using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BlazorUITestDesign.Models;

namespace BlazorUITestDesign.Radzen.Services;

/// <summary>Calls POST /api/v1/auth/login. Its HttpClient has no bearer handler: login needs no token.</summary>
public sealed class ApiAuthClient(HttpClient http)
{
    public async Task<LoginResponse> LoginAsync(string email, string password)
    {
        HttpResponseMessage res;
        try
        {
            res = await http.PostAsJsonAsync("api/v1/auth/login", new LoginRequest(email, password));
        }
        catch (HttpRequestException)
        {
            throw new InvalidOperationException($"The API at {http.BaseAddress} does not answer. Is it running?");
        }

        using (res)
        {
            if (res.IsSuccessStatusCode)
                return await res.Content.ReadFromJsonAsync<LoginResponse>()
                       ?? throw new InvalidOperationException("The API returned an empty answer.");

            var detail = await ProblemDetail(res);
            throw new InvalidOperationException(detail ?? (res.StatusCode == HttpStatusCode.Unauthorized
                ? "Wrong email or password."
                : $"API error {(int)res.StatusCode} {res.ReasonPhrase}"));
        }
    }

    private static async Task<string?> ProblemDetail(HttpResponseMessage res)
    {
        try
        {
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            return doc.RootElement.TryGetProperty("detail", out var d) ? d.GetString() : null;
        }
        catch (JsonException) { return null; }
    }
}
