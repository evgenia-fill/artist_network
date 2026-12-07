using Microsoft.EntityFrameworkCore;
using PixelFlow.Domain.Entities;
using PixelFlow.Infrastructure.Observability;
using PixelFlow.Infrastructure.Persistence;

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
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var counts = await db.Jobs.AsNoTracking()
                    .GroupBy(job => job.Status)
                    .Select(group => new { Status = group.Key, Count = group.Count() })
                    .ToDictionaryAsync(entry => entry.Status, entry => entry.Count, stoppingToken);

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
