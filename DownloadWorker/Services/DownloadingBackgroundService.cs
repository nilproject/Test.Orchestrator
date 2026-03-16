using System.Text;
using Contracts;
using Google.Protobuf;
using Grpc.Core;
using Messages;

namespace DownloadWorker.Services;

public class DownloadingBackgroundService(ILogger<DownloadingBackgroundService> logger, MessageQueue.Queue.QueueClient queueClient) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var stream = queueClient.Listen(new MessageQueue.ListenRequest { QueueName = QueueNames.DownloadTasks }, cancellationToken: stoppingToken);
                await foreach (var taskBinary in stream.ResponseStream.ReadAllAsync(stoppingToken))
                {
                    DownloadTask task;
                    try
                    {
                        task = DownloadTask.Parser.ParseFrom(taskBinary.Data);
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex, "Что-то не так при десериализации задачи");
                        continue;
                    }

                    try
                    {
                        if (Random.Shared.NextDouble() < 0.1)
                            throw new Exception("Какая-то ошибка, которая происходит в 10% случаев");

                        var random = new Random(task.Source.GetHashCode());

                        var documentContent = string.Concat(Enumerable.Range(0, 20_000).Select(_ => (char)(random.Next('z' - 'a' + 1) + 'a')));

                        await Task.Delay(1000, stoppingToken);

                        queueClient.Enqueue(new()
                        {
                            QueueName = QueueNames.DocumentDownloadComplete,
                            Data = new DocumentDownloadComplete
                            {
                                Source = task.Source,
                                TaskId = task.TaskId,
                                Content = ByteString.CopyFrom(Encoding.UTF8.GetBytes(documentContent))
                            }.ToByteString()
                        });

                        logger.LogInformation("Файл {file} скачан ({task_id})", task.Source, task.TaskId);
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex, "Что-то не так при скачивании {source} ({task_id})", task.Source, task.TaskId);
                        if (task.Attempt < 3)
                        {
                            logger.LogInformation("Файл {source} отправлен на повторную попытку скачивания ({task_id})", task.Source, task.TaskId);

                            task.Attempt++;
                            queueClient.Enqueue(new()
                            {
                                QueueName = QueueNames.DownloadTasks,
                                Data = task.ToByteString()
                            });
                        }
                        else
                        {
                            queueClient.Enqueue(new()
                            {
                                QueueName = QueueNames.DocumentDownloadComplete,
                                Data = new DocumentDownloadComplete
                                {
                                    Source = task.Source,
                                    TaskId = task.TaskId
                                }.ToByteString()
                            });

                            logger.LogInformation("Файл {source} достиг лимит попыток скачивания ({task_id})", task.Source, task.TaskId);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Что-то не так с подключением к очереди задач");

                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
