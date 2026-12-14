using PixelFlow.Application.Abstractions;
using PixelFlow.Infrastructure.Observability;

namespace PixelFlow.Worker;

public sealed class JobStatusMetricsService(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<JobStatusMetricsService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var seconds = Math.Max(5, configuration.GetValue("Observability:JobStatusIntervalSeconds", 15));
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(seconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var jobs = scope.ServiceProvider.GetRequiredService<IJobRepository>();
                var snapshot = await jobs.GetStatusCountsAsync(stoppingToken);
                var counts = snapshot.ToDictionary(entry => entry.Status, entry => entry.Count);

                PixelFlowMetrics.SetJobStatusCounts(counts);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                PixelFlowMetrics.RecordSnapshotError();
                logger.LogError(ex, "Не удалось собрать количество задач по статусам");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                    break;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
