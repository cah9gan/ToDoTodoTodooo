using TimeManager.Domain.Enums;

namespace TimeManager.Domain.Entities;

public class OneTimeToken
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public OneTimeTokenPurpose Purpose { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? UsedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public User User { get; set; } = null!;

    public bool IsUsable(DateTimeOffset nowUtc) => UsedAtUtc is null && ExpiresAtUtc > nowUtc;
}
