using Microsoft.EntityFrameworkCore;
using TimeManager.Data;

namespace TimeManager.Services.Services;

public interface ITokenCleanupService
{
    Task<int> CleanupExpiredTokensAsync(TimeSpan? retention = null, CancellationToken cancellationToken = default);
}

public sealed class TokenCleanupService : ITokenCleanupService
{
    private static readonly TimeSpan DefaultRetention = TimeSpan.FromDays(7);

    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;

    public TokenCleanupService(AppDbContext db, TimeProvider timeProvider)
    {
        _db = db;
        _timeProvider = timeProvider;
    }

    public async Task<int> CleanupExpiredTokensAsync(
        TimeSpan? retention = null,
        CancellationToken cancellationToken = default)
    {
        var cutoff = _timeProvider.GetUtcNow() - (retention ?? DefaultRetention);

        var deletedRefresh = await _db.RefreshTokens
            .Where(t => t.ExpiresAtUtc < cutoff || (t.RevokedAtUtc != null && t.RevokedAtUtc < cutoff))
            .ExecuteDeleteAsync(cancellationToken);

        var deletedOneTime = await _db.OneTimeTokens
            .Where(t => t.ExpiresAtUtc < cutoff || (t.UsedAtUtc != null && t.UsedAtUtc < cutoff))
            .ExecuteDeleteAsync(cancellationToken);

        return deletedRefresh + deletedOneTime;
    }
}
