using System.Globalization;
using System.Text.RegularExpressions;

namespace BlazorUITestDesign.Api.Features.Inventory;

/// <summary>Query string of GET /inventory/dashboard, bound with [AsParameters].</summary>
public sealed record InventoryDashboardRequest(string? Date, string? Chamber, int? Days, bool? Refresh)
{
    private static readonly Regex ChamberPattern = new(@"^(\d{2}|M\d)$", RegexOptions.Compiled);

    /// <summary>Checks every value here as well; the procedure checks again.</summary>
    public bool TryValidate(DateTime today, out InventoryDashboardQuery query, out string error)
    {
        query = default!;
        error = "";

        if (!DateTime.TryParseExact(Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        { error = "Parameter 'date' is required as yyyy-MM-dd."; return false; }
        if (day.Date > today)
        { error = "Parameter 'date' cannot be in the future."; return false; }

        var days = Days ?? 30;
        if (days is < 1 or > 90)
        { error = "Parameter 'days' must be between 1 and 90."; return false; }

        var chamber = string.IsNullOrWhiteSpace(Chamber) ? null : Chamber.Trim().ToUpperInvariant();
        if (chamber is not null && !ChamberPattern.IsMatch(chamber))
        { error = "Parameter 'chamber' must be two digits (e.g. 07) or M plus one digit (e.g. M1)."; return false; }

        query = new InventoryDashboardQuery(day.Date, chamber, days, Refresh == true);
        return true;
    }
}

/// <summary>A validated request.</summary>
public sealed record InventoryDashboardQuery(DateTime Date, string? Chamber, int Days, bool Refresh)
{
    public string CacheKey => $"inventory|{Date:yyyy-MM-dd}|{Chamber}|{Days}";
}

/// <summary>Query string of GET /inventory/inbound-flow, bound with [AsParameters].</summary>
public sealed record InboundFlowRequest(string? Date, int? Days, bool? Refresh)
{
    public bool TryValidate(DateTime today, out InboundFlowQuery query, out string error)
    {
        query = default!;
        error = "";

        if (!DateTime.TryParseExact(Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        { error = "Parameter 'date' is required as yyyy-MM-dd."; return false; }
        if (day.Date > today)
        { error = "Parameter 'date' cannot be in the future."; return false; }

        var days = Days ?? 7;
        if (days is < 1 or > 90)
        { error = "Parameter 'days' must be between 1 and 90."; return false; }

        query = new InboundFlowQuery(day.Date, days, Refresh == true);
        return true;
    }
}

/// <summary>A validated inbound-flow request: booking dates from Date - Days + 1 to Date.</summary>
public sealed record InboundFlowQuery(DateTime Date, int Days, bool Refresh)
{
    public string CacheKey => $"inbound-flow|{Date:yyyy-MM-dd}|{Days}";
}
