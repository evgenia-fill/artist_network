namespace PixelFlow.Api.Contracts;

public sealed record LoginRequest(
    string Login,
    string Password);