namespace PixelFlow.Api.Contracts;

public sealed record RegisterRequest(
    string Login,
    string Password,
    string? Name,
    string? Description);