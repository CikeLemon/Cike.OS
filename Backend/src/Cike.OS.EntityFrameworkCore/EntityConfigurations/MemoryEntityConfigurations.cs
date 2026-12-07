using Cike.OS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cike.OS.EntityFrameworkCore.EntityConfigurations;

public class MemoryEntryConfiguration : IEntityTypeConfiguration<MemoryEntry>
{
    public void Configure(EntityTypeBuilder<MemoryEntry> builder)
    {
        builder.ToTable("MemoryEntries");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.UserId).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Content).HasMaxLength(2000).IsRequired();

        builder.HasMany(x => x.Revisions).WithOne().HasForeignKey(x => x.MemoryEntryId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.TenantId, x.UserId, x.Status });
    }
}

public class MemoryEntryRevisionConfiguration : IEntityTypeConfiguration<MemoryEntryRevision>
{
    public void Configure(EntityTypeBuilder<MemoryEntryRevision> builder)
    {
        builder.ToTable("MemoryEntryRevisions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.OldContent).HasMaxLength(2000);
        builder.Property(x => x.NewContent).HasMaxLength(2000);

        builder.HasIndex(x => x.MemoryEntryId);
    }
}
