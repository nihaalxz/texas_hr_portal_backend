using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TexasHrPortal.Application.Interfaces;
using TexasHrPortal.Application.Services;
using TexasHrPortal.Infrastructure.Data;
using TexasHrPortal.Infrastructure.Options;
using TexasHrPortal.Infrastructure.Security;
using TexasHrPortal.Infrastructure.Services;

namespace TexasHrPortal.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddHrInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AccountsPortalOptions>(configuration.GetSection(AccountsPortalOptions.SectionName));
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<SyncOptions>(configuration.GetSection(SyncOptions.SectionName));

        var connectionString = configuration.GetConnectionString("DefaultConnection") ?? "Data Source=hr_portal_dev.db";
        var isSqlServer = connectionString.Contains("Server=", StringComparison.OrdinalIgnoreCase)
            || connectionString.Contains("Initial Catalog=", StringComparison.OrdinalIgnoreCase);

        services.AddDbContext<HrDbContext>(options =>
        {
            if (isSqlServer)
            {
                options.UseSqlServer(connectionString);
            }
            else
            {
                options.UseSqlite(connectionString);
            }
        });

        services.AddScoped<IHrDbContext>(sp => sp.GetRequiredService<HrDbContext>());
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddScoped<IHrPayrollFacadeService, HrPayrollFacadeService>();
        services.AddSingleton<ILeaveProofStorage, LocalLeaveProofStorage>();
        services.AddScoped<ILeaveRequestService, LeaveRequestService>();
        services.AddScoped<IStaffReminderService, StaffReminderService>();

        var accountsOptions = configuration.GetSection(AccountsPortalOptions.SectionName).Get<AccountsPortalOptions>()
            ?? new AccountsPortalOptions();

        services.AddHttpClient<IAccountsPortalClient, AccountsPortalClient>(client =>
        {
            client.BaseAddress = new Uri(accountsOptions.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(accountsOptions.TimeoutSeconds, 5, 120));
        });

        return services;
    }
}
