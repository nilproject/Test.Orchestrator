using OpenTelemetry.Trace;
using SearchEngine.Controllers;
using SearchEngine.Services;

namespace SearchEngine
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddGrpcClient<MessageQueue.Queue.QueueClient>(options => options.Address = new("http://localhost:7001"));
            builder.Services.AddHostedService<IndexDocTaskProcessorBackgroundService>();
            builder.Services.AddSingleton<ISearchService, SearchService>();

            builder.Services.AddGrpc();

            builder.Services.AddOpenTelemetry()
                .WithTracing(tracing =>
                {
                    tracing.AddAspNetCoreInstrumentation()
                           .AddGrpcClientInstrumentation();
                           //.AddOtlpExporter();
                });

            var app = builder.Build();

            // Configure the HTTP request pipeline.
            app.MapGrpcService<SearchController>();
            app.MapGet("/", () => "Communication with gRPC endpoints must be made through a gRPC client. To learn how to create a client, visit: https://go.microsoft.com/fwlink/?linkid=2086909");

            app.Run();
        }
    }
}
