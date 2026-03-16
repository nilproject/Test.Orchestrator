using Contracts;
using Google.Protobuf;
using Grpc.Core;
using Messages;
using OpenTelemetry.Resources;
using Orchestrator.Persistance.DbModels;
using Orchestrator.Persistance.Repositories;

namespace TextSearchOrchestrator.Services;

public class IndexDocTaskGeneratorBackgroundService(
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
                var listenResponse = queueClient.Listen(new() { QueueName = QueueNames.DocumentDownloadComplete }, cancellationToken: stoppingToken);

                await foreach (var binaryData in listenResponse.ResponseStream.ReadAllAsync(stoppingToken))
                {
                    var data = DocumentDownloadComplete.Parser.ParseFrom(binaryData.Data);
                    await downloadTasksRepository.UpdateState(new(data.TaskId), data.HasContent ? TaskState.Downloaded : TaskState.Failed, default);
                    await foreach (var groupId in downloadTasksRepository.ListGroups(new(data.TaskId), default))
                        await downloadTasksGroupRepository.UpdateState(groupId, default);

                    if (data.HasContent)
                    {
                        await queueClient.EnqueueAsync(new()
                        {
                            QueueName = QueueNames.IndexTasks,
                            Data = new IndexTask
                            {
                                Source = data.Source,
                                Content = data.Content,
                                TaskId = data.TaskId
                            }.ToByteString()
                        });

                        logger.LogInformation("Запланирована индексация файла ({task_id})", data.TaskId);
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
