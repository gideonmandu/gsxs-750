namespace BikeDocsApi.Models;

/// <summary>
/// Request body for the ingest endpoint.
/// </summary>
public class IngestRequest
{
    /// <summary>
    /// URL of the document to ingest (PDF or web article).
    /// </summary>
    public string? Url { get; set; }

    /// <summary>
    /// Source type: "manual", "spec-sheet", or "article".
    /// </summary>
    public string SourceType { get; set; } = "manual";

    /// <summary>
    /// Optional title for the document.
    /// </summary>
    public string? Title { get; set; }
}

/// <summary>
/// Response body for the ingest endpoint.
/// </summary>
public class IngestResponse
{
    public string Source { get; set; } = string.Empty;
    public int ChunkCount { get; set; }
    public string Message { get; set; } = string.Empty;
}
