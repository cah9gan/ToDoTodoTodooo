using Microsoft.Extensions.Options;
using TimeManager.Services.Options;
using TimeManager.Services.Services;

namespace TimeManager.Api.Infrastructure;

public sealed class ReminderHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ReminderHostedService> _logger;
    private readonly ReminderOptions _options;

    public ReminderHostedService(
        IServiceScopeFactory scopeFactory,
        IOptions<ReminderOptions> options,
        ILogger<ReminderHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_options.Disabled || _options.PollIntervalSeconds <= 0)
        {
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Max(10, _options.PollIntervalSeconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var dispatcher = scope.ServiceProvider.GetRequiredService<IReminderDispatcher>();
                var count = await dispatcher.DispatchDueRemindersAsync(stoppingToken);
                if (count > 0)
                {
                    _logger.LogInformation("Dispatched {ReminderCount} reminder notification(s).", count);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to dispatch due task reminders.");
            }

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
