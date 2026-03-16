using Microsoft.AspNetCore.Mvc;

namespace Gateway.Controllers;

[ApiController]
[Route("[controller]")]
public class IndexController(Orchestrator.Orchestrator.OrchestratorClient orchestratorClient) : ControllerBase
{
    [HttpPost(Name = "index_doc")]
    public async Task IndexDocuments(string[] sources, bool reindex, CancellationToken cancellationToken)
        => await orchestratorClient.IndexSourcesAsync(new()
        {
            Sources = { sources },
            Reindex = reindex,
        }, cancellationToken: cancellationToken);
}
