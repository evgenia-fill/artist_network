using PixelFlow.Application.Abstractions;
using PixelFlow.Domain.Entities;

namespace PixelFlow.Application.UseCases.Auth;

public sealed class AuthenticateUserHandler(IUserRepository users, IPasswordHashService passwords)
{
    public async Task<User?> HandleAsync(string? rawLogin, string? password, CancellationToken ct = default)
    {
        var login = RegisterUserHandler.NormalizeLogin(rawLogin);
        if (login is null || string.IsNullOrEmpty(password)) return null;
        var user = await users.GetByLoginAsync(login, ct);
        return user is not null && passwords.Verify(user, password) ? user : null;
    }
}
