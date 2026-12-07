using Cike.Data.EFCore;
using Cike.OS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Cike.OS.EntityFrameworkCore;

public class CikeOSDbContext : CikeDbContext<CikeOSDbContext>
{
    public CikeOSDbContext(DbContextOptions<CikeOSDbContext> options, IServiceProvider serviceProvider) : base(options, serviceProvider)
    {
    }

    public virtual DbSet<Tool> Tools { get; set; }

    public virtual DbSet<ToolPackage> ToolPackages { get; set; }

    public virtual DbSet<ModelEntity> Models { get; set; }

    public virtual DbSet<ModelProvider> ModelProviders { get; set; }

    public virtual DbSet<UserToolPackage> UserToolPackages { get; set; }

    public virtual DbSet<UserTool> UserTools { get; set; }

    public virtual DbSet<Conversation> Conversations { get; set; }

    public virtual DbSet<ConversationMember> ConversationMembers { get; set; }

    public virtual DbSet<ConversationMessage> ConversationMessages { get; set; }

    public virtual DbSet<ConversationMessageEvent> ConversationMessageEvents { get; set; }

    public virtual DbSet<ConversationFile> ConversationFiles { get; set; }

    public virtual DbSet<MemoryEntry> MemoryEntries { get; set; }

    public virtual DbSet<MemoryEntryRevision> MemoryEntryRevisions { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CikeOSDbContext).Assembly);
    }
}
