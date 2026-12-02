using Cike.Data.Domain.Repositories;
using Cike.EventBus.Local;
using Cike.OS.Application.Contracts.Memories.Dtos;
using Cike.OS.Application.Memories.Commands;
using Cike.OS.Domain.Entities;
using Cike.OS.Memory;

namespace Cike.OS.Application.Memories;

/// <summary>
/// 记忆条目用例：写库后同步语义向量索引（创建 / 更新 upsert，删除按 Id 删），索引失败直接让用例失败，不做补偿。
/// 手动添加的条目不绑用户，对该 Agent 下全体用户生效。
/// </summary>
public class MemoryCommandHandler(
    IRepository<MemoryEntry, long> memoryRepository,
    IReadOnlyRepository<AgentEntity, long> agentRepository,
    IMemoryVectorIndex vectorIndex)
{
    [LocalEventHandler]
    public async Task CreateAsync(CreateMemoryEntryCommand command, CancellationToken cancellationToken = default)
    {
        var dto = command.Dto;
        await ValidateAsync(dto.AgentId, cancellationToken);

        var entry = MemoryEntry.Create(null, dto.AgentId, dto.Type, dto.Content, null);
        await memoryRepository.InsertAsync(entry, cancellationToken: cancellationToken);
        await vectorIndex.UpsertAsync(entry.Id, entry.Content, new MemoryScope(entry.TenantId, null, entry.AgentId), cancellationToken);
        command.Id = entry.Id;
    }

    [LocalEventHandler]
    public async Task UpdateAsync(UpdateMemoryEntryCommand command, CancellationToken cancellationToken = default)
    {
        var entry = await memoryRepository.FindAsync(command.Id, cancellationToken)
            ?? throw new UserFriendlyException("记忆条目不存在。");
        await ValidateAsync(entry.AgentId, cancellationToken);

        entry.Rewrite(command.Dto.Type, command.Dto.Content);
        await memoryRepository.UpdateAsync(entry, cancellationToken: cancellationToken);
        await vectorIndex.UpsertAsync(entry.Id, entry.Content, new MemoryScope(entry.TenantId, entry.UserId, entry.AgentId), cancellationToken);
    }

    [LocalEventHandler]
    public async Task DeleteAsync(DeleteMemoryEntryCommand command, CancellationToken cancellationToken = default)
    {
        var entry = await memoryRepository.FindAsync(command.Id, cancellationToken)
            ?? throw new UserFriendlyException("记忆条目不存在。");

        await memoryRepository.DeleteAsync(entry, cancellationToken: cancellationToken);
        await vectorIndex.DeleteAsync(entry.Id, cancellationToken);
    }

    /// <summary>创建 / 更新共用：条目所属的 Agent 必须存在。</summary>
    private async Task ValidateAsync(long agentId, CancellationToken cancellationToken)
    {
        if (await agentRepository.GetCountAsync(x => x.Id == agentId, cancellationToken) != 1)
        {
            throw new UserFriendlyException("Agent 不存在。");
        }
    }
}
