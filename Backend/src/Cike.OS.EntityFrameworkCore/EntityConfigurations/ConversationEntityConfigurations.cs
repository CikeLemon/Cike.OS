using Cike.OS.Domain.Entities;
using Cike.OS.EntityFrameworkCore.ValueConverters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.AI;

namespace Cike.OS.EntityFrameworkCore.EntityConfigurations;

public class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.ToTable("Conversations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Title).HasMaxLength(256).IsRequired();
        builder.Property(x => x.Summary).HasColumnType("longtext");

        builder.HasMany(x => x.Members).WithOne().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ConversationMemberConfiguration : IEntityTypeConfiguration<ConversationMember>
{
    public void Configure(EntityTypeBuilder<ConversationMember> builder)
    {
        builder.ToTable("ConversationMembers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.MemberId).HasMaxLength(64).IsRequired();

        builder.HasIndex(x => new { x.ConversationId, x.MemberId });
    }
}

public class ConversationMessageConfiguration : IEntityTypeConfiguration<ConversationMessage>
{
    public void Configure(EntityTypeBuilder<ConversationMessage> builder)
    {
        builder.ToTable("ConversationMessages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.ModelName).HasMaxLength(128).IsRequired();
        builder.Property(x => x.ErrorMessage).HasMaxLength(1024);

        // 序号由数据库触发器分配（见 docs/adr/0004）：插入时不写这一列，插入后回读
        builder.Property(x => x.Sequence).ValueGeneratedOnAdd().HasDefaultValueSql("0");
        builder.Property(x => x.CompletedAt).HasDefaultValueSql("'1970-01-01 00:00:00'");

        builder.HasMany(x => x.Events).WithOne().HasForeignKey(x => x.ConversationMessageId).OnDelete(DeleteBehavior.Cascade);

        // 同一会话内序号不重复：触发器已按会话串行分配，唯一索引只是最后一道防线
        builder.HasIndex(x => new { x.ConversationId, x.Sequence }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.Status });
    }
}

public class ConversationMessageEventConfiguration : IEntityTypeConfiguration<ConversationMessageEvent>
{
    public void Configure(EntityTypeBuilder<ConversationMessageEvent> builder)
    {
        builder.ToTable("ConversationMessageEvents");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        // 一条事件就是一条完整的 ChatMessage：角色存字符串，内容按 M.E.AI 的多态 JSON（判别键 $type）存。
        builder.Property(x => x.Role)
            .HasConversion(x => x.Value, value => new ChatRole(value))
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(x => x.Contents)
            .HasConversion(JsonValueConverter.Create<IList<AIContent>>(), JsonValueConverter.CreateComparer<IList<AIContent>>())
            .HasColumnType("json")
            .IsRequired();

        builder.HasIndex(x => new { x.ConversationMessageId, x.CreatedAt });
    }
}

public class ConversationFileConfiguration : IEntityTypeConfiguration<ConversationFile>
{
    public void Configure(EntityTypeBuilder<ConversationFile> builder)
    {
        builder.ToTable("ConversationFiles");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Name).HasMaxLength(256).IsRequired();
        builder.Property(x => x.MimeType).HasMaxLength(128).IsRequired();
        builder.Property(x => x.StoragePath).HasMaxLength(512).IsRequired();

        builder.HasIndex(x => x.ConversationMessageId);
        builder.HasIndex(x => new { x.TenantId, x.ConversationId });
    }
}
