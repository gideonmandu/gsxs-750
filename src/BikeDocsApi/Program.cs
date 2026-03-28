using Azure;
using Azure.AI.FormRecognizer.DocumentAnalysis;
using Azure.AI.OpenAI;
using Azure.Identity;
using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;
using BikeDocsApi.Models;
using BikeDocsApi.Services;

var builder = WebApplication.CreateBuilder(args);

// ──────────────────────────────────────────────
// Azure Credential (Managed Identity in Azure, DefaultAzureCredential locally)
// ──────────────────────────────────────────────
var credential = new DefaultAzureCredential(new DefaultAzureCredentialOptions
{
    ManagedIdentityClientId = builder.Configuration["AZURE_CLIENT_ID"]
});

// ──────────────────────────────────────────────
// Azure AI Search
// ──────────────────────────────────────────────
var searchEndpoint = new Uri(builder.Configuration["AzureAISearch:Endpoint"]
    ?? throw new InvalidOperationException("AzureAISearch:Endpoint is required"));
var searchIndexName = builder.Configuration["AzureAISearch:IndexName"] ?? "bike-docs-index";

builder.Services.AddSingleton(new SearchIndexClient(searchEndpoint, credential));
builder.Services.AddSingleton(new SearchClient(searchEndpoint, searchIndexName, credential));

// ──────────────────────────────────────────────
// Azure OpenAI
// ──────────────────────────────────────────────
var openaiEndpoint = new Uri(builder.Configuration["AzureOpenAI:Endpoint"]
    ?? throw new InvalidOperationException("AzureOpenAI:Endpoint is required"));

builder.Services.AddSingleton(new AzureOpenAIClient(openaiEndpoint, credential));

// ──────────────────────────────────────────────
// Document Intelligence
// ──────────────────────────────────────────────
var docIntelligenceEndpoint = new Uri(builder.Configuration["AzureDocIntelligence:Endpoint"]
    ?? throw new InvalidOperationException("AzureDocIntelligence:Endpoint is required"));

builder.Services.AddSingleton(new DocumentAnalysisClient(docIntelligenceEndpoint, credential));

// ──────────────────────────────────────────────
// Application Services
// ──────────────────────────────────────────────
builder.Services.AddSingleton<IndexService>();
builder.Services.AddSingleton<IngestionService>();
builder.Services.AddSingleton<QueryService>();

// ──────────────────────────────────────────────
// Application Insights
// ──────────────────────────────────────────────
builder.Services.AddApplicationInsightsTelemetry();

var app = builder.Build();

app.UseHttpsRedirection();

// ──────────────────────────────────────────────
// Create/update the search index on startup
// ──────────────────────────────────────────────
using (var scope = app.Services.CreateScope())
{
    var indexService = scope.ServiceProvider.GetRequiredService<IndexService>();
    await indexService.CreateOrUpdateIndexAsync();
}

// ──────────────────────────────────────────────
// Health check endpoint
// ──────────────────────────────────────────────
app.MapGet("/api/health", () => Results.Ok(new { Status = "Healthy", Timestamp = DateTime.UtcNow }))
    .WithName("HealthCheck");

// ──────────────────────────────────────────────
// POST /api/ingest — Ingest a PDF document (upload or URL)
// ──────────────────────────────────────────────
app.MapPost("/api/ingest", async (HttpRequest httpRequest, IngestionService ingestionService, CancellationToken ct) =>
{
    if (httpRequest.HasFormContentType && httpRequest.Form.Files.Count > 0)
    {
        var file = httpRequest.Form.Files[0];
        var sourceType = httpRequest.Form["sourceType"].FirstOrDefault() ?? "manual";
        var title = httpRequest.Form["title"].FirstOrDefault();

        using var stream = file.OpenReadStream();
        var result = await ingestionService.IngestPdfAsync(stream, file.FileName, sourceType, title, ct);
        return Results.Ok(result);
    }

    return Results.BadRequest(new { Error = "Please upload a PDF file using multipart/form-data." });
})
.WithName("IngestUpload")
.DisableAntiforgery();

// ──────────────────────────────────────────────
// POST /api/ingest/url — Ingest a document from a URL
// ──────────────────────────────────────────────
app.MapPost("/api/ingest/url", async (IngestRequest request, IngestionService ingestionService, CancellationToken ct) =>
{
    if (string.IsNullOrEmpty(request.Url))
    {
        return Results.BadRequest(new { Error = "URL is required." });
    }

    if (!Uri.TryCreate(request.Url, UriKind.Absolute, out var uri))
    {
        return Results.BadRequest(new { Error = "Invalid URL format." });
    }

    var allowedSchemes = new[] { "https" };
    if (!allowedSchemes.Contains(uri.Scheme, StringComparer.OrdinalIgnoreCase))
    {
        return Results.BadRequest(new { Error = "Only HTTPS URLs are allowed." });
    }

    var result = await ingestionService.IngestPdfFromUrlAsync(uri, request.SourceType, request.Title, ct);
    return Results.Ok(result);
})
.WithName("IngestUrl");

// ──────────────────────────────────────────────
// POST /api/query — Query the bike documentation
// ──────────────────────────────────────────────
app.MapPost("/api/query", async (QueryRequest request, QueryService queryService, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Question))
    {
        return Results.BadRequest(new { Error = "Question is required." });
    }

    var result = await queryService.QueryAsync(request, ct);
    return Results.Ok(result);
})
.WithName("Query");

// ──────────────────────────────────────────────
// POST /api/index/create — Manually create/update the search index
// ──────────────────────────────────────────────
app.MapPost("/api/index/create", async (IndexService indexService, CancellationToken ct) =>
{
    await indexService.CreateOrUpdateIndexAsync(ct);
    return Results.Ok(new { Message = "Search index created/updated successfully." });
})
.WithName("CreateIndex");

await app.RunAsync();
