using MassTransit;
using Microsoft.AspNetCore.SignalR;
using PixelFlow.Contracts;

namespace PixelFlow.SignalR.Realtime;

public sealed class ImageChangedConsumer(IHubContext<ImageUpdatesHub> hub) : IConsumer<ImageChanged>
{
    public Task Consume(ConsumeContext<ImageChanged> context)
    {
        var message = context.Message;
        var version = new
        {
            id = message.VersionId,
            number = message.Number,
            operation = message.Operation,
            parameters = message.Parameters,
            width = message.Width,
            height = message.Height,
            size = message.Size,
            createdAt = message.CreatedAt,
            isCurrent = message.IsCurrent
        };

        return hub.Clients.Group(ImageUpdatesHub.GroupName(message.ImageId)).SendAsync(
            "ImageChanged", new { imageId = message.ImageId, currentVersion = version }, context.CancellationToken);
    }
}
