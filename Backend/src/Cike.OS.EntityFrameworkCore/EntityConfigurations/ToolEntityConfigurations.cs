using Cike.OS.Domain.Entities;
using Cike.OS.Domain.Shared.ValueObjects;
using Cike.OS.EntityFrameworkCore.ValueConverters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cike.OS.EntityFrameworkCore.EntityConfigurations;

public class ToolPackageConfiguration : IEntityTypeConfiguration<ToolPackage>
{
    public void Configure(EntityTypeBuilder<ToolPackage> builder)
    {
        builder.ToTable("ToolPackages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Code).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(512).IsRequired();
        builder.Property(x => x.Icon).HasMaxLength(64).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.Code });
        builder.HasIndex(x => new { x.TenantId, x.Name });
    }
}

public class ToolConfiguration : IEntityTypeConfiguration<Tool>
{
    public void Configure(EntityTypeBuilder<Tool> builder)
    {
        builder.ToTable("Tools");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Code).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(512).IsRequired();
        builder.Property(x => x.Parameters)
            .HasConversion(JsonValueConverter.Create<List<ToolParameterDefinition>>(), JsonValueConverter.CreateComparer<List<ToolParameterDefinition>>())
            .HasColumnType("json")
            .IsRequired();
        builder.Property(x => x.Setting)
            .HasConversion(JsonValueConverter.Create<ToolSetting>(), JsonValueConverter.CreateComparer<ToolSetting>())
            .HasColumnType("json")
            .IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.Code });
        builder.HasIndex(x => new { x.ToolPackageId, x.Name });
        builder.HasIndex(x => x.TenantId);
    }
}
