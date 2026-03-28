namespace BikeDocsApi.Models;

/// <summary>
/// Request body for the query endpoint.
/// </summary>
public class QueryRequest
{
    /// <summary>
    /// The natural language question to answer.
    /// </summary>
    public string Question { get; set; } = string.Empty;

    /// <summary>
    /// Optional source type filter (e.g., "manual", "spec-sheet", "article").
    /// </summary>
    public string? SourceTypeFilter { get; set; }

    /// <summary>
    /// Number of top chunks to retrieve (default: 5).
    /// </summary>
    public int TopK { get; set; } = 5;
}

/// <summary>
/// Response body for the query endpoint.
/// </summary>
public class QueryResponse
{
    public string Answer { get; set; } = string.Empty;
    public List<SourceCitation> Citations { get; set; } = [];
}

/// <summary>
/// A citation reference for a source document.
/// </summary>
public class SourceCitation
{
    public string Source { get; set; } = string.Empty;
    public string SourceType { get; set; } = string.Empty;
    public int? PageNumber { get; set; }
    public string Title { get; set; } = string.Empty;
    public string RelevantContent { get; set; } = string.Empty;
}
