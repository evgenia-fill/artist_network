using MassTransit;
using Prometheus;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;
using PixelFlow.Application.UseCases.Jobs;
using PixelFlow.Application.Models;
using PixelFlow.Infrastructure;
using PixelFlow.Worker;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, _, logging) => logging
    .MinimumLevel.Is(context.Configuration.GetValue("Observability:LogLevel", LogEventLevel.Information))
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("service", "pixelflow-worker")
    .WriteTo.Console(new RenderedCompactJsonFormatter()));

builder.Services.AddInfrastructure(builder.Configuration);
var processingOptions = builder.Configuration.GetSection("JobProcessing")
    .Get<JobProcessingOptions>() ?? new JobProcessingOptions();
processingOptions.Validate();
builder.Services.AddSingleton(processingOptions);
builder.Services.AddScoped<ProcessJobHandler>();
builder.Services.AddScoped<RecoverJobsHandler>();
builder.Services.AddHostedService<JobRecoveryService>();
builder.Services.AddHostedService<JobStatusMetricsService>();

builder.Services.AddMassTransit(x =>
{
    x.SetKebabCaseEndpointNameFormatter();
    x.AddConsumer<JobCreatedConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(builder.Configuration["RabbitMq:Host"], "/", h =>
        {
            h.Username(builder.Configuration["RabbitMq:Username"]!);
            h.Password(builder.Configuration["RabbitMq:Password"]!);
        });
        cfg.ConfigureEndpoints(context);
    });
});

var app = builder.Build();

app.UseHttpMetrics();
app.UseSerilogRequestLogging(options =>
{
    options.GetLevel = (context, _, exception) =>
        context.Request.Path.StartsWithSegments("/health") ||
        context.Request.Path.StartsWithSegments("/metrics")
            ? LogEventLevel.Verbose
            : exception is not null || context.Response.StatusCode >= 500
                ? LogEventLevel.Error
                : LogEventLevel.Information;
});
app.MapGet("/health", () => Results.Ok("Healthy"));
app.MapMetrics();

app.Run();