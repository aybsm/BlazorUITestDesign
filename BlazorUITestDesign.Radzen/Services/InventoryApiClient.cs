using System.Net.Http.Json;
using System.Text.Json;
using BlazorUITestDesign.Models;

namespace BlazorUITestDesign.Radzen.Services;

/// <summary>
/// Calls BlazorUITestDesign.Api. Scoped = one per browser tab in WebAssembly, so the answers kept here
/// let the inventory pages share one load (the procedure takes about 30 s on the first call of a date).
/// </summary>
public sealed class InventoryApiClient(HttpClient http, DateTime firstDate, DateTime? lastDate = null)
{
    private readonly Dictionary<string, object> answers = new();

    /// <summary>First snapshot date in the database (InventoryApi:FirstDate).</summary>
    public DateTime FirstDate { get; } = firstDate.Date;

    /// <summary>Latest snapshot in the database (InventoryApi:LastDate); without it, yesterday (the SOH is counted after 00:00).</summary>
    public DateTime LastDate { get; } = (lastDate ?? DateTime.Today.AddDays(-1)).Date;

    /// <summary>The date picked on any inventory page; the other pages open on the same date. Starts at LastDate.</summary>
    public DateTime SelectedDate { get; set; } = (lastDate ?? DateTime.Today.AddDays(-1)).Date;

    public string? SelectedChamber { get; set; }

    /// <summary>Forget the loaded answers (on sign-out).</summary>
    public void ClearCache() => answers.Clear();

    public bool IsLoaded(DateTime date, string? chamber = null, int days = 30) => answers.ContainsKey(Url(date, chamber, days));

    public Task<InventoryDashboard> GetDashboardAsync(DateTime date, string? chamber = null, int days = 30, bool refresh = false) =>
        GetAsync<InventoryDashboard>(Url(date, chamber, days), refresh);

    /// <summary>Inbound flow in kg for the booking dates date - days + 1 .. date (made-up data only).</summary>
    public Task<InboundFlow> GetInboundFlowAsync(DateTime date, int days = 7, bool refresh = false) =>
        GetAsync<InboundFlow>($"api/v1/inventory/inbound-flow?date={date:yyyy-MM-dd}&days={days}", refresh);

    private async Task<T> GetAsync<T>(string url, bool refresh) where T : class
    {
        if (!refresh && answers.TryGetValue(url, out var hit) && hit is T known) return known;

        using var res = await http.GetAsync(refresh ? url + "&refresh=true" : url);
        if (!res.IsSuccessStatusCode)
            throw new InvalidOperationException(await ProblemText(res));

        var data = await res.Content.ReadFromJsonAsync<T>()
                   ?? throw new InvalidOperationException("The API returned an empty answer.");
        answers[url] = data;
        return data;
    }

    private static string Url(DateTime date, string? chamber, int days) =>
        $"api/v1/inventory/dashboard?date={date:yyyy-MM-dd}&days={days}" +
        (string.IsNullOrEmpty(chamber) ? "" : "&chamber=" + Uri.EscapeDataString(chamber));

    // The API answers errors as RFC 7807 problem details; show its "detail" text.
    private static async Task<string> ProblemText(HttpResponseMessage res)
    {
        // 401 has no body. BearerTokenHandler has already signed out, so the router moves to the login page.
        if (res.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return "Your sign-in has ended. Please sign in again.";

        try
        {
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            if (doc.RootElement.TryGetProperty("detail", out var d) && d.GetString() is { Length: > 0 } text)
                return text;
        }
        catch (JsonException) { }
        return $"API error {(int)res.StatusCode} {res.ReasonPhrase}";
    }
}
