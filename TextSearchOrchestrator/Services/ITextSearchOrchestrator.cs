namespace TextSearchOrchestrator.Services
{
    public interface ITextSearchOrchestrator
    {
        Task IndexDocs(IReadOnlyList<string> sources, bool reindex, CancellationToken cancellationToken);
    }
}