using Cike.OS.Application.Memories.Commands;
using Cike.OS.Memory;

namespace Cike.OS.Application.Memories;

/// <summary>记忆条目的写用例：当前用户编辑、删除自己的记忆。</summary>
public class MemoryEntryCommandHandler(
    IRepository<MemoryEntry, long> entries,
    IMemoryVectorIndex vectorIndex,
    ICurrentUser currentUser)
{
    private string UserId => currentUser.Id ?? throw new UserFriendlyException("当前没有登录用户。");

    [LocalEventHandler]
    public async Task UpdateAsync(UpdateMemoryEntryCommand command, CancellationToken ct = default)
    {
        var entry = await FindOwnedAsync(command.Id, ct);
        entry.Rewrite(command.Dto.Type, command.Dto.Content, entry.Importance, entry.SourceConversationId);
        entry.SetPinned(command.Dto.IsPinned);
        await entries.UpdateAsync(entry, cancellationToken: ct);

        await vectorIndex.UpsertAsync(entry.UserId, [entry.Adapt<MemoryEntryView>()], ct);
    }

    [LocalEventHandler]
    public async Task DeleteAsync(DeleteMemoryEntryCommand command, CancellationToken ct = default)
    {
        var entry = await FindOwnedAsync(command.Id, ct);
        entry.Retire();
        await entries.DeleteAsync(entry, cancellationToken: ct);
        await vectorIndex.DeleteAsync([entry.Id], ct);
    }

    private async Task<MemoryEntry> FindOwnedAsync(long id, CancellationToken ct)
    {
        var entry = await entries.GetAsync(id, ct);
        return entry is null || entry.UserId != UserId
            ? throw new UserFriendlyException("记忆条目不存在。")
            : entry;
    }
}
