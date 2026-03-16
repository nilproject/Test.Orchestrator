namespace SearchEngine.Services;

public interface ISearchService
{
    void IndexDocument(string source, string documentContent);
    IAsyncEnumerable<(string Source, int Position)> Search(string query, CancellationToken cancellationToken);
}