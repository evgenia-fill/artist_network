using PixelFlow.Domain.Entities;

namespace PixelFlow.Application.Abstractions;

public interface IPasswordHashService
{
    string Hash(User user, string password);
    bool Verify(User user, string password);
}
