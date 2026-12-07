using Microsoft.Extensions.AI;

namespace Cike.OS.Runtime;

/// <summary>对话运行时的配置（绑定 Runtime 配置节）。其中的数值都是初始值，调整前需确认。</summary>
public sealed class RuntimeOptions
{
    public const string SectionName = "Runtime";

    /// <summary>平台系统提示，每一轮都放在最前面。</summary>
    public string SystemPrompt { get; set; } = "你是 Cike.OS 的助手，用中文回答。需要时调用可用的工具来获取信息或执行操作，并在回答中说明你做了什么。";

    /// <summary>会话文件的存储根目录（物理路径），同时开放为 /files 静态访问。</summary>
    public string FileStorageRoot { get; set; } = "conversation-files";

    /// <summary>
    /// 会话文件访问地址的根：消息里记的地址是「根 + /files/相对路径」。
    /// 留空表示与站点同源（相对地址）；部署到公网后填站点对外地址，换成对象存储时改指向新的存储。
    /// </summary>
    public string FilePublicBaseUrl { get; set; } = string.Empty;

    /// <summary>图片交给模型的形式：传内容（开发环境）或传地址（生产环境，要求模型服务商能访问到地址）。</summary>
    public ImageDelivery ImageDelivery { get; set; } = ImageDelivery.DataContent;

    /// <summary>摘要之后的历史文字超过这个字符数时生成新的摘要。</summary>
    public int SummaryTriggerChars { get; set; } = 24000;

    /// <summary>从文件里提取出来的文字最多取多少个字符放进上下文，超出截断并告知模型。</summary>
    public int ExtractedTextMaxLength { get; set; } = 20000;

    /// <summary>每一轮直接放进上下文的记忆条数上限（置顶的也算在内）。</summary>
    public int ResidentMemoryLimit { get; set; } = 20;

    /// <summary>每一轮按用户这句话检索的记忆条数。</summary>
    public int RecallTopK { get; set; } = 5;

    /// <summary>一次处理过程中最多调用多少次工具。</summary>
    public int MaxToolIterations { get; set; } = 16;

    /// <summary>模型的上下文窗口大小（token）。超过时在这一次运行里压缩最早的消息，避免请求被模型拒绝。</summary>
    public int MaxContextWindowTokens { get; set; } = 128000;

    /// <summary>给模型回复预留的输出 token 数，不计入可用输入。</summary>
    public int MaxOutputTokens { get; set; } = 8192;

    /// <summary>技能文件的存储根目录，与技能包上传使用的目录一致。</summary>
    public string SkillStorageRoot { get; set; } = "skills";
}

public enum ImageDelivery
{
    DataContent = 1,
    UriContent = 2,
}
