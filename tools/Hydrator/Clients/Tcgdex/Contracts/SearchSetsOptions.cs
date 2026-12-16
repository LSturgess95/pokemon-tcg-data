namespace Hydrator.Clients.Tcgdex.Contracts;

/// <summary>
/// Optional filters for searching sets. TCGdex supports a much richer filter
/// mini-language on every field (<c>eq:</c>, <c>gte:</c>, <c>null:</c>, piped
/// multi-values, etc.) — this only exposes <see cref="Name"/>, the common
/// case, using the API's default "contains, case-insensitive" match. See
/// TCGdex's filtering docs if a query needs more than that.
/// </summary>
public sealed record SearchSetsOptions
{
    /// <summary>Matches sets whose name contains this text (case-insensitive).</summary>
    public string? Name { get; init; }

    /// <summary>Field to sort by. Defaults server-side to release date, then local id, then id.</summary>
    public string? SortField { get; init; }

    public SortOrder? SortOrder { get; init; }

    /// <summary>1-based. Omitted entirely (along with <see cref="ItemsPerPage"/>) returns every matching set, unpaginated.</summary>
    public int? Page { get; init; }

    /// <summary>Defaults to 100 server-side once <see cref="Page"/> is set.</summary>
    public int? ItemsPerPage { get; init; }
}
