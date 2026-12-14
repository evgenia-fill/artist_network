using Microsoft.EntityFrameworkCore;
using PixelFlow.Application.Abstractions;
using PixelFlow.Domain.Entities;

namespace PixelFlow.Infrastructure.Persistence;

public sealed class FriendshipRepository(AppDbContext db) : IFriendshipRepository
{
    public async Task<IReadOnlyList<FriendRecord>> GetFriendsAsync(Guid userId, CancellationToken ct = default) =>
        await db.Friendships.Where(x => x.UserId == userId)
            .Join(db.Users, f => f.FriendId, u => u.Id,
                (f, u) => new FriendRecord(u.Id, u.Login, f.CreatedAt))
            .OrderBy(x => x.Login)
            .ToListAsync(ct);

    public Task<User?> GetUserByLoginAsync(string login, CancellationToken ct = default) =>
        db.Users.SingleOrDefaultAsync(x => x.Login == login, ct);

    public Task<bool> ExistsAsync(Guid userId, Guid friendId, CancellationToken ct = default) =>
        db.Friendships.AnyAsync(x => x.UserId == userId && x.FriendId == friendId, ct);

    public async Task AddBothDirectionsAsync(Guid userId, Guid friendId, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.Friendships.Add(new Friendship(userId, friendId));
        db.Friendships.Add(new Friendship(friendId, userId));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
