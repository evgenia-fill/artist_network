using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PixelFlow.Infrastructure.Persistence;

namespace PixelFlow.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/users")]
public sealed class UsersController(AppDbContext db) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] string? query,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var users = db.Users.AsNoTracking().Where(x => x.Id != CurrentUserId);

        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim().ToLower();
            users = users.Where(x =>
                x.Login.Contains(q) ||
                x.Name.ToLower().Contains(q));
        }

        var friendIds = await db.Friendships
            .Where(x => x.UserId == CurrentUserId)
            .Select(x => x.FriendId)
            .ToHashSetAsync(ct);

        var totalCount = await users.CountAsync(ct);

        var items = await users
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Login)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new
            {
                x.Id,
                x.Login,
                x.Name,
                x.Description,
                x.CreatedAt,
                imagesCount = db.Images.Count(image => image.OwnerId == x.Id && !image.IsPrivate),
                friendsCount = db.Friendships.Count(friendship => friendship.UserId == x.Id)
            })
            .ToListAsync(ct);

        return Ok(new
        {
            page,
            pageSize,
            totalCount,
            items = items.Select(x => new
            {
                x.Id,
                x.Login,
                x.Name,
                x.Description,
                x.CreatedAt,
                x.imagesCount,
                x.friendsCount,
                isFriend = friendIds.Contains(x.Id)
            })
        });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var user = await db.Users
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.Id,
                x.Login,
                x.Name,
                x.Description,
                x.CreatedAt,
                imagesCount = db.Images.Count(image => image.OwnerId == x.Id && (!image.IsPrivate || x.Id == CurrentUserId)),
                friendsCount = db.Friendships.Count(friendship => friendship.UserId == x.Id)
            })
            .SingleOrDefaultAsync(ct);

        if (user is null)
            return NotFound(new { message = "Пользователь не найден." });

        var isFriend = await db.Friendships
            .AnyAsync(x => x.UserId == CurrentUserId && x.FriendId == id, ct);

        return Ok(new
        {
            user.Id,
            user.Login,
            user.Name,
            user.Description,
            user.CreatedAt,
            user.imagesCount,
            user.friendsCount,
            isFriend,
            isMe = id == CurrentUserId
        });
    }

    [HttpGet("{id:guid}/images")]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> GetImages(
        Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var canView = id == CurrentUserId || await db.Friendships
            .AnyAsync(x => x.UserId == CurrentUserId && x.FriendId == id, ct);

        if (!canView)
            return NotFound(new { message = "Галерея недоступна." });

        var query = db.Images
            .AsNoTracking()
            .Where(x => x.OwnerId == id && (!x.IsPrivate || id == CurrentUserId));
        var totalCount = await query.CountAsync(ct);
        var images = await query
            .Include(x => x.Versions)
            .OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var imageIds = images.Select(x => x.Id).ToArray();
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
            return new
            {
                image.Id,
                image.OwnerId,
                image.CreatedAt,
                image.IsPrivate,
                likeCount = likeCounts.GetValueOrDefault(image.Id),
                likedByMe = likedByMe.Contains(image.Id),
                fileUrl = $"/api/social/images/{image.Id}/file",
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
