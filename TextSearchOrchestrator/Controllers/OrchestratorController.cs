using Grpc.Core;
using TextSearchOrchestrator.Services;

namespace Orchestrator.Controllers;

public class OrchestratorController(ITextSearchOrchestrator textSearchOrchestrator) : Orchestrator.OrchestratorBase
{
    public override async Task<IndexSourcesResponse> IndexSources(IndexSourcesRequest request, ServerCallContext context)
    {
        await textSearchOrchestrator.IndexDocs(request.Sources, request.Reindex, context.CancellationToken);
        return new();
    }
}
