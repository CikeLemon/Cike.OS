using Cike.OS.Domain.Entities;
using Cike.OS.Domain.Shared.ValueObjects;
using Cike.OS.EntityFrameworkCore.ValueConverters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cike.OS.EntityFrameworkCore.EntityConfigurations;

public class ModelProviderConfiguration : IEntityTypeConfiguration<ModelProvider>
{
    public void Configure(EntityTypeBuilder<ModelProvider> builder)
    {
        builder.ToTable("ModelProviders");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Name).HasMaxLength(64).IsRequired();
        builder.Property(x => x.BaseUrl).HasMaxLength(512).IsRequired();
        builder.Property(x => x.ApiKey).HasMaxLength(256).IsRequired();
        builder.Property(x => x.Setting)
            .HasConversion(JsonValueConverter.Create<ModelProviderSetting>(), JsonValueConverter.CreateComparer<ModelProviderSetting>())
            .HasColumnType("json")
            .IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.Name });
        builder.HasIndex(x => x.TenantId);
    }
}

public class ModelEntityConfiguration : IEntityTypeConfiguration<ModelEntity>
{
    public void Configure(EntityTypeBuilder<ModelEntity> builder)
    {
        builder.ToTable("Models");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Name).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(512).IsRequired();

        builder.HasOne<ModelProvider>().WithMany(x => x.Models)
            .HasForeignKey(x => x.ModelProviderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.ModelProviderId, x.Name });
        builder.HasIndex(x => x.TenantId);
    }
}
