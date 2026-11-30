using Cike.OS.Domain.Entities;
using Cike.OS.Domain.Shared.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.AI;

namespace Cike.OS.EntityFrameworkCore.EntityConfigurations;

public class ConversationEntityConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Title)
            .HasMaxLength(128);

        // 会话摘要：长文本，不限长度

        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => x.AgentId);
    }
}

public class ConversationMemberEntityConfiguration : IEntityTypeConfiguration<ConversationMember>
{
    public void Configure(EntityTypeBuilder<ConversationMember> builder)
    {
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => x.ConversationId);
        builder.HasIndex(x => x.MemberId);
        builder.HasIndex(x => new { x.TenantId, x.ConversationId, x.MemberId });
    }
}

public class ConversationFileEntityConfiguration : IEntityTypeConfiguration<ConversationFile>
{
    public void Configure(EntityTypeBuilder<ConversationFile> builder)
    {
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.UploaderId)
            .HasMaxLength(64);

        builder.Property(x => x.Name)
            .HasMaxLength(256);

        builder.Property(x => x.MimeType)
            .HasMaxLength(128);

        builder.Property(x => x.StoragePath)
            .HasMaxLength(512);

        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => x.ConversationId);
        builder.HasIndex(x => x.UploaderId);
    }
}

public class ConversationMessageEntityConfiguration : IEntityTypeConfiguration<ConversationMessage>
{
    public void Configure(EntityTypeBuilder<ConversationMessage> builder)
    {
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.ErrorMessage)
            .HasMaxLength(512);

        builder.Property(x => x.ModelName)
            .HasMaxLength(128);

        // 轮次消息是聚合内子实体：关系配在聚合这一侧，级联删除走客户端级联（连同集合加载后子项跟着软删）
        builder.HasMany(x => x.Events)
            .WithOne()
            .HasForeignKey(x => x.ConversationMessageId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => new { x.TenantId, x.ConversationId, x.Sequence });
        builder.HasIndex(x => x.Status);
    }
}

public class ConversationMessageEventEntityConfiguration : IEntityTypeConfiguration<ConversationMessageEvent>
{
    public void Configure(EntityTypeBuilder<ConversationMessageEvent> builder)
    {
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Role)
            .HasConversion(
                role => role.Value,
                value => new ChatRole(value))
            .HasMaxLength(64);

        builder.Property(x => x.Contents)
            .HasConversion(
                contents => JsonHelper.Serialize(contents),
                json => JsonColumn.Required<List<AIContent>>(json))
            .HasColumnType("json");

        builder.Property(x => x.MessageId)
            .HasMaxLength(128);

        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => x.ConversationMessageId);
    }
}
