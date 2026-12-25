namespace BlazorUITestDesign.Models;

// Shapes of Inv.USP_INBOUND_FLOW's result sets (see db/fake/USP_INBOUND_FLOW_FAKE.sql).
// Property names match the SP's column names, so Dapper maps them by name. All weights are kg.

/// <summary>What every API answer that ran a procedure can tell about its load (shown under the date bar).</summary>
public interface IApiLoadInfo
{
    /// <summary>Time the database call took when the API ran the procedure.</summary>
    int DbMilliseconds { get; }

    /// <summary>When the API ran the procedure (UTC); a cached answer keeps the original time.</summary>
    DateTime LoadedAtUtc { get; }
}

public sealed class InboundFlow : IApiLoadInfo
{
    public InboundFlowSummary Summary { get; set; } = new();
    public List<InboundFlowLink> Links { get; set; } = [];
    public List<InboundFlowClient> ByClient { get; set; } = [];
    public int DbMilliseconds { get; set; }
    public DateTime LoadedAtUtc { get; set; }
}

/// <summary>Result set 1: the period and kg per outcome.</summary>
public sealed class InboundFlowSummary
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public int PoLines { get; set; }
    public int Bookings { get; set; }
    public int Clients { get; set; }
    public decimal PoKg { get; set; }
    public decimal AcceptedKg { get; set; }
    public decimal RejectedKg { get; set; }
    public decimal NotReceivedKg { get; set; }
    public decimal PendingKg { get; set; }
}

/// <summary>
/// Result set 2: one Sankey link. Level 1 = client to chamber type (accepted kg) or to Rejected / Not received / Pending;
/// level 2 = chamber type to chamber. There is no Accepted node.
/// </summary>
public sealed class InboundFlowLink
{
    public int Level { get; set; }
    public string Source { get; set; } = "";
    public string Target { get; set; } = "";
    public decimal Kg { get; set; }
    public int Lines { get; set; }
}

/// <summary>Result set 3: kg per client and outcome.</summary>
public sealed class InboundFlowClient
{
    public string ClientCode { get; set; } = "";
    public int PoLines { get; set; }
    public decimal PoKg { get; set; }
    public decimal AcceptedKg { get; set; }
    public decimal RejectedKg { get; set; }
    public decimal NotReceivedKg { get; set; }
    public decimal PendingKg { get; set; }
    public decimal? RejectedPct { get; set; }
}
