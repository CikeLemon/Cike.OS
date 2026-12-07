using Cike.OS.Application.Memories.Queries;
using Cike.OS.Domain.Shared.Enums;

namespace Cike.OS.Application.Memories;

/// <summary>记忆条目的读用例：只看当前用户自己的记忆。</summary>
public class MemoryEntryQueryHandler(
    IReadOnlyRepository<MemoryEntry, long> entries,
    ICurrentUser currentUser)
{
    [LocalEventHandler]
    public async Task GetPagedListAsync(GetMemoryEntryPagedListQuery query, CancellationToken ct = default)
    {
        using (entries.BeginAsNoTracking())
        {
            var userId = currentUser.Id ?? throw new UserFriendlyException("当前没有登录用户。");
            var type = query.Type;
            var keyword = query.Keyword;
            var (total, list) = await entries.GetPagedListAsync(query.Paging,
                x => x.UserId == userId && (type == null || x.Type == type) && (keyword == null || x.Content.Contains(keyword)), ct);
            query.Result = new PagedResultDto<MemoryEntryItemDto>(total, list.Adapt<List<MemoryEntryItemDto>>());
        }
    }
}
