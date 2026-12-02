namespace Cike.OS.Vector;

public sealed record VectorRecord(long Id, ReadOnlyMemory<float> Vector, IReadOnlyDictionary<string, long> Fields);
