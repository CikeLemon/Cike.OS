using Cike.OS.Application.Contracts.ConversationMessages.Dtos;

namespace Cike.OS.Application.ConversationMessages.Commands;

/// <summary>对一条等待确认的助手消息里的某次工具调用做出决定。</summary>
public record DecideToolCallCommand(long Id, DecideToolCallDto Dto) : Command;