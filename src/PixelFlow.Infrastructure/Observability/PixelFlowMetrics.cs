using PixelFlow.Application.Models;
using PixelFlow.Domain.Entities;
using Prometheus;

namespace PixelFlow.Infrastructure.Observability;

public static class PixelFlowMetrics
{
    private static readonly Counter CreatedJobs = Metrics.CreateCounter(
        "pixelflow_jobs_created_total", "Number of background jobs accepted by the API");

    private static readonly Counter ProcessingResults = Metrics.CreateCounter(
        "pixelflow_job_processing_total", "Worker job processing results",
        new CounterConfiguration { LabelNames = ["result"] });

    private static readonly Histogram ProcessingDuration = Metrics.CreateHistogram(
        "pixelflow_job_processing_duration_seconds", "Worker job processing duration",
        new HistogramConfiguration
        {
            LabelNames = ["result"],
            Buckets = Histogram.ExponentialBuckets(0.01, 2, 14)
        });

    private static readonly Counter RecoveredJobs = Metrics.CreateCounter(
        "pixelflow_jobs_republished_total", "Jobs republished during recovery");

    private static readonly Counter RecoveryErrors = Metrics.CreateCounter(
        "pixelflow_job_recovery_errors_total", "Failed recovery cycles");

    private static readonly Counter SnapshotErrors = Metrics.CreateCounter(
        "pixelflow_job_status_snapshot_errors_total", "Failed job status metric refreshes");

    private static readonly Gauge JobStatuses = Metrics.CreateGauge(
        "pixelflow_jobs_by_status", "Current database job count by status",
        new GaugeConfiguration { LabelNames = ["status"] });

    private static readonly Gauge JobStatusSnapshotTime = Metrics.CreateGauge(
        "pixelflow_job_status_snapshot_timestamp_seconds", "Unix timestamp of the last successful job status refresh");

    private static readonly Counter Notifications = Metrics.CreateCounter(
        "pixelflow_job_notifications_total", "Job updates delivered to SignalR groups",
        new CounterConfiguration { LabelNames = ["event_type"] });

    public static void RecordJobCreated() => CreatedJobs.Inc();

    public static void RecordProcessing(JobProcessingResult result, TimeSpan elapsed)
    {
        var label = result switch
        {
            JobProcessingResult.Completed => "completed",
            JobProcessingResult.Failed => "failed",
            JobProcessingResult.RetryScheduled => "retry_scheduled",
            _ => "skipped"
        };

        ProcessingResults.WithLabels(label).Inc();
        ProcessingDuration.WithLabels(label).Observe(elapsed.TotalSeconds);
    }

    public static void RecordProcessingError(TimeSpan elapsed)
    {
        ProcessingResults.WithLabels("unhandled_error").Inc();
        ProcessingDuration.WithLabels("unhandled_error").Observe(elapsed.TotalSeconds);
    }

    public static void RecordRecovery(int republished) => RecoveredJobs.Inc(republished);

    public static void RecordRecoveryError() => RecoveryErrors.Inc();

    public static void RecordSnapshotError() => SnapshotErrors.Inc();

    public static void SetJobStatusCounts(IReadOnlyDictionary<JobStatus, int> counts)
    {
        foreach (var status in Enum.GetValues<JobStatus>())
        {
            counts.TryGetValue(status, out var count);
            JobStatuses.WithLabels(status.ToString().ToLowerInvariant()).Set(count);
        }

        JobStatusSnapshotTime.Set(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    }

    public static void RecordNotification(string eventType) => Notifications.WithLabels(eventType).Inc();
}
