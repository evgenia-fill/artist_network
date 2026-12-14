using PixelFlow.Application.Abstractions;

namespace PixelFlow.Application.UseCases.Friends;

public sealed class GetFriendsHandler(IFriendshipRepository friendships)
{
    public Task<IReadOnlyList<FriendRecord>> HandleAsync(Guid userId, CancellationToken ct = default) =>
        friendships.GetFriendsAsync(userId, ct);
}
