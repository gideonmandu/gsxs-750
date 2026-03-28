# Plan: Bike Docs RAG on Azure AI Search + OpenAI

Build a document Q&A service for bike manuals/specs/articles using Azure AI Search (hybrid retrieval) + Azure OpenAI (GPT-4o generation) + Azure Document Intelligence (PDF extraction), provisioned via Bicep with AVM modules, and scaffolded with a C#/.NET Minimal API.

## Architecture

```
User → ASP.NET Minimal API (App Service)
         ↓ query
    Azure AI Search (hybrid: vector + BM25 + semantic reranker)
         ↓ top chunks
    Azure OpenAI (GPT-4o) — grounded answer
         
Ingestion pipeline (offline):
    PDFs → Document Intelligence (layout model) → chunked text
    Web articles → fetched & chunked
    Chunks → Azure OpenAI embeddings (text-embedding-3-small) → AI Search index
```

## Azure Resources (all via AVM Bicep modules)

| Resource | AVM Module | Purpose |
|---|---|---|
| Resource Group | `avm/res/resources/resource-group` | Container for all resources |
| User-Assigned Managed Identity | `avm/res/managed-identity/user-assigned-identity` | RBAC auth between services |
| Azure AI Search | `avm/res/search/search-service` | Vector + keyword hybrid index |
| Azure OpenAI (Cognitive Services) | `avm/res/cognitive-services/account` | GPT-4o + text-embedding-3-small |
| Document Intelligence (Cognitive Services) | `avm/res/cognitive-services/account` | PDF layout extraction |
| Storage Account | `avm/res/storage/storage-account` | Blob container for source PDFs |
| App Service Plan | `avm/res/web/serverfarm` | Hosting plan for the API |
| App Service | `avm/res/web/site` | ASP.NET Minimal API |
| Log Analytics Workspace | `avm/res/operational-insights/workspace` | Centralized logging |
| Application Insights | `avm/res/insights/component` | App telemetry |

## Steps

### Phase 1 — Infrastructure (Bicep)

1. **Create project structure**
   ```
   bike-docs-rag/
   ├── infra/
   │   ├── main.bicep              # Orchestrator — deploys all modules
   │   ├── main.bicepparam         # Parameter file (dev)
   │   └── modules/
   │       ├── identity.bicep       # User-assigned managed identity
   │       ├── storage.bicep        # Storage account + blob container
   │       ├── search.bicep         # AI Search service
   │       ├── openai.bicep         # Azure OpenAI account + model deployments
   │       ├── docIntelligence.bicep # Document Intelligence account
   │       ├── monitoring.bicep     # Log Analytics + App Insights
   │       └── app.bicep            # App Service Plan + Web App
   └── src/
       └── BikeDocsApi/            # C# Minimal API project
   ```

2. **Create `main.bicep`** — orchestrator that references all module files. Parameters: `location`, `environmentName`, `principalId` (for local dev RBAC). Uses `uniqueString(resourceGroup().id)` for naming. (*no dependency on other steps*)

3. **Create `modules/identity.bicep`** — deploys user-assigned managed identity via AVM. (*no dependency on other steps*)

4. **Create `modules/storage.bicep`** — deploys storage account with blob container `source-documents` via AVM. Assigns "Storage Blob Data Contributor" role to the managed identity. (*depends on step 3 for identity principal ID*)

5. **Create `modules/search.bicep`** — deploys AI Search (Basic SKU for dev). Assigns "Search Index Data Contributor" and "Search Service Contributor" roles to the managed identity. (*depends on step 3*)

6. **Create `modules/openai.bicep`** — deploys Azure OpenAI account via Cognitive Services AVM module with two model deployments: `gpt-4o` (chat) and `text-embedding-3-small` (embeddings). Assigns "Cognitive Services OpenAI User" role to managed identity. (*depends on step 3*)

7. **Create `modules/docIntelligence.bicep`** — deploys Document Intelligence account (kind: `FormRecognizer`) via Cognitive Services AVM module. Assigns "Cognitive Services User" role to managed identity. (*depends on step 3*)

8. **Create `modules/monitoring.bicep`** — deploys Log Analytics workspace + Application Insights via AVM. (*no dependency on other steps*)

9. **Create `modules/app.bicep`** — deploys App Service Plan (B1 for dev) + Web App. Configures app settings with endpoints for AI Search, OpenAI, Doc Intelligence, and Storage. Associates managed identity and Application Insights. (*depends on steps 3, 5, 6, 7, 8*)

10. **Create `main.bicepparam`** — parameter values for dev/prototype environment.

### Phase 2 — Application Scaffold (C# .NET)

11. **Create `src/BikeDocsApi/` project** — ASP.NET Minimal API (.NET 8) with the following packages: `Azure.Search.Documents`, `Azure.AI.OpenAI`, `Azure.AI.FormRecognizer`, `Azure.Storage.Blobs`, `Azure.Identity`. (*parallel with Phase 1*)

12. **Create ingestion endpoint** — `POST /api/ingest` that:
    - Accepts a PDF upload or URL
    - Uses Document Intelligence layout model to extract text + tables
    - Chunks the extracted content by section
    - Generates embeddings via Azure OpenAI `text-embedding-3-small`
    - Upserts chunks into the AI Search index (with vector field, text field, source metadata)
    (*depends on step 11*)

13. **Create query endpoint** — `POST /api/query` that:
    - Accepts a natural language question
    - Runs hybrid search (vector + keyword) with semantic reranker on AI Search
    - Passes top 5 chunks as context to GPT-4o with a system prompt
    - Returns the grounded answer with source citations
    (*depends on step 11*)

14. **Create index management** — startup code or `POST /api/index/create` to create/update the AI Search index schema with fields: `id`, `content`, `contentVector`, `source`, `sourceType`, `pageNumber`, `title`. (*depends on step 11*)

15. **Create `Program.cs`** — wires up DI, `DefaultAzureCredential`, configuration from app settings, and maps the endpoints. (*depends on steps 12, 13, 14*)

### Phase 3 — Validation & Deployment

16. **Validate Bicep** — run `az bicep build --file infra/main.bicep` and `az bicep lint --file infra/main.bicep`. (*depends on Phase 1 complete*)

17. **Deploy infrastructure** — `az deployment group create --resource-group <rg> --template-file infra/main.bicep --parameters infra/main.bicepparam`. (*depends on step 16*)

18. **Upload test documents** — upload bike manual PDF, spec sheet PDF, and article text to the blob container. (*depends on step 17*)

19. **Run ingestion** — call `POST /api/ingest` for each document to populate the search index. (*depends on steps 17, 18, Phase 2*)

20. **Test queries** — verify answers from `POST /api/query` with questions like "What is the recommended tire pressure?", "What are the frame dimensions?", "How do I adjust the rear derailleur?". (*depends on step 19*)

## Relevant Files (to create)

- `infra/main.bicep` — orchestrator, references all modules, outputs key resource names/endpoints
- `infra/main.bicepparam` — dev parameter file
- `infra/modules/identity.bicep` — user-assigned managed identity, AVM `managed-identity/user-assigned-identity`
- `infra/modules/storage.bicep` — storage account + container, AVM `storage/storage-account`
- `infra/modules/search.bicep` — AI Search Basic SKU, AVM `search/search-service`
- `infra/modules/openai.bicep` — Azure OpenAI with GPT-4o + embedding deployments, AVM `cognitive-services/account`
- `infra/modules/docIntelligence.bicep` — Document Intelligence, AVM `cognitive-services/account` (kind: FormRecognizer)
- `infra/modules/monitoring.bicep` — Log Analytics + App Insights, AVM `operational-insights/workspace` + `insights/component`
- `infra/modules/app.bicep` — App Service Plan + Web App, AVM `web/serverfarm` + `web/site`
- `src/BikeDocsApi/Program.cs` — DI, endpoints, DefaultAzureCredential
- `src/BikeDocsApi/Services/IngestionService.cs` — PDF extraction, chunking, embedding, indexing
- `src/BikeDocsApi/Services/QueryService.cs` — hybrid search + GPT-4o RAG
- `src/BikeDocsApi/Services/IndexService.cs` — AI Search index schema creation
- `src/BikeDocsApi/Models/` — DTOs for query/response, chunk model

## Verification

1. `az bicep build --file infra/main.bicep` succeeds with no errors
2. `az bicep lint --file infra/main.bicep` reports no warnings
3. `az deployment group create --what-if` shows expected resources
4. After deploy, all RBAC role assignments are correct — managed identity can access all services
5. `dotnet build src/BikeDocsApi/` compiles without errors
6. Upload a test PDF → `POST /api/ingest` returns 200 with chunk count
7. `POST /api/query` with "What is the recommended tire pressure?" returns a grounded answer citing the manual
8. Application Insights shows telemetry for both ingest and query operations

## Decisions

- **AVM over raw resources**: All infrastructure uses Azure Verified Modules for consistency and best practices
- **Managed Identity only**: No API keys stored anywhere — all service-to-service auth via RBAC
- **Basic SKU for AI Search**: Sufficient for prototype with a few documents; upgrade to Standard for production
- **B1 App Service Plan**: Low-cost dev tier; upgrade for production
- **Document Intelligence layout model**: Chosen specifically because bike spec sheets are table-heavy — layout model extracts tables as structured data
- **Hybrid search + semantic reranker**: Best retrieval quality for mixed document types (manuals, specs, articles)
- **Single Cognitive Services account for OpenAI vs. separate for Doc Intelligence**: Separated because they are different `kind` values (`OpenAI` vs `FormRecognizer`)

## Further Considerations

1. **Chunking strategy**: For bike specs, consider chunking by component/section rather than fixed-size. The ingestion service should detect table structures from Document Intelligence output and keep tables as atomic chunks. *Recommendation: Start with paragraph-level chunking, iterate based on query quality.*

2. **Index schema design**: Consider adding a `sourceType` field (manual/spec-sheet/article) to enable filtered queries like "answer only from the spec sheet". *Recommendation: Include it from the start — it's cheap and enables powerful filtering.*

3. **Web article ingestion**: Articles need a separate ingestion path (fetch HTML → extract text → chunk). Consider whether to build this into the API or handle it as a preprocessing step. *Recommendation: Add a simple `POST /api/ingest/url` endpoint that fetches and processes HTML content.*
