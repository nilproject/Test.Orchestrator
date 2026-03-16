using Contracts;
using Google.Protobuf;
using Grpc.Core;
using Messages;
using Orchestrator.Persistance.DbModels;
using Orchestrator.Persistance.Repositories;

namespace TextSearchOrchestrator.Services;

public class IndexTaskCompletionBackgroundService(
    IDownloadTasksRepository downloadTasksRepository,
    IDownloadTasksGroupRepository downloadTasksGroupRepository,
    MessageQueue.Queue.QueueClient queueClient,
    ILogger<IndexDocTaskGeneratorBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var listenResponse = queueClient.Listen(new() { QueueName = QueueNames.DocumentIndexed }, cancellationToken: stoppingToken);

                await foreach (var binaryData in listenResponse.ResponseStream.ReadAllAsync(stoppingToken))
                {
                    var data = DocumentIndexed.Parser.ParseFrom(binaryData.Data);
                    await downloadTasksRepository.UpdateState(new(data.TaskId), TaskState.Done, default);
                    await foreach (var groupId in downloadTasksRepository.ListGroups(new(data.TaskId), default))
                    {
                        var state = await downloadTasksGroupRepository.UpdateState(groupId, default);
                        if (state == TaskState.Done)
                        {
                            await queueClient.EnqueueAsync(new()
                            {
                                QueueName = QueueNames.TaskGroupCompleted,
                                Data = new TaskGroupCompleted
                                {
                                    TaskGroupId = groupId.Id
                                }.ToByteString()
                            });

                            await queueClient.EnqueueAsync(new()
                            {
                                QueueName = string.Format(QueueNames.TaskGroupCompletedEphemeral, groupId.Id),
                                Data = new TaskGroupCompleted
                                {
                                    TaskGroupId = groupId.Id
                                }.ToByteString()
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Что-то не так при ожидании скачанных документов");
                await Task.Delay(1000);
            }
        }
    }
}
