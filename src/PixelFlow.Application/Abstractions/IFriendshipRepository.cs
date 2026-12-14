using PixelFlow.Domain.Entities;

namespace PixelFlow.Application.Abstractions;

public sealed record FriendRecord(Guid Id, string Login, DateTimeOffset CreatedAt);

public interface IFriendshipRepository
{
    Task<IReadOnlyList<FriendRecord>> GetFriendsAsync(Guid userId, CancellationToken ct = default);
    Task<User?> GetUserByLoginAsync(string login, CancellationToken ct = default);
    Task<bool> ExistsAsync(Guid userId, Guid friendId, CancellationToken ct = default);
    Task AddBothDirectionsAsync(Guid userId, Guid friendId, CancellationToken ct = default);
}
