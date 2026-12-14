using MassTransit;
using Microsoft.AspNetCore.SignalR;
using PixelFlow.Contracts;
using PixelFlow.Infrastructure.Observability;

namespace PixelFlow.SignalR.Realtime;

public sealed class JobFailedConsumer(
    IHubContext<ImageUpdatesHub> hub,
    ILogger<JobFailedConsumer> logger) : IConsumer<JobFailed>
{
    public async Task Consume(ConsumeContext<JobFailed> context)
    {
        var message = context.Message;
        await hub.Clients.Group(ImageUpdatesHub.GroupName(message.ImageId)).SendAsync(
            "JobUpdated",
            new { jobId = message.JobId, imageId = message.ImageId, status = "Failed", progress = 0,
                error = "Не удалось обработать изображение" },
            context.CancellationToken);

        PixelFlowMetrics.RecordNotification("failed");
        logger.LogWarning("Задача {JobId} завершилась ошибкой: {Error}", message.JobId, message.Error);
    }
}
