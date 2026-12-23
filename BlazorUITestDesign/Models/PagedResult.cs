namespace BlazorUITestDesign.Models;

/// <summary>One page of rows plus the total row count on the server.</summary>
public record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Skip, int Limit);
