using Google.Protobuf;
using Grpc.Core;
using MessageQueue.Services;

namespace MessageQueue.Controllers;

public class QueueController(IQueueService queueService, ILogger<QueueController> logger) : Queue.QueueBase
{
    public override async Task<EnqueueResponse> Enqueue(EnqueueRequest request, ServerCallContext context)
    {
        try
        {
            if (!await queueService.TryEnqueueMessage(request.QueueName, [.. request.Data]))
                return new() { ErrorMessage = "Очередь отсутствует" };
        }
        catch (Exception ex)
        {
            return new() { ErrorMessage = ex.Message };
        }

        return new();
    }

    public override async Task Listen(ListenRequest request, IServerStreamWriter<ListenData> responseStream, ServerCallContext context)
    {
        await foreach (var item in queueService.GetMessages(request.QueueName, context.CancellationToken))
        {
            await responseStream.WriteAsync(new() { Data = ByteString.CopyFrom(item) });
        }
    }

    public override async Task<CreateEphemeralQueueResponse> CreateEphemeralQueue(CreateEphemeralQueueRequest request, ServerCallContext context)
    {
        try
        {
            await queueService.CreateEphemeralQueue(request.QueueName, context.CancellationToken);
        }
        catch (Exception ex)
        {
            return new() { ErrorMessage = ex.Message };
        }

        return new();
    }
}
