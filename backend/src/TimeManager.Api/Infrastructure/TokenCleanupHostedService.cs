using TimeManager.Services.Services;

namespace TimeManager.Api.Infrastructure;

public sealed class TokenCleanupHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<TokenCleanupHostedService> _logger;
    private readonly TimeSpan _interval;
    private readonly bool _enabled;

    public TokenCleanupHostedService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<TokenCleanupHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        var hours = configuration.GetValue("Security:TokenCleanupIntervalHours", 6);
        _enabled = !configuration.GetValue("Security:TokenCleanupDisabled", false) && hours > 0;
        _interval = TimeSpan.FromHours(Math.Max(1, hours));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_enabled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunCleanupOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to clean up expired authentication tokens.");
            }

            try
            {
                await Task.Delay(_interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task RunCleanupOnceAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var cleanupService = scope.ServiceProvider.GetRequiredService<ITokenCleanupService>();
        var deletedCount = await cleanupService.CleanupExpiredTokensAsync(cancellationToken: cancellationToken);
        if (deletedCount > 0)
        {
            _logger.LogInformation("Cleaned up {DeletedCount} expired or revoked auth tokens.", deletedCount);
        }
    }
}
