using System.Text;
using Contracts;
using Google.Protobuf;
using Grpc.Core;
using Messages;

namespace SearchEngine.Services;

public class IndexDocTaskProcessorBackgroundService(
    ISearchService searchService,
    MessageQueue.Queue.QueueClient queueClient,
    ILogger<IndexDocTaskProcessorBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var listenResponse = queueClient.Listen(new() { QueueName = QueueNames.IndexTasks }, cancellationToken: stoppingToken);

                await foreach (var binaryData in listenResponse.ResponseStream.ReadAllAsync(stoppingToken))
                {
                    IndexTask data;
                    try
                    {
                        data = IndexTask.Parser.ParseFrom(binaryData.Data);
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex, "Ошибка десериализации задачи на индексацию");
                        continue;
                    }

                    logger.LogInformation("Начинаем индексировать документ {source} ({task_id})", data.Source, data.TaskId);

                    try
                    {
                        searchService.IndexDocument(data.Source, Encoding.UTF8.GetString(data.Content.Span));

                        logger.LogInformation("Документ {source} проиндексирован ({task_id})", data.Source, data.TaskId);

                        await queueClient.EnqueueAsync(new()
                        {
                            QueueName = QueueNames.DocumentIndexed,
                            Data = new DocumentIndexed
                            {
                                TaskId = data.TaskId
                            }.ToByteString()
                        });

                        await queueClient.EnqueueAsync(new()
                        {
                            QueueName = string.Format(QueueNames.DocumentIndexedEphemeral, data.TaskId),
                            Data = new DocumentIndexed
                            {
                                TaskId = data.TaskId
                            }.ToByteString()
                        });
                    }
                    catch(Exception ex)
                    {
                        logger.LogError(ex, "Ошибка индексации документа {source} ({task_id})", data.Source, data.TaskId);
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Что-то не так при индексации документов");
                await Task.Delay(1000);
            }
        }
    }
}
