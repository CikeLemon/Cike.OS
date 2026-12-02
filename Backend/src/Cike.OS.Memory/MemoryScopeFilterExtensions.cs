using Cike.OS.Vector;

namespace Cike.OS.Memory;

/// <summary>作用域 → 向量等值过滤：租户、用户（空写 0）、Agent；会话维度不参与。</summary>
public static class MemoryScopeFilterExtensions
{
    public static VectorFilter ToFilter(this MemoryScope scope) => VectorFilter.ByEquality(
        scope.AcrossConversations().ToMetadata().ToDictionary(pair => pair.Key, pair => (IReadOnlyCollection<string>)[pair.Value], StringComparer.Ordinal));
}
