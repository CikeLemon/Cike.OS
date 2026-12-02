namespace Cike.OS.Vector;

public sealed record VectorFilter(IReadOnlyDictionary<string, long> MustEqual, string? MaxField = null, long? MaxValue = null)
{
    public static VectorFilter None { get; } = new(new Dictionary<string, long>());
}
