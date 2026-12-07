namespace PixelFlow.Api.Contracts;

public sealed record UpdateProfileRequest(
    string? Name,
    string? Description);
