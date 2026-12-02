using Cike.Contracts.EntityDtos;
using Cike.Core.Extensions.Expressions;
using Cike.Data.Domain.Repositories;
using Cike.EventBus.Local;
using Cike.OS.Application.Contracts.Memories.Dtos;
using Cike.OS.Application.Memories.Queries;
using Cike.OS.Domain.Entities;
using Mapster;
using System.Linq.Expressions;

namespace Cike.OS.Application.Memories;

public class MemoryQueryHandler(
    IReadOnlyRepository<MemoryEntry, long> memoryRepository,
    IReadOnlyRepository<AgentEntity, long> agentRepository)
{
    /// <summary>详情：编辑表单回填用。</summary>
    [LocalEventHandler]
    public async Task GetDetailAsync(GetMemoryEntryDetailQuery query, CancellationToken cancellationToken = default)
    {
        using var _ = memoryRepository.BeginAsNoTracking();

        var entry = await memoryRepository.FindAsync(query.Id, cancellationToken);
        query.Result = entry?.Adapt<MemoryEntryDetailDto>();
        if (query.Result == null)
        {
            return;
        }

        var agent = await agentRepository.FindAsync(entry!.AgentId, cancellationToken);
        query.Result.AgentName = agent?.Name ?? string.Empty;
    }

    [LocalEventHandler]
    public async Task GetPagedListAsync(GetMemoryEntryPagedListQuery query, CancellationToken cancellationToken = default)
    {
        using var _ = memoryRepository.BeginAsNoTracking();

        var dto = query.Dto;
        Expression<Func<MemoryEntry, bool>>? predicate = null;
        if (!string.IsNullOrWhiteSpace(dto.Keyword))
        {
            predicate = x => x.Content.Contains(dto.Keyword);
        }

        if (dto.Type is { } type)
        {
            predicate = (predicate ?? (x => true)).And(x => x.Type == type);
        }

        if (dto.AgentId is { } agentId)
        {
            predicate = (predicate ?? (x => true)).And(x => x.AgentId == agentId);
        }

        if (dto.UserId is { } userId)
        {
            predicate = (predicate ?? (x => true)).And(x => x.UserId == userId);
        }

        // Paging 从端点 [AsParameters] 绑定后一路透传；Sorting 由前端传入
        var (total, entries) = await memoryRepository.GetPagedListAsync(dto, predicate, cancellationToken);
        var items = entries.Adapt<List<MemoryEntryItemDto>>();

        // Agent 名在另一张表：页内 Id 一次批量取回再回填，不在循环里查库
        var agentIds = entries.Select(x => x.AgentId).Distinct().ToList();
        var agentNames = await agentRepository.ToListAsync(
            agentRepository.GetQueryable().Where(x => agentIds.Contains(x.Id)).Select(x => new { x.Id, x.Name }),
            cancellationToken);
        var nameById = agentNames.ToDictionary(x => x.Id, x => x.Name);

        foreach (var item in items)
        {
            item.AgentName = nameById.GetValueOrDefault(item.AgentId) ?? string.Empty;
        }

        query.Result = new PagedResultDto<MemoryEntryItemDto>(total, items);
    }
}
