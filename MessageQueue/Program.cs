using Contracts;
using MessageQueue.Controllers;
using MessageQueue.Models;
using MessageQueue.Services;
using OpenTelemetry.Trace;

namespace MessageQueue;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddGrpc();

        builder.Services.AddSingleton<IQueueService, QueueService>();

        // Очереди
        builder.Services.AddSingleton(new QueueDefinition { Name = QueueNames.DownloadTasks, QueueType = QueueType.LongLivingCompetingConsumers });
        builder.Services.AddSingleton(new QueueDefinition { Name = QueueNames.DocumentDownloadComplete, QueueType = QueueType.LongLivingCompetingConsumers });
        builder.Services.AddSingleton(new QueueDefinition { Name = QueueNames.DocumentFound, QueueType = QueueType.LongLivingCompetingConsumers });
        builder.Services.AddSingleton(new QueueDefinition { Name = QueueNames.IndexTasks, QueueType = QueueType.LongLivingCompetingConsumers });
        builder.Services.AddSingleton(new QueueDefinition { Name = QueueNames.DocumentIndexed, QueueType = QueueType.LongLivingCompetingConsumers });
        builder.Services.AddSingleton(new QueueDefinition { Name = QueueNames.TaskGroupCompleted, QueueType = QueueType.LongLivingCompetingConsumers });

        builder.Services.AddOpenTelemetry()
            .WithTracing(tracing =>
            {
                tracing.AddAspNetCoreInstrumentation()
                       .AddGrpcClientInstrumentation();
                       //.AddOtlpExporter();
            });

        var app = builder.Build();

        app.MapGrpcService<QueueController>();
        app.MapGet("/", () => "Communication with gRPC endpoints must be made through a gRPC client. To learn how to create a client, visit: https://go.microsoft.com/fwlink/?linkid=2086909");

        app.Run();
    }
}
