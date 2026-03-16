namespace MessageQueue.Services;

public interface IQueueService
{
    ValueTask CreateEphemeralQueue(string queueName, CancellationToken cancellationToken);
    ValueTask<bool> TryEnqueueMessage(string queueName, byte[] bytes);
    IAsyncEnumerable<byte[]> GetMessages(string queueName, CancellationToken cancellationToken);
}