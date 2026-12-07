using System.Diagnostics;
using MassTransit;
using PixelFlow.Application.UseCases.Jobs;
using PixelFlow.Contracts;
using PixelFlow.Infrastructure.Observability;

namespace PixelFlow.Worker;

public sealed class JobCreatedConsumer(
    ProcessJobHandler handler,
    ILogger<JobCreatedConsumer> logger) : IConsumer<JobCreated>
{
    public async Task Consume(ConsumeContext<JobCreated> context)
    {
        var jobId = context.Message.JobId;
        using (logger.BeginScope(new Dictionary<string, object>
        {
            ["jobId"] = jobId,
            ["correlationId"] = context.CorrelationId?.ToString() ?? jobId.ToString(),
            ["messageId"] = context.MessageId?.ToString() ?? string.Empty
        }))
        {
            logger.LogInformation("Начата обработка задачи {JobId}", jobId);
            var started = Stopwatch.GetTimestamp();

            try
            {
                var leaseOwner = $"{Environment.ProcessId}-{Guid.NewGuid():N}";
                var result = await handler.HandleAsync(jobId, leaseOwner, context.CancellationToken);
                var elapsed = Stopwatch.GetElapsedTime(started);
                PixelFlowMetrics.RecordProcessing(result, elapsed);
                logger.LogInformation("Обработка задачи {JobId}: {Result}, {ElapsedMs} мс",
                    jobId, result, elapsed.TotalMilliseconds);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                PixelFlowMetrics.RecordProcessingError(Stopwatch.GetElapsedTime(started));
                logger.LogError(ex, "Неожиданная ошибка при обработке задачи {JobId}", jobId);
                throw;
            }
        }
    }
}
