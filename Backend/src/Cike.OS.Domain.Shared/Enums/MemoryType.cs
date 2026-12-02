namespace Cike.OS.Domain.Shared.Enums;

/// <summary>记忆条目的类型：事实 / 用户的纠正 / 用户的角色与偏好 / 进行中的工作。判别值只增不改。</summary>
public enum MemoryType
{
    Fact = 1,
    Feedback = 2,
    User = 3,
    Project = 4
}
