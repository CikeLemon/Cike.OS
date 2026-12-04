using Cike.OS.Domain.Entities;
using Cike.OS.EntityFrameworkCore.ValueConverters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cike.OS.EntityFrameworkCore.EntityConfigurations;

public class UserToolPackageConfiguration : IEntityTypeConfiguration<UserToolPackage>
{
    public void Configure(EntityTypeBuilder<UserToolPackage> builder)
    {
        builder.ToTable("UserToolPackages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.UserId).HasMaxLength(64).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.UserId, x.ToolPackageId });
        builder.HasIndex(x => x.ToolPackageId);
    }
}

public class UserToolConfiguration : IEntityTypeConfiguration<UserTool>
{
    public void Configure(EntityTypeBuilder<UserTool> builder)
    {
        builder.ToTable("UserTools");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.UserId).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Values)
            .HasConversion(JsonValueConverter.Create<Dictionary<string, string>>(), JsonValueConverter.CreateComparer<Dictionary<string, string>>())
            .HasColumnType("json")
            .IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.UserId, x.ToolId });
        builder.HasIndex(x => x.UserToolPackageId);
        builder.HasIndex(x => x.ToolId);
    }
}
