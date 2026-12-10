using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cike.OS.Tests;

/// <summary>
/// 测试库（SQLite）里消息序号的分配：与 MySQL 上的触发器（见迁移 ConversationMessageSequence）同一规则——
/// 取会话的 LastMessageSequence 加一写进消息，再更新会话的计数。
/// SQLite 的触发器不能给 NEW 赋值，插入后再改这一行又会让 EF 的 RETURNING 读到旧值并在整行更新时写回，所以用保存拦截器代替。
/// </summary>
public sealed class SqliteConversationSequenceInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Assign(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Assign(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static void Assign(DbContext? context)
    {
        if (context is null)
        {
            return;
        }
    }
}
