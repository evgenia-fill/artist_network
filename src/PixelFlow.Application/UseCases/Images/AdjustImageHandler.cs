using System.Text.Json;
using PixelFlow.Application.Abstractions;
using PixelFlow.Application.Exceptions;
using PixelFlow.Application.Models;

namespace PixelFlow.Application.UseCases.Images;

public sealed record AdjustImageCommand(Guid UserId, Guid ImageId, string Type, float Value);

public sealed class AdjustImageHandler(
    IImageRepository images, IFileStorage storage, IImageProcessor processor,
    IImageChangeNotifier notifier)
{
    public async Task<ImageVersionDto> HandleAsync(AdjustImageCommand cmd, CancellationToken ct = default)
    {
        Validate(cmd.Type, cmd.Value);
        var image = await images.GetByIdAsync(cmd.ImageId, ct);
        if (image is null || image.OwnerId != cmd.UserId)
            throw new NotFoundException("Изображение не найдено");
        var current = image.Versions.Single(v => v.Id == image.CurrentVersionId);
        await using var input = await storage.OpenReadAsync(current.FilePath, ct);
        var result = cmd.Type switch
        {
            "brightness" => await processor.AdjustBrightnessAsync(input, cmd.Value, ct),
            "contrast" => await processor.AdjustContrastAsync(input, cmd.Value, ct),
            "blur" => await processor.ApplyBlurAsync(input, cmd.Value, ct),
            _ => throw new ValidationException("Допустимые настройки: brightness, contrast, blur")
        };
        var path = await storage.SaveAsync(result.Content, result.Extension, ct);
        var version = image.AddVersion(cmd.Type, JsonSerializer.Serialize(new { value = cmd.Value }),
            path, result.ContentType, result.Content.LongLength, result.Width, result.Height);
        await images.SaveChangesAsync(ct);
        var dto = ImageVersionDto.From(version, image.CurrentVersionId);
        await notifier.NotifyAsync(image.Id, dto, ct);
        return dto;
    }

    public static void Validate(string type, float value)
    {
        if (!float.IsFinite(value)) throw new ValidationException("Значение должно быть конечным числом");
        var valid = type switch
        {
            "brightness" or "contrast" => value is >= 0f and <= 2f,
            "blur" => value is >= 0f and <= 20f,
            _ => false
        };
        if (!valid) throw new ValidationException(type switch
        {
            "brightness" => "Яркость должна быть в диапазоне от 0 до 2 (1 — без изменений)",
            "contrast" => "Контраст должен быть в диапазоне от 0 до 2 (1 — без изменений)",
            "blur" => "Размытие должно быть в диапазоне от 0 до 20",
            _ => "Допустимые настройки: brightness, contrast, blur"
        });
    }
}
