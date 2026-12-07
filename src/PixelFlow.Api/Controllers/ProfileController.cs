using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PixelFlow.Api.Contracts;
using PixelFlow.Infrastructure.Persistence;

namespace PixelFlow.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/profile")]
public sealed class ProfileController(AppDbContext db) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("me")]
    public async Task<IActionResult> GetMe(CancellationToken ct)
    {
        var user = await db.Users
            .AsNoTracking()
            .SingleAsync(x => x.Id == CurrentUserId, ct);

        var friendsCount = await db.Friendships
            .CountAsync(x => x.UserId == CurrentUserId, ct);

        var imagesCount = await db.Images
            .CountAsync(x => x.OwnerId == CurrentUserId, ct);

        var likesReceived = await db.ImageLikes
            .Join(
                db.Images,
                like => like.ImageId,
                image => image.Id,
                (like, image) => new { like, image })
            .CountAsync(x => x.image.OwnerId == CurrentUserId, ct);

        return Ok(new
        {
            user.Id,
            user.Login,
            user.Name,
            user.Description,
            user.CreatedAt,
            friendsCount,
            imagesCount,
            likesReceived
        });
    }

    [HttpPatch("me")]
    public async Task<IActionResult> UpdateMe(
        UpdateProfileRequest request,
        CancellationToken ct)
    {
        var name = NormalizeName(request.Name);
        var description = NormalizeDescription(request.Description);

        if (name is null)
            return BadRequest(new { message = "Имя должно содержать от 2 до 100 символов." });

        if (request.Description is not null && description is null)
            return BadRequest(new { message = "Описание должно содержать не более 255 символов." });

        var user = await db.Users
            .SingleAsync(x => x.Id == CurrentUserId, ct);

        user.UpdateProfile(name, description);
        await db.SaveChangesAsync(ct);

        return Ok(new
        {
            user.Id,
            user.Login,
            user.Name,
            user.Description,
            user.CreatedAt
        });
    }

    private static string? NormalizeName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var name = value.Trim();
        return name.Length is < 2 or > 100 ? null : name;
    }

    private static string? NormalizeDescription(string? value)
    {
        if (value is null)
            return null;

        var description = value.Trim();
        if (description.Length == 0)
            return null;

        return description.Length > 255 ? null : description;
    }
}
