using Microsoft.EntityFrameworkCore;
using PixelFlow.Application.Abstractions;
using PixelFlow.Domain.Entities;

namespace PixelFlow.Infrastructure.Persistence;

public sealed class UserRepository(AppDbContext db) : IUserRepository
{
    public Task<User?> GetByLoginAsync(string login, CancellationToken ct = default) =>
        db.Users.SingleOrDefaultAsync(x => x.Login == login, ct);

    public Task<bool> LoginExistsAsync(string login, CancellationToken ct = default) =>
        db.Users.AnyAsync(x => x.Login == login, ct);

    public async Task AddAsync(User user, CancellationToken ct = default)
    {
        await db.Users.AddAsync(user, ct);
        await db.SaveChangesAsync(ct);
    }
}
