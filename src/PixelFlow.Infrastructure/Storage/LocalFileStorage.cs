using PixelFlow.Application.Abstractions;

namespace PixelFlow.Infrastructure.Storage;

public sealed class LocalFileStorage(string rootPath) : IFileStorage
{
    private readonly string _rootPath = Path.GetFullPath(rootPath);

    public async Task<string> SaveAsync(byte[] content, string extension, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Directory.CreateDirectory(_rootPath);

        var fileName = $"{Guid.NewGuid():N}{extension}";
        await File.WriteAllBytesAsync(Path.Combine(_rootPath, fileName), content, ct);
        return fileName;
    }

    public Task<Stream> OpenReadAsync(string path, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Stream stream = new FileStream(Path.Combine(_rootPath, path), new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.Read,
            Options = FileOptions.Asynchronous | FileOptions.SequentialScan
        });
        return Task.FromResult(stream);
    }
}
