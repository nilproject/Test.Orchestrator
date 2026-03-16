using System.Data.Common;
using System.Reflection;
using Contracts;
using Google.Protobuf;
using Messages;
using OpenTelemetry.Trace;
using Orchestrator.Controllers;
using Orchestrator.Persistance.DbModels;
using Orchestrator.Persistance.Migrations;
using Orchestrator.Persistance.Repositories;
using TextSearchOrchestrator.Services;

namespace Orchestrator
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddSingleton(Microsoft.Data.Sqlite.SqliteFactory.Instance.CreateDataSource("Data Source=MemoryDb;Mode=Memory;Cache=Shared"));

            foreach (var migrationType in Assembly.GetExecutingAssembly().GetTypes().Where(static x => !x.IsInterface && x.IsAssignableTo(typeof(IMigration))))
                builder.Services.AddTransient(x => (ActivatorUtilities.CreateInstance(x, migrationType) as IMigration)!);

            builder.Services.AddSingleton<IDownloadTasksRepository, DownloadTasksRepository>();
            builder.Services.AddSingleton<IDownloadTasksGroupRepository, DownloadTasksGroupRepository>();
            builder.Services.AddScoped<ITextSearchOrchestrator, TextSearchOrchestrator.Services.TextSearchOrchestrator>();

            builder.Services.AddHostedService<IndexDocTaskGeneratorBackgroundService>();
            builder.Services.AddHostedService<IndexTaskCompletionBackgroundService>();

            builder.Services.AddGrpcClient<MessageQueue.Queue.QueueClient>(options => options.Address = new("http://localhost:7001"));

            builder.Services.AddGrpc();

            builder.Services.AddOpenTelemetry()
                .WithTracing(tracing =>
                {
                    tracing.AddAspNetCoreInstrumentation()
                           .AddGrpcClientInstrumentation();
                    //.AddOtlpExporter();
                });

            var app = builder.Build();

            // нужно для того, чтобы база не удалилась
            using var fakeConnection = app.Services.GetRequiredService<DbDataSource>().OpenConnection();

            using (var scope = app.Services.CreateScope())
            {
                var migrations = app.Services.GetRequiredService<IEnumerable<IMigration>>().ToArray();
                Array.Sort(migrations, migrations.Select(static x => x.GetType().Name).ToArray());
                foreach (var migration in migrations)
                    await migration.Up(CancellationToken.None);

                if (false)
                {
                    var tasksRepo = scope.ServiceProvider.GetRequiredService<IDownloadTasksRepository>();
                    var tasksGroupRepo = scope.ServiceProvider.GetRequiredService<IDownloadTasksGroupRepository>();

                    var (taskId, state) = await tasksRepo.Add("test", false, default);
                    await tasksRepo.UpdateState(taskId, TaskState.Done, default);

                    var taskGroupId = await tasksGroupRepo.AddTaskGroup(default);

                    await tasksRepo.AddTaskToTaskGroupLink(taskGroupId, taskId, default);

                    (taskId, state) = await tasksRepo.Add("test2", false, default);
                    await tasksRepo.AddTaskToTaskGroupLink(taskGroupId, taskId, default);

                    var childrenTasks = await tasksGroupRepo.ListChildren(taskGroupId, default).ToArrayAsync(default);

                    var newState = await tasksGroupRepo.UpdateState(taskGroupId, default);

                    await tasksRepo.UpdateState(taskId, TaskState.Done, default);

                    newState = await tasksGroupRepo.UpdateState(taskGroupId, default);
                }

                if (false)
                {
                    var queueClient = app.Services.GetRequiredService<MessageQueue.Queue.QueueClient>();

                    var listenStream = queueClient.Listen(new() { QueueName = QueueNames.DocumentDownloadComplete }).ResponseStream;
                    _ = listenStream.MoveNext(default).ContinueWith(x =>
                    {
                        var data = DocumentDownloadComplete.Parser.ParseFrom(listenStream.Current.Data);
                        Console.WriteLine(data.TaskId + " downloaded");
                    });

                    queueClient.Enqueue(new()
                    {
                        QueueName = QueueNames.DownloadTasks,
                        Data = new DownloadTask()
                        {
                            TaskId = 1,
                            Source = "test"
                        }.ToByteString()
                    });
                }
            }

            // Configure the HTTP request pipeline.
            app.MapGrpcService<OrchestratorController>();
            app.MapGet("/", () => "Communication with gRPC endpoints must be made through a gRPC client. To learn how to create a client, visit: https://go.microsoft.com/fwlink/?linkid=2086909");

            app.Run();
        }
    }
}
