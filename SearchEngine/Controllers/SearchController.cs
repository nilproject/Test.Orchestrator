using Grpc.Core;
using SearchEngine.Services;

namespace SearchEngine.Controllers;

public class SearchController(ISearchService searchService, ILogger<SearchController> logger) : SearchEngine.SearchEngineBase
{
    public override async Task Search(SearchRequest request, IServerStreamWriter<SearchResponse> responseStream, ServerCallContext context)
    {
        await foreach (var found in searchService.Search(request.Query, context.CancellationToken))
        {
            await responseStream.WriteAsync(new() { DocumentSource = found.Source, FoundPosition = found.Position });
        }
    }
}
