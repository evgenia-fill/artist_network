using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PixelFlow.Api.Contracts;
using PixelFlow.Domain.Entities;
using PixelFlow.Infrastructure.Persistence;

namespace PixelFlow.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/friends")]
public sealed class FriendsController(AppDbContext db) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.Parse(User.FindFirstValue(
            ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var friends = await db.Friendships
            .Where(x => x.UserId == CurrentUserId)
            .Join(
                db.Users,
                friendship => friendship.FriendId,
                user => user.Id,
                (friendship, user) => new
                {
                    user.Id,
                    user.Login,
                    user.Name,
                    user.Description,
                    friendship.CreatedAt,
                    imagesCount = db.Images.Count(image => image.OwnerId == user.Id && !image.IsPrivate)
                })
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Login)
            .ToListAsync(ct);

        return Ok(friends);
    }

    [HttpGet("suggestions")]
    public async Task<IActionResult> Suggestions(
        [FromQuery] string? query,
        [FromQuery] int limit = 10,
        CancellationToken ct = default)
    {
        limit = Math.Clamp(limit, 1, 50);
        var currentUserId = CurrentUserId;

        var friendIds = db.Friendships
            .Where(x => x.UserId == currentUserId)
            .Select(x => x.FriendId);

        var users = db.Users
            .AsNoTracking()
            .Where(x => x.Id != currentUserId && !friendIds.Contains(x.Id));

        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim().ToLower();
            users = users.Where(x => x.Login.Contains(q) || x.Name.ToLower().Contains(q));
        }

        var items = await users
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Login)
            .Take(limit)
            .Select(x => new
            {
                x.Id,
                x.Login,
                x.Name,
                x.Description,
                x.CreatedAt
            })
            .ToListAsync(ct);

        return Ok(items);
    }

    [HttpPost]
    public async Task<IActionResult> Add(
        AddFriendRequest request,
        CancellationToken ct)
    {
        var login = request.Login?.Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(login))
            return BadRequest(new { message = "Укажите логин." });

        var friend = await db.Users
            .SingleOrDefaultAsync(x => x.Login == login, ct);

        if (friend is null)
            return NotFound(new { message = "Пользователь не найден." });

        var userId = CurrentUserId;

        if (friend.Id == userId)
            return BadRequest(new
            {
                message = "Нельзя добавить самого себя."
            });

        if (await db.Friendships.AnyAsync(
            x => x.UserId == userId && x.FriendId == friend.Id, ct))
        {
            return Conflict(new
            {
                message = "Этот пользователь уже в друзьях."
            });
        }

        await using var transaction =
            await db.Database.BeginTransactionAsync(ct);

        db.Friendships.Add(new Friendship(userId, friend.Id));
        db.Friendships.Add(new Friendship(friend.Id, userId));

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Ok(new
        {
            friend.Id,
            friend.Login,
            friend.Name,
            friend.Description
        });
    }

    [HttpDelete("{friendId:guid}")]
    public async Task<IActionResult> Remove(Guid friendId, CancellationToken ct)
    {
        var userId = CurrentUserId;

        var direct = await db.Friendships
            .Where(x => x.UserId == userId && x.FriendId == friendId)
            .ToListAsync(ct);

        var reverse = await db.Friendships
            .Where(x => x.UserId == friendId && x.FriendId == userId)
            .ToListAsync(ct);

        if (direct.Count == 0 && reverse.Count == 0)
            return NotFound(new { message = "Пользователь не найден в друзьях." });

        db.Friendships.RemoveRange(direct);
        db.Friendships.RemoveRange(reverse);
        await db.SaveChangesAsync(ct);

        return NoContent();
    }
}
