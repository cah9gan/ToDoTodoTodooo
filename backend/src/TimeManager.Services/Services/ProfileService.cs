using Microsoft.EntityFrameworkCore;
using TimeManager.Data;
using TimeManager.Domain.Exceptions;
using TimeManager.Domain.Validation;
using TimeManager.Services.Contracts;
using TimeManager.Services.Security;

namespace TimeManager.Services.Services;

public interface IProfileService
{
    Task<UserProfileResponse> GetProfileAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<UserProfileResponse> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken cancellationToken = default);
    Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken = default);
    Task DeleteAccountAsync(Guid userId, CancellationToken cancellationToken = default);
}

public sealed class ProfileService : IProfileService
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly TimeProvider _timeProvider;

    public ProfileService(AppDbContext db, IPasswordHasher passwordHasher, TimeProvider timeProvider)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _timeProvider = timeProvider;
    }

    public async Task<UserProfileResponse> GetProfileAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundAppException("User profile was not found.");

        return AuthService.MapProfile(user);
    }

    public async Task<UserProfileResponse> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.DisplayName) || request.DisplayName.Trim().Length > 120)
        {
            throw new ValidationAppException("Display name must be between 1 and 120 characters.");
        }

        if (!DomainRules.TryResolveTimeZone(request.TimeZoneId, out var newTimeZone))
        {
            throw new ValidationAppException($"Time zone '{request.TimeZoneId}' was not recognized.");
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundAppException("User profile was not found.");

        var normalizedTzId = request.TimeZoneId.Trim();
        var timeZoneChanged = !string.Equals(user.TimeZoneId, normalizedTzId, StringComparison.Ordinal);

        user.DisplayName = request.DisplayName.Trim();
        user.TimeZoneId = normalizedTzId;
        user.UpdatedAtUtc = _timeProvider.GetUtcNow();

        // При смене часового пояса пересчитываем локальный StartDate у задач со временем (включая корзину).
        if (timeZoneChanged)
        {
            var timedTasks = await _db.Tasks
                .IgnoreQueryFilters()
                .Where(t => t.UserId == userId && !t.IsAllDay && t.StartAtUtc != null)
                .ToListAsync(cancellationToken);

            foreach (var task in timedTasks)
            {
                var recalculatedDate = DomainRules.ToLocalDate(task.StartAtUtc!.Value, newTimeZone);
                if (task.StartDate != recalculatedDate)
                {
                    task.StartDate = recalculatedDate;
                }
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        return AuthService.MapProfile(user);
    }

    public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken = default)
    {
        AuthService.ValidatePassword(request.NewPassword, "newPassword");

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundAppException("User profile was not found.");

        if (!_passwordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
        {
            throw new ValidationAppException("Current password is incorrect.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);
        user.UpdatedAtUtc = nowUtc;

        var activeTokens = await _db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
        {
            token.RevokedAtUtc = nowUtc;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAccountAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundAppException("User profile was not found.");

        // Жёсткое удаление аккаунта каскадно удаляет все задачи, подзадачи, категории и токены.
        _db.Users.Remove(user);
        await _db.SaveChangesAsync(cancellationToken);
    }
}
