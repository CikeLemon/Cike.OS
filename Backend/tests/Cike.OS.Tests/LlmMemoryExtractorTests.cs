using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Memory;
using Cike.OS.Tests.Infrastructure;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using Xunit;

namespace Cike.OS.Tests;

/// <summary>LLM 提取器的解析：模型按约定返回 JSON 时的变更列表、非法项跳过、空列表。</summary>
public class LlmMemoryExtractorTests
{
    private static readonly MemoryScope Scope = new(0, 42, 7);

    private static readonly LlmMemoryExtractor Extractor = new(Options.Create(new MemoryOptions()));

    private static readonly List<ChatMessage> Transcript =
    [
        new(ChatRole.User, "以后部署前先跑测试"),
        new(ChatRole.Assistant, "好的，记住了。"),
    ];

    private static readonly List<MemorySnapshot> Existing =
    [
        new(1001, MemoryType.User, "用户喜欢 MySQL"),
    ];

    private static Task<List<MemoryChange>> ExtractAsync(string json, List<MemorySnapshot>? existing = null) =>
        Extractor.ExtractAsync(new FakeChatClient(json), Scope, Transcript, existing ?? Existing, CancellationToken.None);

    [Fact]
    public async Task ValidJson_ParsesAddUpdateDelete()
    {
        var json = """
        {"changes":[
          {"operation":"add","type":"feedback","content":"部署前先跑测试","existingId":null},
          {"operation":"update","type":"user","content":"用户现在偏好 Milvus","existingId":1001},
          {"operation":"delete","type":"user","content":"","existingId":1001}
        ]}
        """;

        var changes = await ExtractAsync(json);

        Assert.Equal(
        [
            new MemoryChange(MemoryChangeOperation.Add, MemoryType.Feedback, "部署前先跑测试", null),
            new MemoryChange(MemoryChangeOperation.Update, MemoryType.User, "用户现在偏好 Milvus", 1001),
            new MemoryChange(MemoryChangeOperation.Delete, MemoryType.User, string.Empty, 1001),
        ], changes);
    }

    [Fact]
    public async Task InvalidItems_AreSkipped()
    {
        var json = """
        {"changes":[
          {"operation":"merge","type":"fact","content":"未知操作","existingId":null},
          {"operation":"add","type":"whatever","content":"未知类型","existingId":null},
          {"operation":"update","type":"fact","content":"没有 existingId","existingId":null},
          {"operation":"add","type":"fact","content":"   ","existingId":null},
          {"operation":"add","type":"fact","content":"合法的一条","existingId":null}
        ]}
        """;

        var change = Assert.Single(await ExtractAsync(json));

        Assert.Equal(new MemoryChange(MemoryChangeOperation.Add, MemoryType.Fact, "合法的一条", null), change);
    }

    [Fact]
    public async Task EmptyChanges_ReturnsEmpty()
    {
        Assert.Empty(await ExtractAsync("""{"changes":[]}"""));
        Assert.Empty(await ExtractAsync("""{"changes":null}"""));
    }

    [Fact]
    public async Task EmptyTranscript_ReturnsEmpty_WithoutCallingModel()
    {
        var changes = await Extractor.ExtractAsync(new FakeChatClient("not json"), Scope, [], Existing, CancellationToken.None);

        Assert.Empty(changes);
    }

    [Fact]
    public async Task TypeNames_AreCaseInsensitive_AndNumericAccepted()
    {
        var json = """
        {"changes":[
          {"operation":"ADD","type":"Project","content":"大写","existingId":null},
          {"operation":"add","type":"4","content":"数字","existingId":null}
        ]}
        """;

        var changes = await ExtractAsync(json);

        Assert.Equal([MemoryType.Project, MemoryType.Project], changes.Select(change => change.Type));
    }

    [Fact]
    public async Task OverlongContent_IsSkipped()
    {
        var json = $$"""{"changes":[{"operation":"add","type":"fact","content":"{{new string('长', 2001)}}","existingId":null}]}""";

        Assert.Empty(await ExtractAsync(json));
    }
}
