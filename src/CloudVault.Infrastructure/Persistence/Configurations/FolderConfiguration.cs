using CloudVault.Domain.Common;
using CloudVault.Domain.Entities;
using CloudVault.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CloudVault.Infrastructure.Persistence.Configurations;

internal sealed class FolderConfiguration : IEntityTypeConfiguration<Folder>
{
    public void Configure(EntityTypeBuilder<Folder> builder)
    {
        builder.ToTable("Folders");

        builder.HasKey(f => f.Id);

        builder.Property(f => f.Name)
            .HasMaxLength(DomainConstants.MaxFolderNameLength)
            .IsRequired();

        builder.Property(f => f.NormalizedName)
            .HasMaxLength(DomainConstants.MaxFolderNameLength)
            .IsRequired();

        builder.Property(f => f.OwnerId).IsRequired();
        builder.Property(f => f.IsStarred).IsRequired();
        builder.Property(f => f.IsDeleted).IsRequired();
        builder.Property(f => f.CreatedAtUtc).IsRequired();
        builder.Property(f => f.UpdatedAtUtc).IsRequired();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(f => f.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(f => f.ParentFolder)
            .WithMany(f => f.SubFolders)
            .HasForeignKey(f => f.ParentFolderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(f => f.SubFolders).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(f => f.Files).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasQueryFilter(f => !f.IsDeleted);

        builder.HasIndex(f => new { f.OwnerId, f.ParentFolderId, f.NormalizedName })
            .IsUnique()
            .HasFilter("[IsDeleted] = 0")
            .HasDatabaseName("IX_Folders_OwnerId_ParentFolderId_NormalizedName");

        builder.HasIndex(f => new { f.OwnerId, f.IsDeleted, f.IsStarred })
            .HasDatabaseName("IX_Folders_OwnerId_IsDeleted_IsStarred");

        builder.HasIndex(f => new { f.IsDeleted, f.DeletedAtUtc })
            .HasDatabaseName("IX_Folders_IsDeleted_DeletedAtUtc");

        builder.HasIndex(f => f.DeletedBatchId)
            .HasDatabaseName("IX_Folders_DeletedBatchId");
    }
}
