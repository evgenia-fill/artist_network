using PixelFlow.Application.Abstractions;
using PixelFlow.Application.Exceptions;
using PixelFlow.Domain.Entities;

namespace PixelFlow.Application.UseCases.Auth;

public sealed class RegisterUserHandler(IUserRepository users, IPasswordHashService passwords)
{
    public async Task<User> HandleAsync(string? rawLogin, string? password, CancellationToken ct = default)
    {
        var login = NormalizeLogin(rawLogin);
        if (login is null || string.IsNullOrWhiteSpace(password) || password.Length < 8)
            throw new ValidationException("Логин: 3–32 символа, латиница, цифры или _. Пароль: минимум 8 символов.");

        if (await users.LoginExistsAsync(login, ct))
            throw new ConflictException("Логин уже занят.");

        var user = new User(login, "temporary");
        var created = new User(login, passwords.Hash(user, password));
        await users.AddAsync(created, ct);
        return created;
    }

    internal static string? NormalizeLogin(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var login = value.Trim().ToLowerInvariant();
        if (login.Length is < 3 or > 32) return null;
        return login.All(c => char.IsAsciiLetterOrDigit(c) || c == '_') ? login : null;
    }
}
