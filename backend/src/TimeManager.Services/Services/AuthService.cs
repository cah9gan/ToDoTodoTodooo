using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using TimeManager.Data;
using TimeManager.Domain.Entities;
using TimeManager.Domain.Enums;
using TimeManager.Domain.Exceptions;
using TimeManager.Domain.Validation;
using TimeManager.Services.Contracts;
using TimeManager.Services.Options;
using TimeManager.Services.Security;

namespace TimeManager.Services.Services;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, SessionMetadata? metadata = null, CancellationToken cancellationToken = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, SessionMetadata? metadata = null, CancellationToken cancellationToken = default);
    Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, SessionMetadata? metadata = null, CancellationToken cancellationToken = default);
    Task LogoutAsync(LogoutRequest request, CancellationToken cancellationToken = default);
    Task LogoutAllAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SessionResponse>> GetSessionsAsync(Guid userId, string? currentRefreshToken = null, CancellationToken cancellationToken = default);
    Task RevokeSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default);
    Task VerifyEmailAsync(VerifyEmailRequest request, CancellationToken cancellationToken = default);
    Task ResendVerificationAsync(ResendVerificationRequest request, CancellationToken cancellationToken = default);
    Task ConfirmEmailChangeAsync(ConfirmEmailChangeRequest request, CancellationToken cancellationToken = default);
    Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default);
    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default);
}

public sealed class AuthService : IAuthService
{
    private sealed record GraceCacheEntry(AuthResponse Response, DateTimeOffset ExpiresAtUtc);

    private readonly AppDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;
    private readonly IEmailSender _emailSender;
    private readonly IMemoryCache _memoryCache;
    private readonly JwtOptions _jwtOptions;
    private readonly SecurityOptions _securityOptions;
    private readonly TimeProvider _timeProvider;

    public AuthService(
        AppDbContext db,
        IPasswordHasher passwordHasher,
        ITokenService tokenService,
        IEmailSender emailSender,
        IMemoryCache memoryCache,
        IOptions<JwtOptions> jwtOptions,
        IOptions<SecurityOptions> securityOptions,
        TimeProvider timeProvider)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _emailSender = emailSender;
        _memoryCache = memoryCache;
        _jwtOptions = jwtOptions.Value;
        _securityOptions = securityOptions.Value;
        _timeProvider = timeProvider;
    }

    public async Task<AuthResponse> RegisterAsync(
        RegisterRequest request,
        SessionMetadata? metadata = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRegistration(request);

        var normalizedEmail = DomainRules.NormalizeEmail(request.Email);
        var exists = await _db.Users.AnyAsync(u => u.Email == normalizedEmail, cancellationToken);
        if (exists)
        {
            throw new ConflictAppException("An account with this email already exists.");
        }

        var timeZoneId = string.IsNullOrWhiteSpace(request.TimeZoneId) ? "UTC" : request.TimeZoneId.Trim();
        var nowUtc = _timeProvider.GetUtcNow();

        var user = new User
        {
            Email = normalizedEmail,
            PasswordHash = _passwordHasher.HashPassword(request.Password),
            DisplayName = request.DisplayName.Trim(),
            TimeZoneId = timeZoneId,
            IsEmailConfirmed = false,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

        _db.Users.Add(user);

        var verificationRawToken = CreateOneTimeToken(
            user,
            OneTimeTokenPurpose.EmailVerification,
            nowUtc.AddHours(_securityOptions.EmailVerificationHours),
            nowUtc);

        var authResponse = IssueSession(user, nowUtc, metadata);
        await _db.SaveChangesAsync(cancellationToken);

        await _emailSender.SendEmailVerificationAsync(user.Email, verificationRawToken, cancellationToken);
        return authResponse;
    }

    public async Task<AuthResponse> LoginAsync(
        LoginRequest request,
        SessionMetadata? metadata = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
        {
            throw new UnauthorizedAppException("Invalid email or password.");
        }

        var normalizedEmail = DomainRules.NormalizeEmail(request.Email);
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);
        if (user is null || !_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            throw new UnauthorizedAppException("Invalid email or password.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var authResponse = IssueSession(user, nowUtc, metadata);
        await _db.SaveChangesAsync(cancellationToken);

        return authResponse;
    }

    public async Task<AuthResponse> RefreshAsync(
        RefreshTokenRequest request,
        SessionMetadata? metadata = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            throw new UnauthorizedAppException("Invalid refresh token.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var incomingHash = _tokenService.ComputeSha256Hex(request.RefreshToken.Trim());
        var graceKey = $"refresh-grace:{incomingHash}";

        var storedToken = await _db.RefreshTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == incomingHash, cancellationToken);

        if (storedToken is null)
        {
            throw new UnauthorizedAppException("Invalid refresh token.");
        }

        if (!storedToken.IsActive(nowUtc))
        {
            // Grace window (по умолчанию 15 сек) для параллельных запросов обновления из нескольких вкладок.
            if (storedToken.RevokedAtUtc is not null &&
                _jwtOptions.RefreshGraceWindowSeconds > 0 &&
                _memoryCache.TryGetValue<GraceCacheEntry>(graceKey, out var cached) &&
                cached is not null &&
                cached.ExpiresAtUtc >= nowUtc)
            {
                return cached.Response;
            }

            // При повторном использовании уже отозванного токена вне grace window отзываем все активные сессии.
            if (storedToken.RevokedAtUtc is not null)
            {
                await RevokeAllActiveRefreshTokensAsync(storedToken.UserId, nowUtc, cancellationToken);
                await _db.SaveChangesAsync(cancellationToken);
            }

            throw new UnauthorizedAppException("Refresh token is expired or revoked.");
        }

        var newRawRefreshToken = _tokenService.GenerateOpaqueToken();
        var newRefreshHash = _tokenService.ComputeSha256Hex(newRawRefreshToken);
        var newRefreshExpires = nowUtc.AddDays(_jwtOptions.RefreshTokenDays);

        storedToken.RevokedAtUtc = nowUtc;
        storedToken.ReplacedByTokenHash = newRefreshHash;
        storedToken.LastUsedAtUtc = nowUtc;

        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = storedToken.UserId,
            TokenHash = newRefreshHash,
            CreatedAtUtc = nowUtc,
            LastUsedAtUtc = nowUtc,
            ExpiresAtUtc = newRefreshExpires,
            UserAgent = TrimMax(metadata?.UserAgent ?? storedToken.UserAgent, 512),
            IpAddress = TrimMax(metadata?.IpAddress ?? storedToken.IpAddress, 64)
        });

        var accessToken = _tokenService.GenerateAccessToken(storedToken.User, nowUtc);
        await _db.SaveChangesAsync(cancellationToken);

        var response = new AuthResponse(
            accessToken.Token,
            accessToken.ExpiresAtUtc,
            newRawRefreshToken,
            newRefreshExpires,
            MapProfile(storedToken.User));

        if (_jwtOptions.RefreshGraceWindowSeconds > 0)
        {
            var ttl = TimeSpan.FromSeconds(_jwtOptions.RefreshGraceWindowSeconds);
            _memoryCache.Set(graceKey, new GraceCacheEntry(response, nowUtc.Add(ttl)), ttl);
        }

        return response;
    }

    public async Task LogoutAsync(LogoutRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return;
        }

        var hash = _tokenService.ComputeSha256Hex(request.RefreshToken.Trim());
        var storedToken = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (storedToken is not null && storedToken.RevokedAtUtc is null)
        {
            storedToken.RevokedAtUtc = _timeProvider.GetUtcNow();
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task LogoutAllAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        await RevokeAllActiveRefreshTokensAsync(userId, _timeProvider.GetUtcNow(), cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SessionResponse>> GetSessionsAsync(
        Guid userId,
        string? currentRefreshToken = null,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var currentHash = string.IsNullOrWhiteSpace(currentRefreshToken)
            ? null
            : _tokenService.ComputeSha256Hex(currentRefreshToken.Trim());

        var tokens = await _db.RefreshTokens
            .AsNoTracking()
            .Where(t => t.UserId == userId && t.RevokedAtUtc == null && t.ExpiresAtUtc > nowUtc)
            .OrderByDescending(t => t.LastUsedAtUtc ?? t.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return tokens
            .Select(t => new SessionResponse(
                t.Id,
                t.CreatedAtUtc,
                t.LastUsedAtUtc,
                t.ExpiresAtUtc,
                t.UserAgent,
                t.IpAddress,
                currentHash is not null && string.Equals(t.TokenHash, currentHash, StringComparison.Ordinal)))
            .ToList();
    }

    public async Task RevokeSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default)
    {
        var token = await _db.RefreshTokens
            .FirstOrDefaultAsync(t => t.Id == sessionId && t.UserId == userId, cancellationToken)
            ?? throw new NotFoundAppException("Session was not found.");

        if (token.RevokedAtUtc is null)
        {
            token.RevokedAtUtc = _timeProvider.GetUtcNow();
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task ConfirmEmailChangeAsync(ConfirmEmailChangeRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            throw new ValidationAppException("Confirmation token is required.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var hash = _tokenService.ComputeSha256Hex(request.Token.Trim());

        var token = await _db.OneTimeTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(
                t => t.TokenHash == hash && t.Purpose == OneTimeTokenPurpose.EmailChange,
                cancellationToken);

        if (token is null || !token.IsUsable(nowUtc) || string.IsNullOrWhiteSpace(token.User.PendingEmail))
        {
            throw new ValidationAppException("Email change token is invalid or expired.");
        }

        var newEmail = DomainRules.NormalizeEmail(token.User.PendingEmail);
        var emailTaken = await _db.Users.AnyAsync(u => u.Email == newEmail && u.Id != token.UserId, cancellationToken);
        if (emailTaken)
        {
            throw new ConflictAppException("An account with this email already exists.");
        }

        var oldEmail = token.User.Email;
        token.UsedAtUtc = nowUtc;
        token.User.Email = newEmail;
        token.User.PendingEmail = null;
        token.User.IsEmailConfirmed = true;
        token.User.UpdatedAtUtc = nowUtc;

        await _db.SaveChangesAsync(cancellationToken);
        await _emailSender.SendEmailChangedNotificationAsync(oldEmail, newEmail, cancellationToken);
    }

    public async Task VerifyEmailAsync(VerifyEmailRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            throw new ValidationAppException("Verification token is required.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var hash = _tokenService.ComputeSha256Hex(request.Token.Trim());

        var token = await _db.OneTimeTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(
                t => t.TokenHash == hash && t.Purpose == OneTimeTokenPurpose.EmailVerification,
                cancellationToken);

        if (token is null || !token.IsUsable(nowUtc))
        {
            throw new ValidationAppException("Verification token is invalid or expired.");
        }

        token.UsedAtUtc = nowUtc;
        token.User.IsEmailConfirmed = true;
        token.User.UpdatedAtUtc = nowUtc;

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task ResendVerificationAsync(ResendVerificationRequest request, CancellationToken cancellationToken = default)
    {
        if (!DomainRules.IsValidEmail(request.Email))
        {
            throw new ValidationAppException("A valid email address is required.");
        }

        var normalizedEmail = DomainRules.NormalizeEmail(request.Email);
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);
        if (user is null || user.IsEmailConfirmed)
        {
            // Не раскрываем факт существования email.
            return;
        }

        var nowUtc = _timeProvider.GetUtcNow();
        await InvalidateUnusedOneTimeTokensAsync(user.Id, OneTimeTokenPurpose.EmailVerification, nowUtc, cancellationToken);

        var rawToken = CreateOneTimeToken(
            user,
            OneTimeTokenPurpose.EmailVerification,
            nowUtc.AddHours(_securityOptions.EmailVerificationHours),
            nowUtc);

        await _db.SaveChangesAsync(cancellationToken);
        await _emailSender.SendEmailVerificationAsync(user.Email, rawToken, cancellationToken);
    }

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
    {
        if (!DomainRules.IsValidEmail(request.Email))
        {
            throw new ValidationAppException("A valid email address is required.");
        }

        var normalizedEmail = DomainRules.NormalizeEmail(request.Email);
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);
        if (user is null)
        {
            return;
        }

        var nowUtc = _timeProvider.GetUtcNow();
        await InvalidateUnusedOneTimeTokensAsync(user.Id, OneTimeTokenPurpose.PasswordReset, nowUtc, cancellationToken);

        var rawToken = CreateOneTimeToken(
            user,
            OneTimeTokenPurpose.PasswordReset,
            nowUtc.AddMinutes(_securityOptions.PasswordResetMinutes),
            nowUtc);

        await _db.SaveChangesAsync(cancellationToken);
        await _emailSender.SendPasswordResetAsync(user.Email, rawToken, cancellationToken);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            throw new ValidationAppException("Reset token is required.");
        }

        ValidatePassword(request.NewPassword, "newPassword");

        var nowUtc = _timeProvider.GetUtcNow();
        var hash = _tokenService.ComputeSha256Hex(request.Token.Trim());

        var token = await _db.OneTimeTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(
                t => t.TokenHash == hash && t.Purpose == OneTimeTokenPurpose.PasswordReset,
                cancellationToken);

        if (token is null || !token.IsUsable(nowUtc))
        {
            throw new ValidationAppException("Reset token is invalid or expired.");
        }

        token.UsedAtUtc = nowUtc;
        token.User.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);
        token.User.UpdatedAtUtc = nowUtc;

        await RevokeAllActiveRefreshTokensAsync(token.UserId, nowUtc, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
    }

    internal static UserProfileResponse MapProfile(User user) => new(
        user.Id,
        user.Email,
        user.DisplayName,
        user.TimeZoneId,
        user.IsEmailConfirmed,
        user.CreatedAtUtc,
        user.UpdatedAtUtc,
        user.PendingEmail);

    internal static void ValidatePassword(string? password, string fieldName = "password")
    {
        if (string.IsNullOrEmpty(password) || password.Length < DomainRules.MinPasswordLength)
        {
            throw new ValidationAppException(
                $"Password must be at least {DomainRules.MinPasswordLength} characters long.",
                new Dictionary<string, string[]> { [fieldName] = [$"Minimum length is {DomainRules.MinPasswordLength} characters."] });
        }

        if (password.Length > DomainRules.MaxPasswordLength)
        {
            throw new ValidationAppException(
                $"Password cannot exceed {DomainRules.MaxPasswordLength} characters.",
                new Dictionary<string, string[]> { [fieldName] = [$"Maximum length is {DomainRules.MaxPasswordLength} characters."] });
        }
    }

    private AuthResponse IssueSession(User user, DateTimeOffset nowUtc, SessionMetadata? metadata = null)
    {
        var accessToken = _tokenService.GenerateAccessToken(user, nowUtc);
        var rawRefreshToken = _tokenService.GenerateOpaqueToken();
        var refreshHash = _tokenService.ComputeSha256Hex(rawRefreshToken);
        var refreshExpires = nowUtc.AddDays(_jwtOptions.RefreshTokenDays);

        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshHash,
            CreatedAtUtc = nowUtc,
            LastUsedAtUtc = nowUtc,
            ExpiresAtUtc = refreshExpires,
            UserAgent = TrimMax(metadata?.UserAgent, 512),
            IpAddress = TrimMax(metadata?.IpAddress, 64)
        });

        return new AuthResponse(
            accessToken.Token,
            accessToken.ExpiresAtUtc,
            rawRefreshToken,
            refreshExpires,
            MapProfile(user));
    }

    private static string? TrimMax(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private string CreateOneTimeToken(User user, OneTimeTokenPurpose purpose, DateTimeOffset expiresAtUtc, DateTimeOffset nowUtc)
    {
        var rawToken = _tokenService.GenerateOpaqueToken();
        _db.OneTimeTokens.Add(new OneTimeToken
        {
            User = user,
            UserId = user.Id,
            Purpose = purpose,
            TokenHash = _tokenService.ComputeSha256Hex(rawToken),
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = expiresAtUtc
        });
        return rawToken;
    }

    private async Task RevokeAllActiveRefreshTokensAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        var activeTokens = await _db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
        {
            token.RevokedAtUtc = nowUtc;
        }
    }

    private async Task InvalidateUnusedOneTimeTokensAsync(
        Guid userId,
        OneTimeTokenPurpose purpose,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        var tokens = await _db.OneTimeTokens
            .Where(t => t.UserId == userId && t.Purpose == purpose && t.UsedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var token in tokens)
        {
            token.UsedAtUtc = nowUtc;
        }
    }

    private static void ValidateRegistration(RegisterRequest request)
    {
        if (!DomainRules.IsValidEmail(request.Email))
        {
            throw new ValidationAppException(
                "A valid email address is required.",
                new Dictionary<string, string[]> { ["email"] = ["Invalid email format."] });
        }

        ValidatePassword(request.Password);

        if (string.IsNullOrWhiteSpace(request.DisplayName) || request.DisplayName.Trim().Length > 120)
        {
            throw new ValidationAppException(
                "Display name is required and must be up to 120 characters.",
                new Dictionary<string, string[]> { ["displayName"] = ["Display name must be between 1 and 120 characters."] });
        }

        if (!string.IsNullOrWhiteSpace(request.TimeZoneId) && !DomainRules.TryResolveTimeZone(request.TimeZoneId, out _))
        {
            throw new ValidationAppException(
                "Unknown time zone identifier.",
                new Dictionary<string, string[]> { ["timeZoneId"] = [$"Time zone '{request.TimeZoneId}' was not recognized."] });
        }
    }
}
