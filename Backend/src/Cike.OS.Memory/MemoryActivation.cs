using Cike.OS.Domain.Shared.Enums;

namespace Cike.OS.Memory;

/// <summary>激活度与记忆上下文块的纯计算：衰减、挑选、排版，不依赖任何存储。</summary>
public static class MemoryActivation
{
    /// <summary>激活度减半所需的天数。</summary>
    public const double HalfLifeDays = 30;

    /// <summary>衰减后的激活度低于这个值就不再进入上下文。</summary>
    public const double SleepingThreshold = 1;

    /// <summary>激活度随时间衰减：以最近一次使用（没有则取创建时间）为起点，每过一个半衰期减半。</summary>
    public static double Decay(MemoryEntryView entry, DateTime now)
    {
        var days = Math.Max(0, (now - (entry.LastUsedAt ?? entry.CreatedAt)).TotalDays);
        return entry.Importance * Math.Pow(0.5, days / HalfLifeDays);
    }

    /// <summary>
    /// 选出这一轮直接进入上下文的记忆：置顶的始终入选，其余按衰减后的激活度从高到低取到上限为止。
    /// 返回的第二项是已经衰减到沉睡线以下的条目 Id。
    /// </summary>
    public static (List<MemoryEntryView> Resident, List<long> ToSleep) SelectResident(IReadOnlyList<MemoryEntryView> active, int limit, DateTime now)
    {
        var resident = new List<MemoryEntryView>();
        var toSleep = new List<long>();
        var others = new List<(MemoryEntryView Entry, double Activation)>();

        foreach (var entry in active)
        {
            if (entry.IsPinned)
            {
                resident.Add(entry);
            }
            else
            {
                var activation = Decay(entry, now);
                if (activation < SleepingThreshold)
                {
                    toSleep.Add(entry.Id);
                }
                else
                {
                    others.Add((entry, activation));
                }
            }
        }

        resident.AddRange(others.OrderByDescending(x => x.Activation).Select(x => x.Entry).Take(Math.Max(0, limit - resident.Count)));
        return (resident, toSleep);
    }

    /// <summary>被使用后的激活度：在重要性的基础上加一次使用的提升。</summary>
    public static double AfterUse(MemoryEntryView entry) => entry.Importance + 1;

    /// <summary>把进入上下文的记忆排成一段说明文字；没有记忆时返回空。</summary>
    public static string BuildBlock(IReadOnlyList<MemoryEntryView> entries)
    {
        if (entries.Count == 0)
        {
            return string.Empty;
        }

        var lines = entries.Select(x => $"- [{TypeLabel(x.Type)}] {x.Content}");
        return "关于这位用户，你已经知道下面这些事，回答时请把它们当作背景，不要重复询问：" + Environment.NewLine + string.Join(Environment.NewLine, lines);
    }

    private static string TypeLabel(MemoryType type) => type switch
    {
        MemoryType.User => "用户",
        MemoryType.Feedback => "反馈",
        MemoryType.Project => "项目",
        MemoryType.Reference => "参考",
        _ => type.ToString(),
    };
}
