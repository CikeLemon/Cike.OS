using Cike.Cqrs.Commands;
using Cike.OS.Application.Contracts.Conversations.Dtos;

namespace Cike.OS.Application.Conversations.Commands;

public record UpdateConversationCommand(long Id, UpdateConversationDto Dto) : Command;