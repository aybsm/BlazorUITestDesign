using System.Globalization;

namespace BlazorUITestDesign.Radzen.Services;

/// <summary>Colours and labels shared by the inventory pages.</summary>
public static class InventoryLook
{
    // Twelve colours that stay apart from each other on light and dark backgrounds.
    private static readonly string[] ClientPalette =
    {
        "#4E79A7", "#F28E2B", "#59A14F", "#E15759", "#76B7B2", "#EDC948",
        "#B07AA1", "#FF9DA7", "#9C755F", "#2F9E44", "#7048E8", "#1098AD",
    };

    /// <summary>
    /// Same client, same colour, on every page and every day: the colour comes from the client code,
    /// not from the order clients happen to appear in. With more clients than colours some share one;
    /// clicking a client in the legend highlights it.
    /// </summary>
    public static string ClientColor(string? client)
    {
        if (string.IsNullOrEmpty(client)) return "var(--rz-base-400)";
        if (client == "MIXED") return "var(--rz-base-800)";
        uint h = 2166136261; // FNV-1a
        foreach (var c in client) { h ^= c; h *= 16777619; }
        return ClientPalette[h % (uint)ClientPalette.Length];
    }

    public static readonly (string Key, string Label, string Color)[] ExpiryBuckets =
    {
        ("EXPIRED", "Expired", "#C92A2A"),
        ("D0_7", "0-7 days", "#F76707"),
        ("D8_30", "8-30 days", "#F59F00"),
        ("D31_90", "31-90 days", "#94D82D"),
        ("D90_PLUS", "> 90 days", "#2F9E44"),
        ("NO_EXP", "No expiry", "#ADB5BD"),
    };

    public static string ExpiryColor(int? daysToExp) => daysToExp switch
    {
        null => "#ADB5BD",
        < 0 => "#C92A2A",
        <= 7 => "#F76707",
        <= 30 => "#F59F00",
        <= 90 => "#94D82D",
        _ => "#2F9E44",
    };

    // Weight statuses from the procedure, grouped to pallet level (the per-product checks are folded into "Header only").
    public static readonly (string Group, string Label, string Color, string[] Statuses)[] WeightGroups =
    {
        ("VERIFIED", "Verified by serial weight", "#2F9E44", new[] { "VERIFIED" }),
        ("HEADER", "Pallet header only", "#4E79A7", new[] { "HEADER_OK", "HEADER_OFF", "HEADER_NO_PEER" }),
        ("ZERO", "Weight is 0", "#C92A2A", new[] { "ZERO_WEIGHT" }),
        ("MISMATCH", "Does not match serial weight", "#F76707", new[] { "SERIAL_MISMATCH" }),
        ("PARTIAL", "Serial weight on some UIDs only", "#F59F00", new[] { "PARTIAL_SERIAL" }),
        ("INCONSISTENT", "Different weights on one pallet", "#B07AA1", new[] { "INCONSISTENT" }),
    };

    public static string WeightGroupOf(string status) =>
        WeightGroups.FirstOrDefault(g => g.Statuses.Contains(status)).Group ?? "HEADER";

    /// <summary>Occupancy colour: below 80% fine, 80-90% getting full, 90% and up full.</summary>
    public static string OccupancyColor(double pct) => pct >= 90 ? "var(--rz-danger)" : pct >= 80 ? "var(--rz-warning)" : "var(--rz-success)";

    public static string ChamberLabel(string kind, string chamber) => kind == "MEZZANINE" ? chamber : "C" + chamber;

    public static string Pct(double value) => value.ToString("0.0", CultureInfo.InvariantCulture) + "%";

    public static double Percent(int part, int total) => total == 0 ? 0 : 100.0 * part / total;
}
