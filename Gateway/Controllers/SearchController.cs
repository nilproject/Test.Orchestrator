using System.Runtime.CompilerServices;
using Gateway.Contracts;
using Grpc.Core;
using Microsoft.AspNetCore.Mvc;

namespace Gateway.Controllers;

[ApiController]
[Route("[controller]")]
public class SearchController(SearchEngine.SearchEngine.SearchEngineClient searchEngineClient) : ControllerBase
{
    [HttpGet(Name = "search")]
    public async IAsyncEnumerable<SearchResult> Search(string query, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var result in searchEngineClient.Search(new() { Query = query }, cancellationToken: cancellationToken).ResponseStream.ReadAllAsync(cancellationToken))
        {
            yield return new(result.DocumentSource, result.FoundPosition);
        }
    }
}
