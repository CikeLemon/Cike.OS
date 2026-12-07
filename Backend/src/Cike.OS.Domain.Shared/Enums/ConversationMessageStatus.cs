namespace Cike.OS.Domain.Shared.Enums;

/// <summary>轮次状态：进行中 / 完成 / 失败 / 已取消（用户主动停止）。</summary>
public enum ConversationMessageStatus
{
    InProgress = 1,
    Completed = 2,
    Failed = 3,
    Cancelled = 4,
    WaitingApproval = 5,
}
