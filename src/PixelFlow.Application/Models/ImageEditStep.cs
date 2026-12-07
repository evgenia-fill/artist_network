namespace PixelFlow.Application.Models;

public abstract record ImageEditStep;

public sealed record AdjustEditStep(string Type, float Value) : ImageEditStep;
