using MassTransit;
using Microsoft.AspNetCore.SignalR;
using PixelFlow.Application.Abstractions;
using PixelFlow.Application.Models;
using PixelFlow.Contracts;
using PixelFlow.Infrastructure.Observability;

namespace PixelFlow.SignalR.Realtime;

public sealed class JobCompletedConsumer(
    IHubContext<ImageUpdatesHub> hub,
    IImageRepository images,
    ILogger<JobCompletedConsumer> logger) : IConsumer<JobCompleted>
{
    public async Task Consume(ConsumeContext<JobCompleted> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;
        await hub.Clients.Group(ImageUpdatesHub.GroupName(message.ImageId)).SendAsync(
            "JobUpdated",
            new { jobId = message.JobId, imageId = message.ImageId, status = "Completed", progress = 100, versionId = message.VersionId }, ct);

        var image = await images.GetByIdAsync(message.ImageId, ct);
        var version = image?.Versions.FirstOrDefault(x => x.Id == message.VersionId);
        if (image is not null && version is not null)
        {
            var dto = ImageVersionDto.From(version, image.CurrentVersionId);
            await hub.Clients.Group(ImageUpdatesHub.GroupName(image.Id)).SendAsync(
                "ImageChanged", new { imageId = image.Id, currentVersion = dto }, ct);
        }

        PixelFlowMetrics.RecordNotification("completed");
        logger.LogInformation("Уведомление о завершении задачи {JobId} отправлено", message.JobId);
    }
}
