using Contracts;
using Google.Protobuf;
using Messages;
using Orchestrator.Controllers;
using Orchestrator.Persistance.DbModels;
using Orchestrator.Persistance.Repositories;

namespace TextSearchOrchestrator.Services;

public class TextSearchOrchestrator(
    IDownloadTasksRepository downloadTasksRepository,
    IDownloadTasksGroupRepository downloadTasksGroupRepository,
    MessageQueue.Queue.QueueClient queueClient,
    ILogger<OrchestratorController> logger) : ITextSearchOrchestrator
{
    public async Task IndexDocs(IReadOnlyList<string> sources, bool reindex, CancellationToken cancellationToken)
    {
        logger.LogInformation("Получена команда на индексацию {@sources}", sources);

        var tasksIds = new List<TaskId>();
        foreach (var source in sources)
        {
            var data = await downloadTasksRepository.Add(source, reindex, cancellationToken);

            if (data.State != TaskState.Done)
                tasksIds.Add(data.Id);

            if (data.State == TaskState.Created)
            {
                await queueClient.EnqueueAsync(new()
                {
                    QueueName = QueueNames.DownloadTasks,
                    Data = new DownloadTask()
                    {
                        TaskId = data.Id.Id,
                        Source = source
                    }.ToByteString()
                });
                await downloadTasksRepository.UpdateState(data.Id, TaskState.DownloadStarted, cancellationToken);

                logger.LogInformation("Запланирована обработка файла {source} ({task_id})", source, data.Id);
            }
        }

        if (tasksIds.Count != 0)
        {
            var groupId = await downloadTasksGroupRepository.AddTaskGroup(cancellationToken);
            foreach (var taskId in tasksIds)
                await downloadTasksRepository.AddTaskToTaskGroupLink(groupId, taskId, cancellationToken);

            var queueName = string.Format(QueueNames.TaskGroupCompletedEphemeral, groupId.Id);
            await queueClient.CreateEphemeralQueueAsync(
                new() { QueueName = queueName },
                cancellationToken: cancellationToken);

            if ((await downloadTasksGroupRepository.GetState(groupId, cancellationToken)) == TaskState.Done)
                return;

            var listenResponse = queueClient.Listen(new() { QueueName = queueName }, cancellationToken: cancellationToken);
            await listenResponse.ResponseStream.MoveNext(cancellationToken);
        }
    }
}
