using System.Globalization;

namespace Cike.OS.Vector;

/// <summary>
/// 检索 / 删除时的标量过滤：等值条件（字段属于允许值集合）+ 可选一个数值字段的「≤ 值」条件，两者同时给时取交集。
/// 字段名与 <see cref="VectorRecord.Metadata"/> 的键一致，所有实现的解释规则相同。
/// </summary>
public sealed record VectorFilter
{
    public const string PrimaryKeyField = "id";

    public Dictionary<string, IReadOnlyCollection<string>> EqualFields { get; init; } = new(StringComparer.Ordinal);

    public (string Field, double Value)? LessThanOrEqual { get; init; }

    public bool IsEmpty => EqualFields.Count == 0 && LessThanOrEqual is null;

    /// <summary>只按主键过滤（删除指定的几条）。</summary>
    public static VectorFilter ByIds(IReadOnlyCollection<string> ids) =>
        new() { EqualFields = new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal) { [PrimaryKeyField] = ids } };

    /// <summary>按一组字段的等值条件过滤：每个字段允许取的值集合。</summary>
    public static VectorFilter ByEquality(Dictionary<string, IReadOnlyCollection<string>> equalFields) => new() { EqualFields = equalFields };

    /// <summary>一条记录是否满足过滤：id 是记录主键，metadata 是记录的标量字段。内存实现与调用方共用同一套解释。</summary>
    public bool Matches(string id, IReadOnlyDictionary<string, string> metadata)
    {
        foreach (var (field, values) in EqualFields)
        {
            if (field == PrimaryKeyField)
            {
                if (!values.Contains(id, StringComparer.Ordinal))
                {
                    return false;
                }

                continue;
            }

            if (!metadata.TryGetValue(field, out var value) || !values.Contains(value, StringComparer.Ordinal))
            {
                return false;
            }
        }

        if (LessThanOrEqual is { } range)
        {
            if (!metadata.TryGetValue(range.Field, out var raw)
                || !double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                || number > range.Value)
            {
                return false;
            }
        }

        return true;
    }
}
