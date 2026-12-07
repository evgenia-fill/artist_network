using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PixelFlow.Infrastructure.Persistence;

namespace PixelFlow.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/images/{id:guid}/visibility")]
public sealed class ImageVisibilityController(AppDbContext db) : ControllerBase
{
    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var visibility = await db.Images.AsNoTracking()
            .Where(image => image.Id == id && image.OwnerId == CurrentUserId)
            .Select(image => new { image.IsPrivate })
            .SingleOrDefaultAsync(ct);
        return visibility is null ? NotFound() : Ok(visibility);
    }

    [HttpPut]
    public async Task<IActionResult> Update(Guid id, ImageVisibilityRequest request, CancellationToken ct)
    {
        var image = await db.Images
            .SingleOrDefaultAsync(image => image.Id == id && image.OwnerId == CurrentUserId, ct);
        if (image is null)
            return NotFound();

        image.SetVisibility(request.IsPrivate);
        await db.SaveChangesAsync(ct);
        return Ok(new { image.IsPrivate });
    }
}

public sealed record ImageVisibilityRequest([property: JsonRequired] bool IsPrivate);
