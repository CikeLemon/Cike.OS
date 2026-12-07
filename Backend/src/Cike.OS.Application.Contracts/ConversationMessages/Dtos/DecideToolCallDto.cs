namespace Cike.OS.Application.Contracts.ConversationMessages.Dtos;

/// <summary>对一次等待确认的工具调用做出决定。</summary>
public class DecideToolCallDto
{
    public string CallId { get; set; } = string.Empty;

    public bool Approved { get; set; }
}