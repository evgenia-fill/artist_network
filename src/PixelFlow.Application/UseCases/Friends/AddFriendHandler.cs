using PixelFlow.Application.Abstractions;
using PixelFlow.Application.Exceptions;

namespace PixelFlow.Application.UseCases.Friends;

public sealed class AddFriendHandler(IFriendshipRepository friendships)
{
    public async Task<FriendRecord> HandleAsync(Guid userId, string? rawLogin, CancellationToken ct = default)
    {
        var login = rawLogin?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(login))
            throw new ValidationException("Укажите логин.");

        var friend = await friendships.GetUserByLoginAsync(login, ct)
            ?? throw new NotFoundException("Пользователь не найден.");
        if (friend.Id == userId)
            throw new ValidationException("Нельзя добавить самого себя.");
        if (await friendships.ExistsAsync(userId, friend.Id, ct))
            throw new ConflictException("Этот пользователь уже в друзьях.");

        await friendships.AddBothDirectionsAsync(userId, friend.Id, ct);
        return new FriendRecord(friend.Id, friend.Login, DateTimeOffset.UtcNow);
    }
}
