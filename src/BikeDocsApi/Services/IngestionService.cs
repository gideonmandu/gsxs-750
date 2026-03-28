using System.Security.Cryptography;
using System.Text;
using Azure;
using Azure.AI.FormRecognizer.DocumentAnalysis;
using Azure.AI.OpenAI;
using Azure.Search.Documents;
using Azure.Search.Documents.Models;
using BikeDocsApi.Models;
using OpenAI.Embeddings;

namespace BikeDocsApi.Services;

/// <summary>
/// Handles document ingestion: PDF extraction, chunking, embedding, and indexing.
/// </summary>
public class IngestionService
{
    private readonly DocumentAnalysisClient _docAnalysisClient;
    private readonly EmbeddingClient _embeddingClient;
    private readonly SearchClient _searchClient;
    private readonly ILogger<IngestionService> _logger;

    private const int MaxChunkLength = 2000;
    private const int ChunkOverlap = 200;

    public IngestionService(
        DocumentAnalysisClient docAnalysisClient,
        AzureOpenAIClient openAIClient,
        SearchClient searchClient,
        IConfiguration configuration,
        ILogger<IngestionService> logger)
    {
        _docAnalysisClient = docAnalysisClient;
        var embeddingDeployment = configuration["AzureOpenAI:EmbeddingDeployment"] ?? "text-embedding-3-small";
        _embeddingClient = openAIClient.GetEmbeddingClient(embeddingDeployment);
        _searchClient = searchClient;
        _logger = logger;
    }

    /// <summary>
    /// Ingests a PDF document from a stream: extracts text, chunks, embeds, and indexes.
    /// </summary>
    public async Task<IngestResponse> IngestPdfAsync(
        Stream pdfStream,
        string source,
        string sourceType,
        string? title,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting ingestion for source '{Source}'", source);

        // Extract text using Document Intelligence layout model
        var operation = await _docAnalysisClient.AnalyzeDocumentAsync(
            WaitUntil.Completed, "prebuilt-layout", pdfStream, cancellationToken: cancellationToken);
        var result = operation.Value;

        _logger.LogInformation("Extracted {PageCount} pages from '{Source}'", result.Pages.Count, source);

        // Chunk the extracted content by paragraphs
        var chunks = ChunkDocument(result, source, sourceType, title);
        _logger.LogInformation("Created {ChunkCount} chunks from '{Source}'", chunks.Count, source);

        if (chunks.Count == 0)
        {
            return new IngestResponse
            {
                Source = source,
                ChunkCount = 0,
                Message = "No content extracted from the document."
            };
        }

        // Generate embeddings for all chunks
        var chunkTexts = chunks.Select(c => c.Content).ToList();
        var embeddingResponse = await _embeddingClient.GenerateEmbeddingsAsync(chunkTexts, cancellationToken: cancellationToken);

        for (int i = 0; i < chunks.Count; i++)
        {
            chunks[i].ContentVector = embeddingResponse.Value[i].ToFloats();
        }

        // Upsert chunks into the search index
        var batch = IndexDocumentsBatch.Upload(chunks);
        await _searchClient.IndexDocumentsAsync(batch, cancellationToken: cancellationToken);

        _logger.LogInformation("Indexed {ChunkCount} chunks for '{Source}'", chunks.Count, source);

        return new IngestResponse
        {
            Source = source,
            ChunkCount = chunks.Count,
            Message = $"Successfully ingested {chunks.Count} chunks."
        };
    }

    /// <summary>
    /// Ingests a PDF document from a URL.
    /// </summary>
    public async Task<IngestResponse> IngestPdfFromUrlAsync(
        Uri pdfUrl,
        string sourceType,
        string? title,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting ingestion from URL '{Url}'", pdfUrl);

        var operation = await _docAnalysisClient.AnalyzeDocumentFromUriAsync(
            WaitUntil.Completed, "prebuilt-layout", pdfUrl, cancellationToken: cancellationToken);
        var result = operation.Value;

        var source = pdfUrl.ToString();
        var chunks = ChunkDocument(result, source, sourceType, title);

        if (chunks.Count == 0)
        {
            return new IngestResponse
            {
                Source = source,
                ChunkCount = 0,
                Message = "No content extracted from the document."
            };
        }

        var chunkTexts = chunks.Select(c => c.Content).ToList();
        var embeddingResponse = await _embeddingClient.GenerateEmbeddingsAsync(chunkTexts, cancellationToken: cancellationToken);

        for (int i = 0; i < chunks.Count; i++)
        {
            chunks[i].ContentVector = embeddingResponse.Value[i].ToFloats();
        }

        var batch = IndexDocumentsBatch.Upload(chunks);
        await _searchClient.IndexDocumentsAsync(batch, cancellationToken: cancellationToken);

        _logger.LogInformation("Indexed {ChunkCount} chunks for URL '{Url}'", chunks.Count, pdfUrl);

        return new IngestResponse
        {
            Source = source,
            ChunkCount = chunks.Count,
            Message = $"Successfully ingested {chunks.Count} chunks."
        };
    }

    private static List<DocumentChunk> ChunkDocument(
        AnalyzeResult result, string source, string sourceType, string? title)
    {
        var chunks = new List<DocumentChunk>();
        var currentChunk = new StringBuilder();
        int? currentPage = null;

        foreach (var paragraph in result.Paragraphs)
        {
            var region = paragraph.BoundingRegions.FirstOrDefault();
            int? pageNumber = region.PageNumber > 0 ? region.PageNumber : null;

            // If adding this paragraph exceeds the chunk limit, save the current chunk
            if (currentChunk.Length + paragraph.Content.Length > MaxChunkLength && currentChunk.Length > 0)
            {
                chunks.Add(CreateChunk(currentChunk.ToString(), source, sourceType, title, currentPage));
                // Keep overlap from end of previous chunk
                var overlapText = currentChunk.Length > ChunkOverlap
                    ? currentChunk.ToString()[(currentChunk.Length - ChunkOverlap)..]
                    : string.Empty;
                currentChunk.Clear();
                currentChunk.Append(overlapText);
            }

            currentPage = pageNumber ?? currentPage;
            if (currentChunk.Length > 0)
                currentChunk.AppendLine();
            currentChunk.Append(paragraph.Content);
        }

        // Add any remaining content
        if (currentChunk.Length > 0)
        {
            chunks.Add(CreateChunk(currentChunk.ToString(), source, sourceType, title, currentPage));
        }

        // Also process tables as atomic chunks
        foreach (var table in result.Tables)
        {
            var tableContent = new StringBuilder();
            var tableRegion = table.BoundingRegions.FirstOrDefault();
            int? pageNumber = tableRegion.PageNumber > 0 ? tableRegion.PageNumber : null;

            for (int row = 0; row < table.RowCount; row++)
            {
                var rowCells = table.Cells.Where(c => c.RowIndex == row).OrderBy(c => c.ColumnIndex);
                tableContent.AppendLine(string.Join(" | ", rowCells.Select(c => c.Content)));
            }

            if (tableContent.Length > 0)
            {
                chunks.Add(CreateChunk(tableContent.ToString(), source, sourceType, title, pageNumber));
            }
        }

        return chunks;
    }

    private static DocumentChunk CreateChunk(
        string content, string source, string sourceType, string? title, int? pageNumber)
    {
        var id = GenerateChunkId(source, content);
        return new DocumentChunk
        {
            Id = id,
            Content = content,
            Source = source,
            SourceType = sourceType,
            PageNumber = pageNumber,
            Title = title ?? string.Empty
        };
    }

    private static string GenerateChunkId(string source, string content)
    {
        var input = $"{source}:{content}";
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hashBytes)[..32].ToLowerInvariant();
    }
}
