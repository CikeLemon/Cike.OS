using Cike.OS.Vector;
using Xunit;

namespace Cike.OS.Tests;

/// <summary>进程内向量存储的行为契约（与 Milvus 实现解释同一份接口）：余弦排序、等值过滤、数值 ≤ 过滤、按 Id / 按过滤删、幂等建集合。</summary>
public class InMemoryVectorStoreTests
{
    private static readonly ReadOnlyMemory<float> Unit = new[] { 1f, 0f, 0f };

    private static VectorRecord Record(string id, float x, float y, float z, params (string Key, string Value)[] metadata)
    {
        var dictionary = metadata.ToDictionary(item => item.Key, item => item.Value, StringComparer.Ordinal);
        return new VectorRecord(id, new[] { x, y, z }, dictionary);
    }

    [Fact]
    public async Task Search_OrdersByCosine_AndRespectsTopK()
    {
        var store = new InMemoryVectorStore();
        await store.EnsureCollectionAsync("c", 3);
        await store.UpsertAsync("c",
        [
            Record("same", 1f, 0f, 0f),
            Record("close", 1f, 0.1f, 0f),
            Record("far", 0f, 1f, 0f),
        ]);

        var hits = await store.SearchAsync("c", Unit, 2);

        Assert.Equal(["same", "close"], hits.Select(hit => hit.Id));
        Assert.True(hits[0].Score > hits[1].Score);
    }

    [Fact]
    public async Task Search_FiltersByEqualityAndNumericUpperBound()
    {
        var store = new InMemoryVectorStore();
        await store.UpsertAsync("c",
        [
            Record("a", 1f, 0f, 0f, ("tenant_id", "1"), ("sequence", "10")),
            Record("b", 1f, 0f, 0f, ("tenant_id", "1"), ("sequence", "50")),
            Record("c", 1f, 0f, 0f, ("tenant_id", "2"), ("sequence", "10")),
        ]);

        var byTenant = VectorFilter.ByEquality(new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal) { ["tenant_id"] = ["1"] });
        Assert.Equal(["a", "b"], (await store.SearchAsync("c", Unit, 10, byTenant)).Select(hit => hit.Id));

        var recent = byTenant with { LessThanOrEqual = ("sequence", 10d) };
        Assert.Equal(["a"], (await store.SearchAsync("c", Unit, 10, recent)).Select(hit => hit.Id));
    }

    [Fact]
    public async Task Upsert_SameId_ReplacesRecord()
    {
        var store = new InMemoryVectorStore();
        await store.UpsertAsync("c", [Record("a", 1f, 0f, 0f, ("tenant_id", "1"))]);
        await store.UpsertAsync("c", [Record("a", 0f, 1f, 0f, ("tenant_id", "2"))]);

        var hit = Assert.Single(await store.SearchAsync("c", Unit, 10));
        Assert.Equal(0f, hit.Score);
        Assert.Equal("2", hit.Metadata["tenant_id"]);
    }

    [Fact]
    public async Task Delete_ByIdsAndByFilter()
    {
        var store = new InMemoryVectorStore();
        await store.UpsertAsync("c",
        [
            Record("a", 1f, 0f, 0f, ("tenant_id", "1")),
            Record("b", 1f, 0f, 0f, ("tenant_id", "1")),
            Record("c", 1f, 0f, 0f, ("tenant_id", "2")),
        ]);

        await store.DeleteAsync("c", VectorFilter.ByIds(["a"]));
        Assert.Equal(["b", "c"], (await store.SearchAsync("c", Unit, 10)).Select(hit => hit.Id));

        await store.DeleteAsync("c", VectorFilter.ByEquality(new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal) { ["tenant_id"] = ["1", "2"] }));
        Assert.Empty(await store.SearchAsync("c", Unit, 10));
    }

    [Fact]
    public async Task EnsureCollection_IsIdempotent_AndRejectsOtherDimension()
    {
        var store = new InMemoryVectorStore();
        await store.EnsureCollectionAsync("c", 3);
        await store.EnsureCollectionAsync("c", 3);

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.EnsureCollectionAsync("c", 4));
    }

    [Fact]
    public async Task Search_OnUnknownCollection_ReturnsEmpty()
    {
        var store = new InMemoryVectorStore();

        Assert.Empty(await store.SearchAsync("missing", Unit, 5));
        Assert.Empty(await store.SearchAsync("missing", Unit, 5, VectorFilter.ByIds(["x"])));
    }

    [Fact]
    public async Task DeleteCollection_ClearsEverything()
    {
        var store = new InMemoryVectorStore();
        await store.UpsertAsync("c", [Record("a", 1f, 0f, 0f)]);

        await store.DeleteCollectionAsync("c");

        Assert.Empty(await store.SearchAsync("c", Unit, 5));
        await store.EnsureCollectionAsync("c", 5);
    }
}
