using Cike.Contracts.EntityDtos;
using Cike.OS.Domain.Shared.Enums;

namespace Cike.OS.Application.Contracts.Memories.Dtos;

/// <summary>记忆条目分页列表的筛选：关键字模糊匹配内容，其余精确匹配。</summary>
public class GetMemoryEntryPagedListRequestDto : PagedAndSortedResultRequest
{
    public string? Keyword { get; set; }

    public MemoryType? Type { get; set; }

    public long? AgentId { get; set; }

    public long? UserId { get; set; }
}
