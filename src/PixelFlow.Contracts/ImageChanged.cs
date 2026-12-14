namespace PixelFlow.Contracts;

public sealed record ImageChanged(
    Guid ImageId,
    Guid VersionId,
    int Number,
    string Operation,
    string? Parameters,
    int Width,
    int Height,
    long Size,
    DateTimeOffset CreatedAt,
    bool IsCurrent);
