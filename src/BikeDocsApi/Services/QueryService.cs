using System.Text;
using Azure.AI.OpenAI;
using Azure.Search.Documents;
using Azure.Search.Documents.Models;
using BikeDocsApi.Models;
using OpenAI.Chat;
using OpenAI.Embeddings;

namespace BikeDocsApi.Services;

/// <summary>
/// Handles hybrid search + GPT-4o RAG for answering questions.
/// </summary>
public class QueryService
{
    private readonly SearchClient _searchClient;
    private readonly EmbeddingClient _embeddingClient;
    private readonly ChatClient _chatClient;
    private readonly ILogger<QueryService> _logger;

    private const string SystemPrompt = """
        You are a helpful assistant that answers questions about bike documentation, 
        including manuals, spec sheets, and articles. Use ONLY the provided context to answer.
        If the answer is not in the context, say "I don't have enough information to answer that question."
        Always cite your sources by mentioning the document title and page number when available.
        Be precise and technical when answering about specifications.
        """;

    public QueryService(
        SearchClient searchClient,
        AzureOpenAIClient openAIClient,
        IConfiguration configuration,
        ILogger<QueryService> logger)
    {
        _searchClient = searchClient;
        var embeddingDeployment = configuration["AzureOpenAI:EmbeddingDeployment"] ?? "text-embedding-3-small";
        var chatDeployment = configuration["AzureOpenAI:ChatDeployment"] ?? "gpt-4o";
        _embeddingClient = openAIClient.GetEmbeddingClient(embeddingDeployment);
        _chatClient = openAIClient.GetChatClient(chatDeployment);
        _logger = logger;
    }

    /// <summary>
    /// Answers a question using hybrid search + GPT-4o RAG.
    /// </summary>
    public async Task<QueryResponse> QueryAsync(QueryRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Processing query: '{Question}'", request.Question);

        // Generate embedding for the question
        var embeddingResponse = await _embeddingClient.GenerateEmbeddingAsync(request.Question, cancellationToken: cancellationToken);
        var queryVector = embeddingResponse.Value.ToFloats();

        // Build hybrid search options (vector + keyword + semantic reranker)
        var searchOptions = new SearchOptions
        {
            Size = request.TopK,
            QueryType = SearchQueryType.Semantic,
            SemanticSearch = new SemanticSearchOptions
            {
                SemanticConfigurationName = "semantic-config",
                QueryCaption = new QueryCaption(QueryCaptionType.Extractive)
            },
            VectorSearch = new VectorSearchOptions
            {
                Queries =
                {
                    new VectorizedQuery(queryVector)
                    {
                        KNearestNeighborsCount = request.TopK,
                        Fields = { "contentVector" }
                    }
                }
            },
            Select = { "id", "content", "source", "sourceType", "pageNumber", "title" }
        };

        // Apply source type filter if specified
        if (!string.IsNullOrEmpty(request.SourceTypeFilter))
        {
            searchOptions.Filter = $"sourceType eq '{request.SourceTypeFilter}'";
        }

        // Execute hybrid search
        var searchResults = await _searchClient.SearchAsync<DocumentChunk>(
            request.Question, searchOptions, cancellationToken);

        var chunks = new List<DocumentChunk>();
        await foreach (var result in searchResults.Value.GetResultsAsync())
        {
            if (result.Document != null)
            {
                chunks.Add(result.Document);
            }
        }

        _logger.LogInformation("Retrieved {ChunkCount} chunks for query", chunks.Count);

        if (chunks.Count == 0)
        {
            return new QueryResponse
            {
                Answer = "I couldn't find any relevant information in the bike documentation.",
                Citations = []
            };
        }

        // Build context from retrieved chunks
        var contextBuilder = new StringBuilder();
        for (int i = 0; i < chunks.Count; i++)
        {
            contextBuilder.AppendLine($"[Source {i + 1}: {chunks[i].Title} (Page {chunks[i].PageNumber}, Type: {chunks[i].SourceType})]");
            contextBuilder.AppendLine(chunks[i].Content);
            contextBuilder.AppendLine();
        }

        // Generate grounded answer with GPT-4o
        var messages = new List<ChatMessage>
        {
            new SystemChatMessage(SystemPrompt),
            new UserChatMessage($"""
                Context:
                {contextBuilder}

                Question: {request.Question}

                Answer the question based only on the provided context. Cite the source numbers in your answer.
                """)
        };

        var chatResponse = await _chatClient.CompleteChatAsync(messages, cancellationToken: cancellationToken);
        var answer = chatResponse.Value.Content[0].Text;

        _logger.LogInformation("Generated answer for query: '{Question}'", request.Question);

        // Build citations
        var citations = chunks.Select(c => new SourceCitation
        {
            Source = c.Source,
            SourceType = c.SourceType,
            PageNumber = c.PageNumber,
            Title = c.Title,
            RelevantContent = c.Content.Length > 200 ? c.Content[..200] + "..." : c.Content
        }).ToList();

        return new QueryResponse
        {
            Answer = answer,
            Citations = citations
        };
    }
}
