using CloudVault.Application.Auth.Interfaces;
using CloudVault.Application.Common.Interfaces;
using CloudVault.Application.Dashboard.Interfaces;
using CloudVault.Application.Files.Interfaces;
using CloudVault.Application.Folders.Interfaces;
using CloudVault.Application.Shares.Interfaces;
using CloudVault.Application.Storage;
using CloudVault.Application.Trash.Interfaces;
using CloudVault.Domain.Enums;
using CloudVault.Infrastructure.BackgroundJobs;
using CloudVault.Infrastructure.Identity;
using CloudVault.Infrastructure.Persistence;
using CloudVault.Infrastructure.Services;
using CloudVault.Infrastructure.Storage;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CloudVault.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Connection string 'ConnectionStrings:DefaultConnection' is not configured.");
        }

        services.AddDbContext<CloudVaultDbContext>(options =>
        {
            options.UseSqlServer(connectionString, sqlOptions =>
            {
                sqlOptions.MigrationsAssembly(typeof(CloudVaultDbContext).Assembly.FullName);
                sqlOptions.EnableRetryOnFailure(
                    maxRetryCount: 3,
                    maxRetryDelay: TimeSpan.FromSeconds(5),
                    errorNumbersToAdd: null);
            });
        });

        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;

                options.Password.RequiredLength = 8;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireDigit = true;
                options.Password.RequireNonAlphanumeric = true;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<CloudVaultDbContext>()
            .AddDefaultTokenProviders();

        services
            .AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services
            .AddOptions<StorageOptions>()
            .Bind(configuration.GetSection(StorageOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services
            .AddOptions<MaintenanceOptions>()
            .Bind(configuration.GetSection(MaintenanceOptions.SectionName));

        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddSingleton<JwtTokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IFileService, FileService>();
        services.AddScoped<IFolderService, FolderService>();
        services.AddScoped<ITrashService, TrashService>();
        services.AddScoped<IShareService, ShareService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddHostedService<MaintenanceBackgroundService>();

        services.AddSingleton<IFileValidationService, FileValidationService>();
        services.AddSingleton<LocalFileStorage>();
        services.AddSingleton<IFileStorage>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<StorageOptions>>().Value;
            return options.Provider switch
            {
                StorageProviderType.Local => sp.GetRequiredService<LocalFileStorage>(),
                // Future providers (e.g. S3FileStorage) plug in here without changing Application use cases.
                _ => throw new NotSupportedException(
                    $"Storage provider '{options.Provider}' is not yet configured.")
            };
        });

        return services;
    }
}
