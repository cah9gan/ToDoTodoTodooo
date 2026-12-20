using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TimeManager.Services.Options;
using TimeManager.Services.Security;
using TimeManager.Services.Services;

namespace TimeManager.Services;

public static class DependencyInjection
{
    public static IServiceCollection AddServicesLayer(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddMemoryCache();

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<SecurityOptions>(configuration.GetSection(SecurityOptions.SectionName));
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        services.Configure<WebPushOptions>(configuration.GetSection(WebPushOptions.SectionName));
        services.Configure<ReminderOptions>(configuration.GetSection(ReminderOptions.SectionName));

        services.AddSingleton<IPasswordHasher, Argon2idPasswordHasher>();
        services.AddSingleton<ITokenService, TokenService>();
        services.AddScoped<IWebPushSender, WebPushSender>();

        var emailProvider = configuration["Email:Provider"];
        if (string.Equals(emailProvider, "Smtp", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IEmailSender, MailKitEmailSender>();
        }
        else
        {
            services.AddScoped<IEmailSender, LoggingEmailSender>();
        }

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<ITaskService, TaskService>();
        services.AddScoped<ISubtaskService, SubtaskService>();
        services.AddScoped<ICalendarService, CalendarService>();
        services.AddScoped<ITokenCleanupService, TokenCleanupService>();
        services.AddScoped<IReminderService, ReminderService>();
        services.AddScoped<IPushSubscriptionService, PushSubscriptionService>();
        services.AddScoped<IReminderDispatcher, ReminderDispatcher>();
        services.AddScoped<IStatsService, StatsService>();
        services.AddScoped<IExportService, ExportService>();

        return services;
    }
}
