namespace PixelFlow.Api.Contracts;

public sealed record ImageTemplateStepRequest(string? Type, int? Degrees, string? Axis, float? Value);
