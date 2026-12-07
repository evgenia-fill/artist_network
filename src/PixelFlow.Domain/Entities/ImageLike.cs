namespace PixelFlow.Domain.Entities;

public sealed class ImageLike
{
    private ImageLike() { }

    public ImageLike(Guid imageId, Guid userId)
    {
        ImageId = imageId;
        UserId = userId;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public Guid ImageId { get; private set; }
    public Guid UserId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
}
