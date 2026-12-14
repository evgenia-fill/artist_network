using PixelFlow.Domain.Entities;

namespace PixelFlow.Application.Abstractions;

public interface IUserRepository
{
    Task<User?> GetByLoginAsync(string login, CancellationToken ct = default);
    Task<bool> LoginExistsAsync(string login, CancellationToken ct = default);
    Task AddAsync(User user, CancellationToken ct = default);
}
