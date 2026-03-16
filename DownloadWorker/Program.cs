using DownloadWorker.Services;
using OpenTelemetry.Trace;

namespace DownloadWorker;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddGrpc();

        builder.Logging.ClearProviders();
        builder.Logging.AddConsole();

        builder.Services.AddGrpcClient<MessageQueue.Queue.QueueClient>(options => options.Address = new("http://localhost:7001"));
        builder.Services.AddHostedService<DownloadingBackgroundService>();

        builder.Services.AddOpenTelemetry()
            .WithTracing(tracing =>
            {
                tracing.AddAspNetCoreInstrumentation()
                       .AddGrpcClientInstrumentation();
                       //.AddOtlpExporter();
            });

        var app = builder.Build();

        app.MapGet("/", () => "Communication with gRPC endpoints must be made through a gRPC client. To learn how to create a client, visit: https://go.microsoft.com/fwlink/?linkid=2086909");

        app.Run();
    }
}
