using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace SearchEngine.Services;

public class SearchService : ISearchService
{
    private readonly List<string> _sources = [];
    private readonly ConcurrentDictionary<string, string> _documents = [];

    public void IndexDocument(string source, string documentContent)
    {
        var presentKey = false;
        _documents.AddOrUpdate(source, documentContent, (_, _) =>
        {
            presentKey = true;
            return documentContent;
        });

        if (!presentKey)
        {
            lock (_sources)
                _sources.Add(source);
        }
    }

    public async IAsyncEnumerable<(string Source, int Position)> Search(string query, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        for (var i = 0; i < _sources.Count; i++)
        {
            var document = _documents[_sources[i]];

            for (var pos = 0; ; pos++)
            {
                pos = document.IndexOf(query, pos, StringComparison.OrdinalIgnoreCase);
                if (pos >= 0)
                    yield return (_sources[i], pos);
                else
                    break;
            }
        }
    }
}
