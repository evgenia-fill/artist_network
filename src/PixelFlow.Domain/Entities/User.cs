namespace PixelFlow.Domain.Entities;

public sealed class User
{
    private User() { }

    public User(string login, string passwordHash, string name, string? description)
    {
        Id = Guid.NewGuid();
        Login = login;
        PasswordHash = passwordHash;
        Name = name;
        Description = description;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public string Login { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public void UpdateProfile(string name, string? description)
    {
        Name = name;
        Description = description;
    }
}
