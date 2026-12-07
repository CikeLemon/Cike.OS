namespace Cike.OS.Application;

/// <summary>
/// 按用户隔离的实体（会话）用审计字段 CreatedBy（long）判断归属，而 ICurrentUser 给的是字符串 Id，这里统一解析一次。
/// </summary>
public static class CurrentUserExtensions
{
    public static long GetUserId(this ICurrentUser currentUser) =>
        long.TryParse(currentUser.Id, out var id) ? id : throw new UserFriendlyException("当前没有登录用户。");
}
