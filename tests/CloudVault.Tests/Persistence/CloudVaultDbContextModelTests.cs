using CloudVault.Domain.Entities;
using CloudVault.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using DomainFileShare = CloudVault.Domain.Entities.FileShare;

namespace CloudVault.Tests.Persistence;

public sealed class CloudVaultDbContextModelTests
{
    private static CloudVaultDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<CloudVaultDbContext>()
            .UseSqlServer("Server=localhost;Database=ModelValidationOnly;Trusted_Connection=True;TrustServerCertificate=True;")
            .Options;

        return new CloudVaultDbContext(options);
    }

    [Fact]
    public void Model_Should_Configure_Expected_Tables_And_Delete_Behaviors()
    {
        using var context = CreateContext();
        var model = context.Model;

        var fileEntity = model.FindEntityType(typeof(FileItem));
        var folderEntity = model.FindEntityType(typeof(Folder));
        var shareEntity = model.FindEntityType(typeof(DomainFileShare));
        var quotaEntity = model.FindEntityType(typeof(UserStorageQuota));

        Assert.NotNull(fileEntity);
        Assert.NotNull(folderEntity);
        Assert.NotNull(shareEntity);
        Assert.NotNull(quotaEntity);

        Assert.Equal("Files", fileEntity.GetTableName());
        Assert.Equal("Folders", folderEntity.GetTableName());
        Assert.Equal("FileShares", shareEntity.GetTableName());
        Assert.Equal("UserStorageQuotas", quotaEntity.GetTableName());

        Assert.All(folderEntity.GetForeignKeys(), fk => Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior));
        Assert.All(fileEntity.GetForeignKeys(), fk => Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior));

        var shareToFileFk = shareEntity.GetForeignKeys()
            .Single(fk => fk.PrincipalEntityType.ClrType == typeof(FileItem));
        Assert.Equal(DeleteBehavior.Cascade, shareToFileFk.DeleteBehavior);
    }

    [Fact]
    public void Model_Should_Configure_Unique_Indexes_Check_Constraints_And_RowVersion()
    {
        using var context = CreateContext();
        var model = context.GetService<IDesignTimeModel>().Model;

        var fileEntity = model.FindEntityType(typeof(FileItem))!;
        var folderEntity = model.FindEntityType(typeof(Folder))!;
        var quotaEntity = model.FindEntityType(typeof(UserStorageQuota))!;
        var shareEntity = model.FindEntityType(typeof(DomainFileShare))!;
        var tokenEntity = model.FindEntityType(typeof(RefreshToken))!;

        Assert.Contains(fileEntity.GetIndexes(), i => i.IsUnique && i.GetDatabaseName() == "IX_Files_StorageKey");
        Assert.Contains(folderEntity.GetIndexes(), i => i.IsUnique && i.GetFilter() == "[IsDeleted] = 0");
        Assert.Contains(quotaEntity.GetIndexes(), i => i.IsUnique && i.GetDatabaseName() == "IX_UserStorageQuotas_UserId");
        Assert.Contains(shareEntity.GetIndexes(), i => i.IsUnique && i.GetDatabaseName() == "IX_FileShares_TokenHash");
        Assert.Contains(tokenEntity.GetIndexes(), i => i.IsUnique && i.GetDatabaseName() == "IX_RefreshTokens_TokenHash");

        var rowVersion = quotaEntity.FindProperty("RowVersion");
        Assert.NotNull(rowVersion);
        Assert.True(rowVersion.IsConcurrencyToken);

        Assert.NotEmpty(fileEntity.GetCheckConstraints());
        Assert.NotEmpty(shareEntity.GetCheckConstraints());
        Assert.NotEmpty(quotaEntity.GetCheckConstraints());
    }

    [Fact]
    public void Model_Should_Apply_Soft_Delete_Query_Filters()
    {
        using var context = CreateContext();
        var model = context.Model;

        Assert.NotEmpty(model.FindEntityType(typeof(FileItem))!.GetDeclaredQueryFilters());
        Assert.NotEmpty(model.FindEntityType(typeof(Folder))!.GetDeclaredQueryFilters());
        Assert.NotEmpty(model.FindEntityType(typeof(DomainFileShare))!.GetDeclaredQueryFilters());
    }
}
