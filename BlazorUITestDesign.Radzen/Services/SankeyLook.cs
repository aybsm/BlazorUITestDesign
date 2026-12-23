using BlazorUITestDesign.Models;

namespace BlazorUITestDesign.Radzen.Services;

public sealed record SankeyGradient(string Id, string From, string To);

/// <summary>LinkFills for RadzenSankeyDiagram plus the SVG gradients they point to.</summary>
public sealed record SankeyGradientSet(List<string> LinkFills, List<SankeyGradient> Gradients);

/// <summary>
/// Gradient links for RadzenSankeyDiagram, which has no gradient option of its own.
/// Radzen numbers Sankey nodes in order of first appearance in the data (source, then target, link by link)
/// and paints node i with --rz-series-(i+1); links are drawn in data order. One gradient per link follows that,
/// from the source node's colour to the target node's colour. Stops use theme variables, so themes and dark mode apply.
/// </summary>
public static class SankeyLook
{
    public static SankeyGradientSet Gradients(IReadOnlyList<SankeyFlow> flows, string idPrefix)
    {
        var index = new Dictionary<string, int>();
        int Node(string name) => index.TryGetValue(name, out var i) ? i : index[name] = index.Count;
        static string Color(int i) => $"var(--rz-series-{i % 24 + 1})";

        var gradients = flows
            .Select((f, k) => new SankeyGradient($"{idPrefix}-{k}", Color(Node(f.Source)), Color(Node(f.Target))))
            .ToList();
        return new SankeyGradientSet(gradients.Select(g => $"url(#{g.Id})").ToList(), gradients);
    }
}
