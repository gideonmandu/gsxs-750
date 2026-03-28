namespace BikeDocsApi.Models;

/// <summary>
/// Represents a chunk of content stored in the AI Search index.
/// </summary>
public class DocumentChunk
{
    public string Id { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public ReadOnlyMemory<float> ContentVector { get; set; }
    public string Source { get; set; } = string.Empty;
    public string SourceType { get; set; } = string.Empty;
    public int? PageNumber { get; set; }
    public string Title { get; set; } = string.Empty;
}
