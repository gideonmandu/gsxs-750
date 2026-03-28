using Azure;
using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Indexes.Models;

namespace BikeDocsApi.Services;

/// <summary>
/// Manages the AI Search index schema for bike documentation chunks.
/// </summary>
public class IndexService
{
    private readonly SearchIndexClient _indexClient;
    private readonly string _indexName;
    private readonly ILogger<IndexService> _logger;

    public IndexService(SearchIndexClient indexClient, IConfiguration configuration, ILogger<IndexService> logger)
    {
        _indexClient = indexClient;
        _indexName = configuration["AzureAISearch:IndexName"] ?? "bike-docs-index";
        _logger = logger;
    }

    /// <summary>
    /// Creates or updates the search index with the required schema.
    /// </summary>
    public async Task CreateOrUpdateIndexAsync(CancellationToken cancellationToken = default)
    {
        var vectorSearchConfig = new VectorSearch();
        vectorSearchConfig.Profiles.Add(new VectorSearchProfile("vector-profile", "hnsw-config"));
        vectorSearchConfig.Algorithms.Add(new HnswAlgorithmConfiguration("hnsw-config")
        {
            Parameters = new HnswParameters
            {
                Metric = VectorSearchAlgorithmMetric.Cosine,
                M = 4,
                EfConstruction = 400,
                EfSearch = 500
            }
        });

        var semanticConfig = new SemanticConfiguration("semantic-config", new SemanticPrioritizedFields
        {
            ContentFields = { new SemanticField("content") },
            TitleField = new SemanticField("title")
        });

        var semanticSearch = new SemanticSearch();
        semanticSearch.Configurations.Add(semanticConfig);

        var index = new SearchIndex(_indexName)
        {
            VectorSearch = vectorSearchConfig,
            SemanticSearch = semanticSearch,
            Fields =
            {
                new SimpleField("id", SearchFieldDataType.String) { IsKey = true, IsFilterable = true },
                new SearchableField("content") { AnalyzerName = LexicalAnalyzerName.EnMicrosoft },
                new SearchField("contentVector", SearchFieldDataType.Collection(SearchFieldDataType.Single))
                {
                    IsSearchable = true,
                    VectorSearchDimensions = 1536,
                    VectorSearchProfileName = "vector-profile"
                },
                new SimpleField("source", SearchFieldDataType.String) { IsFilterable = true },
                new SimpleField("sourceType", SearchFieldDataType.String) { IsFilterable = true, IsFacetable = true },
                new SimpleField("pageNumber", SearchFieldDataType.Int32) { IsFilterable = true },
                new SearchableField("title") { IsFilterable = true }
            }
        };

        _logger.LogInformation("Creating or updating search index '{IndexName}'", _indexName);
        await _indexClient.CreateOrUpdateIndexAsync(index, cancellationToken: cancellationToken);
        _logger.LogInformation("Search index '{IndexName}' is ready", _indexName);
    }

    /// <summary>
    /// Gets the index name.
    /// </summary>
    public string IndexName => _indexName;
}
