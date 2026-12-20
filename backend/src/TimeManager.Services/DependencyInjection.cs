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

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<SecurityOptions>(configuration.GetSection(SecurityOptions.SectionName));

        services.AddSingleton<IPasswordHasher, Argon2idPasswordHasher>();
        services.AddSingleton<ITokenService, TokenService>();
        services.AddScoped<IEmailSender, LoggingEmailSender>();

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<ITaskService, TaskService>();
        services.AddScoped<ISubtaskService, SubtaskService>();
        services.AddScoped<ICalendarService, CalendarService>();
        services.AddScoped<ITokenCleanupService, TokenCleanupService>();

        return services;
    }
}
