using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PixelFlow.Infrastructure.Persistence;

namespace PixelFlow.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/feed")]
public sealed class FeedController(AppDbContext db) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Get(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string scope = "friends",
        CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var friendIds = await db.Friendships
            .Where(x => x.UserId == CurrentUserId)
            .Select(x => x.FriendId)
            .ToListAsync(ct);

        var visibleOwnerIds = scope.ToLowerInvariant() switch
        {
            "me" => new[] { CurrentUserId },
            "all" => friendIds.Append(CurrentUserId).ToArray(),
            _ => friendIds.ToArray()
        };

        var query = db.Images
            .AsNoTracking()
            .Where(x => visibleOwnerIds.Contains(x.OwnerId) && (!x.IsPrivate || x.OwnerId == CurrentUserId));

        var totalCount = await query.CountAsync(ct);

        var images = await query
            .Include(x => x.Versions)
            .OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var ownerIds = images.Select(x => x.OwnerId).Distinct().ToArray();
        var imageIds = images.Select(x => x.Id).ToArray();

        var owners = await db.Users
            .AsNoTracking()
            .Where(x => ownerIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, ct);

        var likeCounts = await db.ImageLikes
            .Where(x => imageIds.Contains(x.ImageId))
            .GroupBy(x => x.ImageId)
            .Select(x => new { ImageId = x.Key, Count = x.Count() })
            .ToDictionaryAsync(x => x.ImageId, x => x.Count, ct);

        var likedByMe = await db.ImageLikes
            .Where(x => x.UserId == CurrentUserId && imageIds.Contains(x.ImageId))
            .Select(x => x.ImageId)
            .ToHashSetAsync(ct);

        var items = images.Select(image =>
        {
            var version = image.Versions.Single(x => x.Id == image.CurrentVersionId);
            var owner = owners[image.OwnerId];
            return new
            {
                image.Id,
                image.OwnerId,
                image.CreatedAt,
                image.IsPrivate,
                isMine = image.OwnerId == CurrentUserId,
                likeCount = likeCounts.GetValueOrDefault(image.Id),
                likedByMe = likedByMe.Contains(image.Id),
                fileUrl = $"/api/social/images/{image.Id}/file",
                owner = new
                {
                    owner.Id,
                    owner.Login,
                    owner.Name,
                    owner.Description
                },
                currentVersion = new
                {
                    version.Id,
                    version.Number,
                    version.Operation,
                    version.Parameters,
                    version.ContentType,
                    version.Size,
                    version.Width,
                    version.Height,
                    version.CreatedAt
                }
            };
        });

        return Ok(new
        {
            page,
            pageSize,
            totalCount,
            items
        });
    }
}
