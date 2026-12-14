using MassTransit;
using PixelFlow.Application.Abstractions;
using PixelFlow.Application.Models;
using PixelFlow.Contracts;

namespace PixelFlow.Infrastructure.Messaging;

public sealed class MassTransitImageChangeNotifier(IPublishEndpoint publisher) : IImageChangeNotifier
{
    public Task NotifyAsync(Guid imageId, ImageVersionDto currentVersion, CancellationToken ct = default) =>
        publisher.Publish(new ImageChanged(
            imageId,
            currentVersion.Id,
            currentVersion.Number,
            currentVersion.Operation,
            currentVersion.Parameters,
            currentVersion.Width,
            currentVersion.Height,
            currentVersion.Size,
            currentVersion.CreatedAt,
            currentVersion.IsCurrent), ct);
}
