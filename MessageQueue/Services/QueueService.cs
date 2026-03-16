using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using MessageQueue.Models;

namespace MessageQueue.Services;

public class QueueService : IQueueService, IDisposable
{
    private record QueueData(QueueDefinition Definition)
    {
        public LinkedListNode<QueueData>? LruNode { get; set; }

        public LinkedList<byte[]> Data { get; } = [];

        public ConcurrentQueue<Task> Awaiters { get; } = [];

        public bool IsDead => LruNode is not null && LruNode.List is null;

        public long LastAccess { get; set; }
    }

    private static readonly TimeSpan _lruTimeout = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, QueueData> _queues = [];
    private readonly LinkedList<QueueData> _ephemeralLru = [];
    private Task? _lruCleanupTask = null;
    private bool _disposed;
    private readonly ILogger<QueueService> _logger;

    public QueueService(IEnumerable<QueueDefinition> queueDefinitions, ILogger<QueueService> logger)
    {
        foreach (var definition in queueDefinitions)
        {
            var queueData = new QueueData(definition)
            {
                LastAccess = Environment.TickCount64
            };

            if (_queues.TryAdd(definition.Name, queueData)
                && definition.QueueType is QueueType.EphemeralBroadcast)
            {
                queueData.LruNode = _ephemeralLru.AddFirst(queueData);
            }
        }

        if (_ephemeralLru.Count > 0)
            _lruCleanupTask = Task.Delay(_lruTimeout).ContinueWith(cleanupLru);
        _logger = logger;
    }

    private void cleanupLru(Task task)
    {
        var threshold = Environment.TickCount64 - _lruTimeout.Ticks;
        while (_ephemeralLru.Last?.Value.LastAccess < threshold)
        {
            var queueData = _ephemeralLru.Last.Value;
            _ephemeralLru.Remove(_ephemeralLru.Last);
        }

        lock (_ephemeralLru)
        {
            if (_ephemeralLru.Count > 0)
                _lruCleanupTask = Task.Delay(_lruTimeout).ContinueWith(cleanupLru);
            else
                _lruCleanupTask = null;
        }
    }

    public async IAsyncEnumerable<byte[]> GetMessages(string queueName, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var queueData = _queues[queueName];

        LinkedListNode<byte[]>? dataItem = null;

        while (!cancellationToken.IsCancellationRequested)
        {
            if (dataItem is null)
            {
                if (queueData.Data.Count != 0)
                {
                    lock (queueData.Data)
                    {
                        if (queueData.Data.Count != 0)
                        {
                            dataItem = queueData.Data.First!;
                            if (queueData.Definition.QueueType == QueueType.LongLivingCompetingConsumers)
                                queueData.Data.Remove(dataItem);
                        }
                    }
                }
            }

            if (dataItem is not null)
            {
                yield return dataItem.Value;

                if (queueData.Definition.QueueType == QueueType.LongLivingCompetingConsumers)
                    dataItem = null;
                else if (dataItem.Next is not null)
                {
                    dataItem = dataItem.Next!;
                    continue;
                }
            }

            // здесь либо dataItem == null, либо dataItem.Next == null

            var task = new Task(static () => { }, cancellationToken);
            queueData.Awaiters.Enqueue(task);

            if (dataItem?.Next is not null)
            {
                dataItem = dataItem.Next!;
                continue;
            }

            try
            {
                await task;

                if (queueData.IsDead || _disposed)
                    yield break;
            }
            catch (OperationCanceledException)
            {
                yield break;
            }
        }
    }

    public ValueTask<bool> TryEnqueueMessage(string queueName, byte[] bytes)
    {
        if (!_queues.TryGetValue(queueName, out var queueData))
            return ValueTask.FromResult(false);

        lock (queueData.Data)
            queueData.Data.AddLast(bytes);

        while (queueData.Data.Count > 0 && queueData.Awaiters.TryDequeue(out var awaiter))
            awaiter.RunSynchronously();

        return ValueTask.FromResult(true);
    }

    public ValueTask CreateEphemeralQueue(string queueName, CancellationToken cancellationToken)
    {
        lock (_ephemeralLru)
        {
            var queueData = new QueueData(new()
            {
                Name = queueName,
                QueueType = QueueType.EphemeralBroadcast
            })
            {
                LastAccess = Environment.TickCount64
            };

            if (!_queues.TryAdd(queueName, queueData))
                throw new InvalidOperationException("Queue already exists");

            _ephemeralLru.AddFirst(queueData);

            _lruCleanupTask ??= Task.Delay(_lruTimeout).ContinueWith(cleanupLru);
        }

        _logger.LogInformation("Ephemeral queue \"{queueName}\" created", queueName);

        return ValueTask.CompletedTask;
    }

    public void Dispose()
    {
        if (Interlocked.CompareExchange(ref _disposed, true, false))
            return;

        _ephemeralLru.Clear();

        foreach (var queue in _queues.Values)
        {
            foreach (var awaiter in queue.Awaiters)
                awaiter.Dispose();
        }

        _queues.Clear();

        GC.SuppressFinalize(this);
    }

    // приём, гарантирующий вызов Dispose даже если его где-то забудут вызвать
    ~QueueService() => Dispose();
}
