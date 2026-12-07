using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PixelFlow.Application.Abstractions;
using PixelFlow.Infrastructure.Persistence;

namespace PixelFlow.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/social/images")]
public sealed class SocialImagesController(
    AppDbContext db,
    IFileStorage storage) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("{id:guid}/file")]
    public async Task<IActionResult> GetFile(Guid id, CancellationToken ct)
    {
        var image = await db.Images
            .AsNoTracking()
            .Include(x => x.Versions)
            .SingleOrDefaultAsync(x => x.Id == id, ct);

        if (image is null || !await CanAccessAsync(image.OwnerId, ct))
            return NotFound();

        var version = image.Versions.Single(x => x.Id == image.CurrentVersionId);
        await using var stream = await storage.OpenReadAsync(version.FilePath, ct);
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory, ct);
        return File(memory.ToArray(), version.ContentType);
    }

    [HttpPut("{id:guid}/like")]
    public async Task<IActionResult> Like(Guid id, CancellationToken ct)
    {
        var image = await db.Images
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, ct);

        if (image is null || !await CanAccessAsync(image.OwnerId, ct))
            return NotFound();

        var exists = await db.ImageLikes
            .AnyAsync(x => x.ImageId == id && x.UserId == CurrentUserId, ct);

        if (!exists)
        {
            db.ImageLikes.Add(new Domain.Entities.ImageLike(id, CurrentUserId));
            await db.SaveChangesAsync(ct);
        }

        var likeCount = await db.ImageLikes
            .CountAsync(x => x.ImageId == id, ct);

        return Ok(new
        {
            imageId = id,
            likeCount,
            likedByMe = true
        });
    }

    [HttpDelete("{id:guid}/like")]
    public async Task<IActionResult> Unlike(Guid id, CancellationToken ct)
    {
        var image = await db.Images
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, ct);

        if (image is null || !await CanAccessAsync(image.OwnerId, ct))
            return NotFound();

        var like = await db.ImageLikes
            .SingleOrDefaultAsync(x => x.ImageId == id && x.UserId == CurrentUserId, ct);

        if (like is not null)
        {
            db.ImageLikes.Remove(like);
            await db.SaveChangesAsync(ct);
        }

        var likeCount = await db.ImageLikes
            .CountAsync(x => x.ImageId == id, ct);

        return Ok(new
        {
            imageId = id,
            likeCount,
            likedByMe = false
        });
    }

    private Task<bool> CanAccessAsync(Guid ownerId, CancellationToken ct) =>
        ownerId == CurrentUserId
            ? Task.FromResult(true)
            : db.Friendships.AnyAsync(x => x.UserId == CurrentUserId && x.FriendId == ownerId, ct);
}
