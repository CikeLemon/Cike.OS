using Cike.OS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cike.OS.EntityFrameworkCore.EntityConfigurations;

public class MemoryEntryEntityConfiguration : IEntityTypeConfiguration<MemoryEntry>
{
    public void Configure(EntityTypeBuilder<MemoryEntry> builder)
    {
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Content)
            .HasMaxLength(2000);

        // 索引一律非唯一（ADR 0001）：软删行仍留在表里，唯一索引会在重建同名条目时撞键
        builder.HasIndex(x => x.TenantId);

        builder.HasIndex(x => x.UserId);

        builder.HasIndex(x => x.AgentId);

        builder.HasIndex(x => x.Type);

        builder.HasIndex(x => new { x.AgentId, x.UserId });
    }
}
