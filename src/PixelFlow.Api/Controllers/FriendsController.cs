using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PixelFlow.Api.Contracts;
using PixelFlow.Application.Exceptions;
using PixelFlow.Application.UseCases.Friends;

namespace PixelFlow.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/friends")]
public sealed class FriendsController(
    GetFriendsHandler getFriends,
    AddFriendHandler addFriend) : ControllerBase
{
    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        Ok(await getFriends.HandleAsync(CurrentUserId, ct));

    [HttpPost]
    public async Task<IActionResult> Add(AddFriendRequest request, CancellationToken ct)
    {
        try
        {
            var friend = await addFriend.HandleAsync(CurrentUserId, request.Login, ct);
            return Ok(new { friend.Id, friend.Login });
        }
        catch (ValidationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (NotFoundException ex) { return NotFound(new { message = ex.Message }); }
        catch (ConflictException ex) { return Conflict(new { message = ex.Message }); }
    }
}
