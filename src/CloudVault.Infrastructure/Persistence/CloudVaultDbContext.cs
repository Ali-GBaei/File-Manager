using CloudVault.Domain.Entities;
using CloudVault.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using DomainFileShare = CloudVault.Domain.Entities.FileShare;

namespace CloudVault.Infrastructure.Persistence;

public sealed class CloudVaultDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
{
    public CloudVaultDbContext(DbContextOptions<CloudVaultDbContext> options)
        : base(options)
    {
    }

    public DbSet<Folder> Folders => Set<Folder>();
    public DbSet<FileItem> Files => Set<FileItem>();
    public DbSet<DomainFileShare> FileShares => Set<DomainFileShare>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<UserStorageQuota> UserStorageQuotas => Set<UserStorageQuota>();
    public DbSet<FileActivity> FileActivities => Set<FileActivity>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        configurationBuilder.Properties<DateTime>().HaveColumnType("datetime2");
        configurationBuilder.Properties<DateTime?>().HaveColumnType("datetime2");
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(typeof(CloudVaultDbContext).Assembly);
    }
}
